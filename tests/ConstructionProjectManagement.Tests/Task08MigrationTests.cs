using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Models;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Task = System.Threading.Tasks.Task;

namespace ConstructionProjectManagement.Tests;

public sealed class Task08MigrationTests
{
    private const string Previous = "20261125074638_Task07HrAndTeamsCompletion";

    [Fact]
    public async Task Upgrade_PreservesLegacyLedgerAndReferencesWithoutInventingBalances()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = Open(connection);
        await SeedLegacy(db);
        await db.Database.MigrateAsync();
        var material = await db.Materials.SingleAsync();
        Assert.Equal(1, material.Id);
        Assert.Equal("OLD-M", material.MaterialCode);
        Assert.Equal("VẬT TƯ CŨ", material.NormalizedName);
        Assert.Equal(8m, material.CurrentStock);
        Assert.False(string.IsNullOrEmpty(material.ConcurrencyStamp));
        var ledger = await db.MaterialTransactions.SingleAsync();
        Assert.Equal(2m, ledger.Quantity);
        Assert.Null(ledger.QuantityBefore);
        Assert.Null(ledger.QuantityAfter);
        Assert.Equal(1, ledger.MaterialRequestId);
        Assert.Equal(1, ledger.TaskId);
        var request = await db.MaterialRequests.SingleAsync();
        Assert.Equal(MaterialRequestStatus.Issued, request.Status);
        Assert.Equal("old-user", request.RequestedById);
        Assert.Null(request.IssuedAt);
        Assert.Equal(1, request.TaskId);
        Assert.Empty(await db.MaterialAuditLogs.ToListAsync());
        Assert.False(db.Database.HasPendingModelChanges());
        using var check = connection.CreateCommand();
        check.CommandText = "PRAGMA foreign_key_check";
        await using (var violations = await check.ExecuteReaderAsync()) Assert.False(await violations.ReadAsync());
        check.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type='trigger' AND name LIKE 'TR_Projects_PMHistory_%'";
        Assert.Equal(2L, await check.ExecuteScalarAsync());
        await Assert.ThrowsAsync<SqliteException>(() => db.Database.ExecuteSqlRawAsync(
            """UPDATE "MaterialTransactions" SET "Quantity" = '99' WHERE "Id" = 1"""));
        await Assert.ThrowsAsync<SqliteException>(() => db.Database.ExecuteSqlRawAsync(
            """DELETE FROM "MaterialRequests" WHERE "Id" = 1"""));
        await Assert.ThrowsAsync<SqliteException>(() => db.Database.ExecuteSqlRawAsync("""
            INSERT INTO "MaterialTransactions" ("MaterialId","ProjectId","Quantity","Type","PerformedById","CreatedAt")
            VALUES (1,1,'-1',1,'old-user',CURRENT_TIMESTAMP)
            """));
    }

    [Theory]
    [InlineData("code")]
    [InlineData("name")]
    [InlineData("stock")]
    [InlineData("note")]
    [InlineData("quantity")]
    [InlineData("precision")]
    [InlineData("overflow")]
    [InlineData("issued_precision")]
    [InlineData("task")]
    public async Task Upgrade_RejectsConflictingLegacyDataWithoutChangingOriginalRows(string kind)
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = Open(connection);
        await SeedLegacy(db);
        var sql = kind switch
        {
            "code" => """INSERT INTO "Materials" ("MaterialCode","Name","Unit","CurrentStock","IsActive") VALUES ('OLD-M','Khác','kg','0',1)""",
            "name" => """INSERT INTO "Materials" ("MaterialCode","Name","Unit","CurrentStock","IsActive") VALUES ('OTHER',' VẬT TƯ CŨ ','kg','0',1)""",
            "stock" => """UPDATE "Materials" SET "CurrentStock" = '-1'""",
            "note" => """UPDATE "MaterialRequests" SET "Notes" = printf('%0501d', 1)""",
            "quantity" => """UPDATE "MaterialRequestItems" SET "QuantityRequested" = '0'""",
            "precision" => """UPDATE "Materials" SET "CurrentStock" = '1.0001'""",
            "overflow" => """UPDATE "Materials" SET "CurrentStock" = '1000000000000000'""",
            "issued_precision" => """UPDATE "MaterialRequestItems" SET "QuantityRequested" = '999999999999999.998', "QuantityIssued" = '999999999999999.999'""",
            _ => """
                INSERT INTO "Projects" ("ProjectCode","Name","StartDate","ExpectedEndDate","Budget","Status","CreatedAt","UpdatedAt","IsArchived")
                VALUES ('OTHER','Other','2026-01-01','2027-01-01','0',2,'2026-01-01','2026-01-01',0);
                UPDATE "MaterialRequests" SET "ProjectId" = 2;
                """
        };
        await db.Database.ExecuteSqlRawAsync(sql);
        await Assert.ThrowsAsync<SqliteException>(() => db.Database.MigrateAsync());
        Assert.Contains(await db.Database.GetPendingMigrationsAsync(), item => item.EndsWith("_Task08MaterialsCompletion"));
        using var check = connection.CreateCommand();
        check.CommandText = """SELECT COUNT(*) FROM pragma_table_info('Materials') WHERE name = 'NormalizedName'""";
        Assert.Equal(0L, await check.ExecuteScalarAsync());
        check.CommandText = """SELECT "Quantity" FROM "MaterialTransactions" WHERE "Id"=1""";
        Assert.Equal(2m, Convert.ToDecimal(await check.ExecuteScalarAsync(), System.Globalization.CultureInfo.InvariantCulture));
    }

    [Fact]
    public async Task QuantityConstraint_RejectsIssuedExceedingRequestedByOneThousandthAtMaximumPrecision()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = Open(connection);
        await SeedLegacy(db);
        await db.Database.MigrateAsync();
        await db.Database.ExecuteSqlRawAsync("""
            UPDATE "MaterialRequestItems" SET "QuantityRequested" = '999999999999999.998',
                "QuantityIssued" = '999999999999999.998'
            """);
        await Assert.ThrowsAsync<SqliteException>(() => db.Database.ExecuteSqlRawAsync("""
            UPDATE "MaterialRequestItems" SET "QuantityIssued" = '999999999999999.999'
            """));
        Assert.Equal(999999999999999.998m, (await db.MaterialRequestItems.SingleAsync()).QuantityIssued);
    }

    [Fact]
    public async Task Startup_RequiresTask08Permission_ThenMigratesIdempotentlyOnTestDatabase()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = Open(connection);
        await db.GetService<IMigrator>().MigrateAsync(Previous);
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            DbInitializer.ApplyMigrationsAsync(db, new ConfigurationBuilder().Build()));
        Assert.Contains("CPMS_ALLOW_TASK08_MIGRATION", error.Message);
        var allowed = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            { ["CPMS_ALLOW_TASK08_MIGRATION"] = "true", ["CPMS_ALLOW_TASK09_MIGRATION"] = "true",
              ["CPMS_ALLOW_TASK11_MIGRATION"] = "true", ["CPMS_ALLOW_TASK12_MIGRATION"] = "true" }).Build();
        await DbInitializer.ApplyMigrationsAsync(db, allowed);
        await DbInitializer.ApplyMigrationsAsync(db, allowed);
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        Assert.False(db.Database.HasPendingModelChanges());
    }

    private static ApplicationDbContext Open(SqliteConnection connection) =>
        new(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options);

    private static async Task SeedLegacy(ApplicationDbContext db)
    {
        await db.GetService<IMigrator>().MigrateAsync(Previous);
        await db.Database.ExecuteSqlRawAsync("""
            INSERT INTO "AspNetUsers" ("Id","IsActive","EmailConfirmed","PhoneNumberConfirmed","TwoFactorEnabled","LockoutEnabled","AccessFailedCount")
            VALUES ('old-user',1,0,0,0,0,0);
            INSERT INTO "Projects" ("ProjectCode","Name","StartDate","ExpectedEndDate","Budget","Status","CreatedAt","UpdatedAt","IsArchived")
            VALUES ('OLD-P','Old project','2026-01-01','2027-01-01','0',2,'2026-01-01','2026-01-01',0);
            INSERT INTO "Tasks" ("ProjectId","Title","Priority","PlannedStartDate","PlannedEndDate","Status","PercentComplete","RequiresInspection","CreatedAt","UpdatedAt","ConcurrencyStamp")
            VALUES (1,'Old task',1,'2026-01-01','2027-01-01',0,'0',0,'2026-01-01','2026-01-01','old-task-stamp');
            INSERT INTO "Materials" ("MaterialCode","Name","Unit","CurrentStock","IsActive")
            VALUES (' old-m ','Vật tư cũ','kg','8',1);
            INSERT INTO "MaterialRequests" ("ProjectId","TaskId","RequestedById","Status","RequestedAt","ApprovedById","ApprovedAt")
            VALUES (1,1,'old-user',3,'2026-01-01','old-user','2026-01-02');
            INSERT INTO "MaterialRequestItems" ("MaterialRequestId","MaterialId","QuantityRequested","QuantityIssued")
            VALUES (1,1,'2','2');
            INSERT INTO "MaterialTransactions" ("MaterialId","MaterialRequestId","ProjectId","TaskId","Quantity","Type","PerformedById","CreatedAt")
            VALUES (1,1,1,1,'2',1,'old-user','2026-01-03');
            """);
    }
}
