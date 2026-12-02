using ConstructionProjectManagement.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;

namespace ConstructionProjectManagement.Tests;

public sealed class Task12MigrationTests
{
    [Theory]
    [InlineData("20261128111342_Task11QualityCompletion")]
    [InlineData("20261128143329_Task12CostHandoverReporting")]
    public async System.Threading.Tasks.Task EveryPendingTask12MigrationRequiresOptIn(string priorMigration)
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options);
        await db.GetService<IMigrator>().MigrateAsync(priorMigration);
        var before = (await db.Database.GetAppliedMigrationsAsync()).ToArray();
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            DbInitializer.ApplyMigrationsAsync(db, new ConfigurationBuilder().Build()));
        Assert.Contains("CPMS_ALLOW_TASK12_MIGRATION", error.Message);
        Assert.Equal(before, await db.Database.GetAppliedMigrationsAsync());
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            { ["CPMS_ALLOW_TASK12_MIGRATION"] = "true" }).Build();
        await DbInitializer.ApplyMigrationsAsync(db, configuration);
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        Assert.False(db.Database.HasPendingModelChanges());
    }

    [Fact]
    public async System.Threading.Tasks.Task UpgradePreservesLegacyExpenseAndHandoverWithoutInventingApproval()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options);
        await db.GetService<IMigrator>().MigrateAsync("20261128111342_Task11QualityCompletion");
        await db.Database.ExecuteSqlRawAsync("""
            INSERT INTO "AspNetUsers" ("Id", "IsActive", "EmailConfirmed", "PhoneNumberConfirmed", "TwoFactorEnabled", "LockoutEnabled", "AccessFailedCount")
            VALUES ('legacy', 1, 0, 0, 0, 0, 0);
            INSERT INTO "Projects" ("ProjectCode", "Name", "StartDate", "ExpectedEndDate", "Budget", "Status", "CreatedAt", "UpdatedAt", "IsArchived")
            VALUES ('T12-LEGACY', 'Legacy', '2026-01-01', '2027-01-01', '123.45', 2, '2026-01-01', '2026-01-01', 0);
            INSERT INTO "ProjectExpenses" ("ProjectId", "Category", "Description", "Amount", "ExpenseDate", "RecordedById")
            VALUES (1, 'Legacy category', 'Legacy expense', '12.34', '2026-01-02', 'legacy');
            INSERT INTO "ProjectHandovers" ("ProjectId", "Title", "Notes", "HandedOverById", "ReceivedByName", "HandoverDate", "IsConfirmed", "ConfirmedAt")
            VALUES (1, 'Legacy handover', 'Original note', 'legacy', 'Receiver', '2026-01-03', 1, '2026-01-04');
            """);
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            { ["CPMS_ALLOW_TASK12_MIGRATION"] = "true" }).Build();
        await DbInitializer.ApplyMigrationsAsync(db, config);
        var expense = await db.ProjectExpenses.SingleAsync();
        Assert.Equal("Legacy category", expense.Category);
        Assert.Equal("Legacy expense", expense.Description);
        Assert.Equal(12.34m, expense.Amount);
        Assert.Null(expense.Status);
        Assert.Null(expense.ConfirmedById);
        var handover = await db.ProjectHandovers.SingleAsync();
        Assert.Equal("Legacy handover", handover.Title);
        Assert.Equal("Original note", handover.Notes);
        Assert.True(handover.IsConfirmed);
        Assert.Equal(new DateTime(2026, 1, 4), handover.ConfirmedAt);
        Assert.Null(handover.Status);
        Assert.Null(handover.AcceptedById);
        Assert.Empty(await db.ExpenseHistories.ToListAsync());
        Assert.Empty(await db.HandoverHistories.ToListAsync());
        using var check = connection.CreateCommand();
        check.CommandText = "PRAGMA foreign_key_check";
        await using var reader = await check.ExecuteReaderAsync();
        Assert.False(await reader.ReadAsync());
    }
}
