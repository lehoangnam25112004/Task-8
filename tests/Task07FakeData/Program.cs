using System.Text.Json;
using System.Security.Cryptography;
using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

if (args.Length != 3 || !Path.IsPathFullyQualified(args[1]) || !Path.IsPathFullyQualified(args[2]))
    throw new ArgumentException("Usage: Task07FakeData backup|inspect|seed <absolute-source-db> <absolute-output-path>.");
if (!File.Exists(args[1])) throw new FileNotFoundException("Source database does not exist.", args[1]);
if (File.Exists(args[2])) throw new IOException("Output already exists; refusing to overwrite.");
if (args[0] == "seed")
{
    if (!string.Equals(Environment.GetEnvironmentVariable("CPMS_SEED_TASK07_DATA"), "true", StringComparison.OrdinalIgnoreCase))
        throw new InvalidOperationException("Phải cho phép rõ ràng CPMS_SEED_TASK07_DATA=true.");
    var backup = Environment.GetEnvironmentVariable("TASK07_BACKUP_PATH");
    if (string.IsNullOrWhiteSpace(backup) || !Path.IsPathFullyQualified(backup) || !File.Exists(backup) ||
        string.Equals(Path.GetFullPath(backup), Path.GetFullPath(args[1]), StringComparison.OrdinalIgnoreCase))
        throw new InvalidOperationException("Cần TASK07_BACKUP_PATH trỏ tới bản backup riêng đã kiểm chứng.");
    await VerifyPreservedAsync(backup, args[1]);
    var connectionString = new SqliteConnectionStringBuilder
        { DataSource = args[1], Mode = SqliteOpenMode.ReadWrite, Pooling = false }.ToString();
    await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
        .UseSqlite(connectionString).Options);
    var actorId = await db.Users.Where(u => u.Email == Task07TestDataSeeder.ActorEmail)
        .Select(u => u.Id).SingleAsync();
    var result = await new Task07TestDataSeeder(db).SeedAsync(actorId);
    await VerifyPreservedAsync(backup, args[1]);
    await using var output = new FileStream(args[2], FileMode.CreateNew, FileAccess.Write, FileShare.None);
    await JsonSerializer.SerializeAsync(output, result, new JsonSerializerOptions { WriteIndented = true });
    Console.WriteLine(JsonSerializer.Serialize(result));
    Console.WriteLine("Verified: original rows preserved; only approved ProjectMembers.EmployeeId links may differ.");
    return;
}
await using var source = new SqliteConnection(new SqliteConnectionStringBuilder
{
    DataSource = args[1], Mode = SqliteOpenMode.ReadOnly, Pooling = false
}.ToString());
await source.OpenAsync();
if (args[0] == "backup")
{
    await using (var reserved = new FileStream(args[2], FileMode.CreateNew, FileAccess.Write, FileShare.None)) { }
    await using var target = new SqliteConnection(new SqliteConnectionStringBuilder
    {
        DataSource = args[2], Mode = SqliteOpenMode.ReadWrite, Pooling = false
    }.ToString());
    await target.OpenAsync();
    source.BackupDatabase(target);
    var integrity = target.CreateCommand();
    integrity.CommandText = "PRAGMA integrity_check";
    if (!string.Equals(Convert.ToString(await integrity.ExecuteScalarAsync()), "ok", StringComparison.Ordinal))
        throw new InvalidOperationException("Backup integrity_check failed.");
    Console.WriteLine("Consistent SQLite backup verified: " + args[2]);
    return;
}
if (args[0] != "inspect") throw new ArgumentException("Unsupported command; database was opened read-only.");
var tables = await ReadAsync("SELECT name FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%' ORDER BY name");
var counts = new Dictionary<string, object?>();
foreach (var table in tables)
{
    var name = (string)table["name"]!;
    counts[name] = (await ReadAsync($"SELECT COUNT(*) AS Total FROM \"{name.Replace("\"", "\"\"")}\""))[0]["Total"];
}
var departments = await ReadAsync("SELECT * FROM Departments ORDER BY Id");
var employees = await ReadAsync("SELECT * FROM Employees ORDER BY Id");
var teams = await ReadAsync("SELECT * FROM ConstructionTeams ORDER BY Id");
var conflicts = new Dictionary<string, object>
{
    ["Departments"] = DuplicateGroups(departments, "Name", HrText.NormalizeName),
    ["Teams"] = teams.GroupBy(row => (Project: row.GetValueOrDefault("ProjectId"),
            Name: HrText.NormalizeName((string)row["Name"]!)))
        .Where(group => group.Count() > 1).Select(group => group.ToArray()).ToArray(),
    ["EmployeeCodes"] = DuplicateGroups(employees, "EmployeeCode", value => value.Trim().ToUpperInvariant())
};
var report = new Dictionary<string, object>
{
    ["Database"] = Path.GetFullPath(args[1]),
    ["Integrity"] = await ReadAsync("PRAGMA integrity_check"),
    ["ForeignKeyViolations"] = await ReadAsync("PRAGMA foreign_key_check"),
    ["Migrations"] = await ReadAsync("SELECT MigrationId FROM __EFMigrationsHistory ORDER BY MigrationId"),
    ["Counts"] = counts,
    ["HrSchema"] = await ReadAsync("""
        SELECT name, sql FROM sqlite_master WHERE name IN
        ('Departments','Employees','ConstructionTeams','TeamMembers','HrAuditLogs') ORDER BY name
        """),
    ["Departments"] = departments,
    ["Employees"] = employees,
    ["Teams"] = teams,
    ["TeamMembers"] = await ReadAsync("SELECT * FROM TeamMembers ORDER BY Id"),
    ["Conflicts"] = conflicts,
    ["Accounts"] = await ReadAsync("""
        SELECT u.Id, u.UserName, u.FullName, u.OrganizationName, u.IsActive,
               CASE WHEN u.PasswordHash IS NULL THEN 0 ELSE 1 END AS HasPassword,
               GROUP_CONCAT(r.Name, ', ') AS Roles
        FROM AspNetUsers u
        LEFT JOIN AspNetUserRoles ur ON ur.UserId = u.Id
        LEFT JOIN AspNetRoles r ON r.Id = ur.RoleId
        GROUP BY u.Id ORDER BY u.UserName
        """),
    ["Projects"] = await ReadAsync("""
        SELECT Id, ProjectCode, Name, Status, IsArchived, ProjectManagerId, ClientName FROM Projects ORDER BY Id
        """),
    ["ProjectMembers"] = await ReadAsync("SELECT * FROM ProjectMembers ORDER BY Id"),
    ["ProjectRoles"] = await ReadAsync("SELECT * FROM ProjectMemberRoleAssignments ORDER BY Id"),
    ["Tasks"] = await ReadAsync("""
        SELECT Id, ProjectId, WorkItemId, Title, Status, PercentComplete, PlannedStartDate, PlannedEndDate
        FROM Tasks ORDER BY Id
        """),
    ["TaskAssignments"] = await ReadAsync("SELECT * FROM TaskAssignments ORDER BY Id")
};
var scopes = new List<object>();
var accounts = (List<Dictionary<string, object?>>)report["Accounts"];
await using (var readOnlyDb = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
                 .UseSqlite(source).Options))
{
    if ((await readOnlyDb.Database.GetPendingMigrationsAsync()).Any())
        report["RoleScopesStatus"] = "Chưa kiểm tra scope bằng model hiện hành vì còn migration pending.";
    else foreach (var role in ConstructionProjectManagement.Models.RoleNames.All)
    {
        var account = accounts.SingleOrDefault(row => Convert.ToInt64(row["IsActive"]) == 1 &&
            string.Equals(row["Roles"] as string, role, StringComparison.Ordinal) &&
            (row["UserName"] as string)?.EndsWith("@task05-fixture.invalid", StringComparison.OrdinalIgnoreCase) == true);
        if (account is null)
        {
            scopes.Add(new { Role = role, ScopeError = "Thiếu tài khoản fake TASK05 đang hoạt động cho chức vụ này." });
            continue;
        }
        var userId = (string)account["Id"]!;
        var employeeScope = await new EmployeeService(readOnlyDb).SearchAsync(userId);
        var teamScope = await new TeamService(readOnlyDb).GetTeamsForUserAsync(userId);
        var departmentScope = await new DepartmentService(readOnlyDb).GetAllAsync(userId, includeInactive: true);
        scopes.Add(new
        {
            Role = role, UserName = account["UserName"],
            EmployeesAllowed = employeeScope.Succeeded, DepartmentsAllowed = departmentScope.Succeeded,
            TeamsAllowed = teamScope.Succeeded, TeamError = teamScope.Error,
            Teams = teamScope.Succeeded ? teamScope.Value!.Teams.Select(team => new
                { team.Id, team.Name, team.CanManage }) : null,
            PrivateEmployeeFieldsReturned = employeeScope.Succeeded &&
                employeeScope.Value!.Employees.Any(e => e.Phone != null || e.UserName != null)
        });
    }
}
report["RoleScopes"] = scopes;
await using (var output = new FileStream(args[2], FileMode.CreateNew, FileAccess.Write, FileShare.None))
    await JsonSerializer.SerializeAsync(output, report, new JsonSerializerOptions { WriteIndented = true });
Console.WriteLine("Read-only preflight report: " + args[2]);
Console.WriteLine(JsonSerializer.Serialize(new { Counts = counts, Conflicts = conflicts }));

async Task<List<Dictionary<string, object?>>> ReadAsync(string sql)
{
    await using var command = source.CreateCommand();
    command.CommandText = sql;
    await using var reader = await command.ExecuteReaderAsync();
    var rows = new List<Dictionary<string, object?>>();
    while (await reader.ReadAsync())
    {
        var row = new Dictionary<string, object?>();
        for (var index = 0; index < reader.FieldCount; index++)
            row.Add(reader.GetName(index), reader.IsDBNull(index) ? null : reader.GetValue(index));
        rows.Add(row);
    }
    return rows;
}

static object DuplicateGroups(IEnumerable<Dictionary<string, object?>> rows, string column,
    Func<string, string> normalize) => rows.GroupBy(row => normalize((string)row[column]!))
    .Where(group => group.Count() > 1).Select(group => group.ToArray()).ToArray();

static async System.Threading.Tasks.Task VerifyPreservedAsync(string baseline, string target)
{
    var before = await FingerprintsAsync(baseline);
    var after = await FingerprintsAsync(target);
    foreach (var (table, rows) in before)
        foreach (var (key, hash) in rows)
            if (!after.TryGetValue(table, out var current) ||
                !current.TryGetValue(key, out var currentHash) || hash != currentHash)
                throw new InvalidOperationException("Dừng: bản ghi gốc bị thay đổi hoặc thiếu trong bảng " + table);
}

static async Task<Dictionary<string, Dictionary<string, string>>> FingerprintsAsync(string path)
{
    await using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        { DataSource = path, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
    await connection.OpenAsync();
    await using var integrity = connection.CreateCommand();
    integrity.CommandText = "PRAGMA integrity_check";
    if (!string.Equals(Convert.ToString(await integrity.ExecuteScalarAsync()), "ok", StringComparison.Ordinal))
        throw new InvalidOperationException("Database integrity_check failed: " + path);
    integrity.CommandText = "PRAGMA foreign_key_check";
    await using (var violations = await integrity.ExecuteReaderAsync())
        if (await violations.ReadAsync()) throw new InvalidOperationException("Database có vi phạm FK: " + path);
    await using var list = connection.CreateCommand();
    list.CommandText = "SELECT name FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%'";
    var tables = new List<string>();
    await using (var names = await list.ExecuteReaderAsync())
        while (await names.ReadAsync()) tables.Add(names.GetString(0));
    var result = new Dictionary<string, Dictionary<string, string>>();
    foreach (var table in tables)
    {
        var quoted = "\"" + table.Replace("\"", "\"\"") + "\"";
        await using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA table_info(" + quoted + ")";
        var keys = new SortedDictionary<long, string>();
        await using (var schema = await command.ExecuteReaderAsync())
            while (await schema.ReadAsync())
                if (schema.GetInt64(5) > 0) keys.Add(schema.GetInt64(5), schema.GetString(1));
        command.CommandText = "SELECT * FROM " + quoted;
        var rows = new Dictionary<string, string>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var values = new Dictionary<string, object?>();
            for (var index = 0; index < reader.FieldCount; index++)
            {
                var name = reader.GetName(index);
                if (table == "ProjectMembers" && name == "EmployeeId") continue;
                values[name] = reader.IsDBNull(index) ? null : reader.GetValue(index);
            }
            var key = JsonSerializer.Serialize(keys.Values.Select(name => values[name]));
            rows.Add(key, Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(values))));
        }
        result.Add(table, rows);
    }
    return result;
}
