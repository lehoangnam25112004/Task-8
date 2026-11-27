using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging;
using Task = System.Threading.Tasks.Task;

if (args.Length < 2 || args[0] is not ("prepare" or "repeat") ||
    (args[0] == "prepare" && args.Length != 3) || (args[0] == "repeat" && args.Length != 2) ||
    args.Skip(1).Any(path => !Path.IsPathFullyQualified(path)))
    throw new ArgumentException("Usage: Task09FakeData prepare <source-db> <new-copy-db> | repeat <seeded-copy-db>.");
if (!string.Equals(Environment.GetEnvironmentVariable("CPMS_PREPARE_TASK09_UI"), "true", StringComparison.OrdinalIgnoreCase))
    throw new InvalidOperationException("Cần CPMS_PREPARE_TASK09_UI=true cho tiến trình công cụ.");
var password = Environment.GetEnvironmentVariable("TASK09_FAKE_PASSWORD");
if (string.IsNullOrWhiteSpace(password))
    throw new InvalidOperationException("Cần TASK09_FAKE_PASSWORD trong môi trường; không ghi mật khẩu vào source.");

var preparing = args[0] == "prepare";
var target = Path.GetFullPath(args[preparing ? 2 : 1]);
if (preparing)
{
    var source = Path.GetFullPath(args[1]);
    if (!File.Exists(source) || File.Exists(target) ||
        string.Equals(source, target, StringComparison.OrdinalIgnoreCase))
        throw new InvalidOperationException("Nguồn phải tồn tại và đường dẫn bản sao phải hoàn toàn mới.");
    await using var input = new SqliteConnection(Connection(source, SqliteOpenMode.ReadOnly));
    await input.OpenAsync();
    await CheckAsync(input);
    await using (new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { }
    try
    {
        await using var output = new SqliteConnection(Connection(target, SqliteOpenMode.ReadWrite));
        await output.OpenAsync();
        input.BackupDatabase(output);
        await CheckAsync(output);
    }
    catch
    {
        Console.Error.WriteLine("Bản sao chưa hoàn tất tại " + target + "; không sử dụng và tự kiểm tra trước khi xóa.");
        throw;
    }
}
else if (!File.Exists(target))
{
    throw new FileNotFoundException("Không tìm thấy bản sao TASK09.", target);
}

var services = new ServiceCollection();
services.AddLogging(builder => builder.SetMinimumLevel(LogLevel.Warning));
services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlite(Connection(target, preparing ? SqliteOpenMode.ReadWrite : SqliteOpenMode.ReadOnly)));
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
try
{
    if (preparing)
    {
        var pending = (await db.Database.GetPendingMigrationsAsync()).ToArray();
        if (pending.Any(id => !id.EndsWith("_Task09EquipmentManagement", StringComparison.Ordinal)))
            throw new InvalidOperationException("Có migration khác TASK09 đang chờ; cần xác nhận trước.");
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            { ["CPMS_ALLOW_TASK09_MIGRATION"] = "true" }).Build();
        await DbInitializer.ApplyMigrationsAsync(db, config);
    }
    else if (!await db.HrAuditLogs.AnyAsync(a => a.EntityType == "Task09Seed" &&
        a.Action == "SeedCompleted" && a.Detail == Task09TestDataSeeder.Marker))
    {
        throw new InvalidOperationException("Không có marker TASK09; từ chối ghi vào database hiện có.");
    }
    var seeder = new Task09TestDataSeeder(db, scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>(),
        new SeedEnvironment());
    var alreadySeeded = await seeder.SeedAsync(password);
    if (preparing && alreadySeeded)
        throw new InvalidOperationException("Nguồn đã chứa seed TASK09; hãy chọn nguồn chưa seed.");
    if (!preparing && !alreadySeeded)
        throw new InvalidOperationException("Kiểm tra chạy lại không nhận diện được seed TASK09.");
    await db.Database.OpenConnectionAsync();
    await CheckAsync((SqliteConnection)db.Database.GetDbConnection());
    Console.WriteLine($"TASK09 database: {target}; alreadySeeded={alreadySeeded}; integrity=ok; foreignKeys=ok");
}
catch
{
    if (preparing)
        Console.Error.WriteLine("Bản sao TASK09 chưa hoàn tất tại " + target + "; không sử dụng.");
    throw;
}

static string Connection(string path, SqliteOpenMode mode) => new SqliteConnectionStringBuilder
{
    DataSource = path, Mode = mode, Pooling = false, DefaultTimeout = 30
}.ToString();

static async Task CheckAsync(SqliteConnection connection)
{
    await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
        .UseSqlite(connection).Options);
    await using var command = connection.CreateCommand();
    command.CommandText = "PRAGMA integrity_check";
    if (!string.Equals(Convert.ToString(await command.ExecuteScalarAsync()), "ok", StringComparison.Ordinal))
        throw new InvalidOperationException("SQLite integrity_check thất bại.");
    command.CommandText = "PRAGMA foreign_key_check";
    await using var reader = await command.ExecuteReaderAsync();
    if (await reader.ReadAsync()) throw new InvalidOperationException("SQLite có vi phạm khóa ngoại.");
}

internal sealed class SeedEnvironment : IWebHostEnvironment
{
    public string ApplicationName { get; set; } = "Task09FakeData";
    public string EnvironmentName { get; set; } = "Development";
    public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
    public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    public string WebRootPath { get; set; } = AppContext.BaseDirectory;
    public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
}
