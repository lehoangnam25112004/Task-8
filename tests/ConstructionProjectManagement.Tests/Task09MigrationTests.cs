using ConstructionProjectManagement.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;

namespace ConstructionProjectManagement.Tests;

public sealed class Task09MigrationTests
{
    private const string Previous = "20261125102506_Task08MaterialsCompletion";

    [Fact]
    public async Task CategoryCatalog_ImportsLegacyValuesWithoutChangingEquipment()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = Open(connection);
        await db.GetService<IMigrator>().MigrateAsync("20261215060152_MaterialCategoryCatalog");
        await db.Database.ExecuteSqlRawAsync("""
            INSERT INTO "Equipment" ("EquipmentCode","Name","Category","Status","IsActive","ConcurrencyStamp")
            VALUES ('LEGACY-GROUP-1','Legacy 1','  Nhóm   cũ  ',0,1,'00000000-0000-0000-0000-000000000001'),
                   ('LEGACY-GROUP-2','Legacy 2','nhóm cũ',0,1,'00000000-0000-0000-0000-000000000002');
            """);
        await db.Database.MigrateAsync();
        await db.Database.MigrateAsync();
        Assert.Equal(1, await db.EquipmentCategories.CountAsync(item => item.NormalizedName == "NHÓM CŨ"));
        Assert.Equal("  Nhóm   cũ  ", (await db.Equipment.SingleAsync(item => item.EquipmentCode == "LEGACY-GROUP-1")).Category);
        Assert.Equal(6, await db.EquipmentCategories.CountAsync(item => item.NormalizedName != "NHÓM CŨ"));
        Assert.False(db.Database.HasPendingModelChanges());
    }

    [Fact]
    public async Task Upgrade_PreservesLegacyAssignmentsWithoutInventingHistory()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = Open(connection);
        await SeedLegacyAsync(db);

        await db.Database.MigrateAsync();

        var equipment = await db.Equipment.SingleAsync();
        var assignment = await db.EquipmentAssignments.SingleAsync();
        Assert.Equal("OLD-EQ", equipment.EquipmentCode);
        Assert.Null(equipment.CreatedAt);
        Assert.Equal("old-user", assignment.AssignedToId);
        Assert.Equal("old-user", assignment.HandedOverById);
        Assert.Equal("Legacy note", assignment.Notes);
        Assert.Null(assignment.HandoverCondition);
        Assert.Null(assignment.ReturnedAt);
        Assert.Empty(await db.EquipmentAuditLogs.ToListAsync());
        await db.Database.ExecuteSqlRawAsync("""
            INSERT INTO "Equipment" ("EquipmentCode","Name","Status","IsActive","ConcurrencyStamp")
            VALUES ('équip','Unicode',0,1,'00000000-0000-0000-0000-000000000001')
            """);
        await Assert.ThrowsAsync<SqliteException>(() => db.Database.ExecuteSqlRawAsync("""
            INSERT INTO "Equipment" ("EquipmentCode","Name","Status","IsActive","ConcurrencyStamp")
            VALUES (' ÉQUIP ','Duplicate',0,1,'00000000-0000-0000-0000-000000000002')
            """));
        Assert.False(db.Database.HasPendingModelChanges());
        await using var check = connection.CreateCommand();
        check.CommandText = "PRAGMA foreign_key_check";
        await using var violations = await check.ExecuteReaderAsync();
        Assert.False(await violations.ReadAsync());
    }

    [Fact]
    public async Task Upgrade_RejectsNormalizedCodeCollisionsWithoutChangingRows()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = Open(connection);
        await SeedLegacyAsync(db);
        await db.Database.ExecuteSqlRawAsync("""
            INSERT INTO "Equipment" ("EquipmentCode","Name","Status","IsActive")
            VALUES (' old-eq ','Other',0,1)
            """);

        var allowed = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            { ["CPMS_ALLOW_TASK09_MIGRATION"] = "true" }).Build();
        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => DbInitializer.ApplyMigrationsAsync(db, allowed));
        Assert.Contains("OLD-EQ", error.Message);
        await Assert.ThrowsAsync<SqliteException>(() => db.Database.MigrateAsync());
        Assert.Contains(await db.Database.GetPendingMigrationsAsync(),
            migration => migration.EndsWith("_Task09EquipmentManagement"));
        Assert.Equal(2, await db.Database.SqlQueryRaw<int>(
            """SELECT COUNT(*) AS "Value" FROM "Equipment" """).SingleAsync());
    }

    private static ApplicationDbContext Open(SqliteConnection connection) =>
        new(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options);

    private static async Task SeedLegacyAsync(ApplicationDbContext db)
    {
        await db.GetService<IMigrator>().MigrateAsync(Previous);
        await db.Database.ExecuteSqlRawAsync("""
            INSERT INTO "AspNetUsers" ("Id","IsActive","EmailConfirmed","PhoneNumberConfirmed","TwoFactorEnabled","LockoutEnabled","AccessFailedCount")
            VALUES ('old-user',1,0,0,0,0,0);
            INSERT INTO "Projects" ("ProjectCode","Name","StartDate","ExpectedEndDate","Budget","Status","CreatedAt","UpdatedAt","IsArchived")
            VALUES ('OLD-P','Old project','2026-01-01','2027-01-01','0',2,'2026-01-01','2026-01-01',0);
            INSERT INTO "Equipment" ("EquipmentCode","Name","Status","IsActive")
            VALUES ('OLD-EQ','Old equipment',1,1);
            INSERT INTO "EquipmentAssignments" ("EquipmentId","ProjectId","AssignedToId","HandedOverById","HandedOverAt","Notes")
            VALUES (1,1,'old-user','old-user','2026-01-01','Legacy note');
            """);
    }
}
