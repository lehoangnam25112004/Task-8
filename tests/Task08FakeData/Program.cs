using System.Security.Cryptography;
using System.Text.Json;
using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

if (args.Length != 4 || args[0] is not ("inspect" or "apply") ||
    args.Skip(1).Any(path => !Path.IsPathFullyQualified(path)))
    throw new ArgumentException("Usage: Task08FakeData inspect|apply <absolute-db> <verified-backup-db> <new-report.json>.");
var sourcePath = Path.GetFullPath(args[1]);
var backupPath = Path.GetFullPath(args[2]);
if (!File.Exists(sourcePath) || !File.Exists(backupPath) ||
    string.Equals(sourcePath, backupPath, StringComparison.OrdinalIgnoreCase) || File.Exists(args[3]))
    throw new InvalidOperationException("Cần DB và backup riêng đã tồn tại; không ghi đè báo cáo.");
var applying = args[0] == "apply";
if (applying && !string.Equals(Environment.GetEnvironmentVariable("CPMS_SEED_TASK08_DATA"), "true", StringComparison.OrdinalIgnoreCase))
    throw new InvalidOperationException("Cần CPMS_SEED_TASK08_DATA=true cho riêng tiến trình công cụ.");
var password = Environment.GetEnvironmentVariable("TASK08_FAKE_PASSWORD");
if (applying && string.IsNullOrWhiteSpace(password))
    throw new InvalidOperationException("Thiếu TASK08_FAKE_PASSWORD.");
await Preservation.VerifyAsync(backupPath, sourcePath);
var connectionString = new SqliteConnectionStringBuilder
{
    DataSource = sourcePath, Mode = applying ? SqliteOpenMode.ReadWrite : SqliteOpenMode.ReadOnly,
    Pooling = false, DefaultTimeout = 30
}.ToString();
var services = new ServiceCollection();
services.AddLogging(builder => builder.SetMinimumLevel(LogLevel.Warning));
services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(connectionString));
services.AddIdentityCore<ApplicationUser>(options =>
{
    options.SignIn.RequireConfirmedAccount = false;
    options.Password.RequireDigit = true;
    options.Password.RequireUppercase = false;
    options.Password.RequireNonAlphanumeric = false;
}).AddRoles<IdentityRole>().AddEntityFrameworkStores<ApplicationDbContext>();
await using var provider = services.BuildServiceProvider();
await using var scope = provider.CreateAsyncScope();
var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
var pending = (await db.Database.GetPendingMigrationsAsync()).ToArray();
if (pending.Any(id => !id.EndsWith("_Task08MaterialsCompletion", StringComparison.Ordinal)))
    throw new InvalidOperationException("Có migration khác TASK08 pending; cần hỏi người dùng trước khi áp dụng.");
Task08SeedReport? seed = null;
if (applying)
{
    var config = new ConfigurationBuilder().AddEnvironmentVariables().Build();
    await DbInitializer.ApplyMigrationsAsync(db, config);
    seed = await new Task08TestDataSeeder(db, scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>())
        .SeedAsync(password!);
}
await Preservation.VerifyAsync(backupPath, sourcePath);
var counts = await Preservation.CountsAsync(sourcePath);
var report = new { Database = sourcePath, Backup = backupPath, PendingBefore = pending,
    PendingAfter = (await db.Database.GetPendingMigrationsAsync()).ToArray(),
    OriginalRowsPreserved = true, Integrity = "ok", ForeignKeyViolations = 0, Counts = counts, Seed = seed };
await using (var output = new FileStream(args[3], FileMode.CreateNew, FileAccess.Write, FileShare.None))
    await JsonSerializer.SerializeAsync(output, report, new JsonSerializerOptions { WriteIndented = true });
Console.WriteLine($"Verified: original rows preserved; pending={report.PendingAfter.Length}; " +
    $"seededBefore={seed?.AlreadySeeded}; report={args[3]}");

internal static class Preservation
{
    public static async System.Threading.Tasks.Task VerifyAsync(string baseline, string target)
    {
        await using var before = Open(baseline);
        await using var after = Open(target);
        await before.OpenAsync();
        await after.OpenAsync();
        await CheckAsync(before);
        await CheckAsync(after);
        var tables = new List<string>();
        await using (var list = before.CreateCommand())
        {
            list.CommandText = "SELECT name FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%'";
            await using var rows = await list.ExecuteReaderAsync();
            while (await rows.ReadAsync()) tables.Add(rows.GetString(0));
        }
        foreach (var table in tables)
        {
            var columns = new List<string>();
            var keys = new SortedDictionary<long, string>();
            await using (var schema = before.CreateCommand())
            {
                schema.CommandText = "PRAGMA table_info(" + Quote(table) + ")";
                await using var rows = await schema.ExecuteReaderAsync();
                while (await rows.ReadAsync())
                {
                    columns.Add(rows.GetString(1));
                    if (rows.GetInt64(5) > 0) keys.Add(rows.GetInt64(5), rows.GetString(1));
                }
            }
            if (keys.Count == 0) throw new InvalidOperationException("Không có PK để xác minh: " + table);
            var baselineRows = await HashesAsync(before, table, columns, keys.Values);
            var currentRows = await HashesAsync(after, table, columns, keys.Values);
            foreach (var (key, hash) in baselineRows)
                if (!currentRows.TryGetValue(key, out var actual) || actual != hash)
                    throw new InvalidOperationException("Dữ liệu gốc thay đổi/thiếu: " + table + " / PK " + key);
        }
    }

    public static async Task<Dictionary<string, long>> CountsAsync(string path)
    {
        await using var connection = Open(path);
        await connection.OpenAsync();
        var names = new List<string>();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT name FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%' ORDER BY name";
        await using (var reader = await command.ExecuteReaderAsync())
            while (await reader.ReadAsync()) names.Add(reader.GetString(0));
        var result = new Dictionary<string, long>();
        foreach (var name in names)
        {
            command.CommandText = "SELECT COUNT(*) FROM " + Quote(name);
            result[name] = Convert.ToInt64(await command.ExecuteScalarAsync());
        }
        return result;
    }

    private static async Task<Dictionary<string, string>> HashesAsync(SqliteConnection connection,
        string table, IReadOnlyList<string> columns, IEnumerable<string> keys)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT " + string.Join(",", columns.Select(Quote)) + " FROM " + Quote(table);
        await using var reader = await command.ExecuteReaderAsync();
        var result = new Dictionary<string, string>();
        while (await reader.ReadAsync())
        {
            var values = new Dictionary<string, object?>();
            for (var index = 0; index < reader.FieldCount; index++)
                values[reader.GetName(index)] = reader.IsDBNull(index) ? null : reader.GetValue(index);
            var key = JsonSerializer.Serialize(keys.Select(name => values[name]));
            result.Add(key, Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(values))));
        }
        return result;
    }

    private static SqliteConnection Open(string path)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
            { DataSource = path, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
        using var functions = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(connection).Options);
        return connection;
    }
    private static string Quote(string name) => "\"" + name.Replace("\"", "\"\"") + "\"";
    private static async System.Threading.Tasks.Task CheckAsync(SqliteConnection db)
    {
        await using var command = db.CreateCommand();
        command.CommandText = "PRAGMA integrity_check";
        if (!string.Equals(Convert.ToString(await command.ExecuteScalarAsync()), "ok", StringComparison.Ordinal))
            throw new InvalidOperationException("SQLite integrity_check thất bại.");
        command.CommandText = "PRAGMA foreign_key_check";
        await using var reader = await command.ExecuteReaderAsync();
        if (await reader.ReadAsync()) throw new InvalidOperationException("SQLite có vi phạm FK.");
    }
}
