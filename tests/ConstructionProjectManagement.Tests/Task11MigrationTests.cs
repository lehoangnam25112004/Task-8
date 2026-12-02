using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Models;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;

namespace ConstructionProjectManagement.Tests;

public sealed class Task11MigrationTests
{
    [Fact]
    public async System.Threading.Tasks.Task Upgrade_PreservesLegacyColumnsAndBackfillsHonestResponseProvenance()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options);
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync("20261128065458_Task10ConstructionLogWorkflow");
        await db.Database.ExecuteSqlRawAsync("""
            INSERT INTO "AspNetUsers" ("Id", "FullName", "IsActive", "EmailConfirmed", "PhoneNumberConfirmed", "TwoFactorEnabled", "LockoutEnabled", "AccessFailedCount")
            VALUES ('legacy-user', 'Người phản hồi cũ', 1, 0, 0, 0, 0, 0);
            INSERT INTO "Projects" ("ProjectCode", "Name", "StartDate", "ExpectedEndDate", "Budget", "Status", "CreatedAt", "UpdatedAt", "IsArchived")
            VALUES ('LEGACY11', 'Legacy project', '2026-01-01', '2027-01-01', '0', 2, '2026-01-01', '2026-01-01', 0);
            INSERT INTO "Tasks" ("ProjectId", "Title", "Priority", "PlannedStartDate", "PlannedEndDate", "Status", "PercentComplete", "RequiresInspection", "CreatedAt", "UpdatedAt", "ConcurrencyStamp")
            VALUES (1, 'Legacy task', 1, '2026-01-01', '2027-01-01', 3, '75', 1, '2026-01-01', '2026-01-01', '00000000-0000-0000-0000-000000000001');
            INSERT INTO "Incidents" ("ProjectId", "TaskId", "Title", "Description", "Priority", "Status", "ReportedById", "CreatedAt", "Resolution", "ResolvedAt")
            VALUES (1, 1, 'Legacy incident', 'Legacy details', 2, 2, 'legacy-user', '2026-01-01', 'Fixed', '2026-01-02');
            INSERT INTO "RfiRequests" ("ProjectId", "TaskId", "Subject", "Question", "Response", "Status", "CreatedById", "RespondedById", "CreatedAt", "RespondedAt")
            VALUES (1, 1, 'Legacy RFI', 'Original question', 'Original response', 1, 'legacy-user', 'legacy-user', '2026-01-01', '2026-01-02');
            INSERT INTO "RfiRequests" ("ProjectId", "Subject", "Question", "Response", "Status", "CreatedById", "CreatedAt")
            VALUES (1, 'Unknown actor RFI', 'Question', 'Unattributed response', 2, 'legacy-user', '2026-01-01');
            INSERT INTO "InspectionRequests" ("ProjectId", "TaskId", "Result", "RequestedById", "RequestedAt")
            VALUES (1, 1, 0, 'legacy-user', '2026-01-01');
            INSERT INTO "InspectionHistories" ("InspectionRequestId", "Result", "Notes", "InspectedById", "InspectedAt")
            VALUES (1, 0, 'Legacy inspection note', 'legacy-user', '2026-01-01');
            """);
        var snapshots = new Dictionary<string, (string[] Columns, List<string> Rows)>();
        foreach (var table in new[] { "Incidents", "RfiRequests", "InspectionRequests", "InspectionHistories", "Tasks" })
        {
            using var command = connection.CreateCommand();
            command.CommandText = $"PRAGMA table_info(\"{table}\")";
            var columns = new List<string>();
            await using (var reader = await command.ExecuteReaderAsync())
                while (await reader.ReadAsync()) columns.Add(reader.GetString(1));
            snapshots.Add(table, (columns.ToArray(), await ReadRowsAsync(connection, table, columns)));
        }
        await migrator.MigrateAsync();
        Assert.False(db.Database.HasPendingModelChanges());
        foreach (var (table, snapshot) in snapshots)
            Assert.Equal(snapshot.Rows, await ReadRowsAsync(connection, table, snapshot.Columns));
        var incident = await db.Incidents.SingleAsync();
        Assert.Equal(IncidentStatus.Resolved, incident.Status);
        Assert.Null(incident.IncidentCode);
        Assert.Equal(Guid.Empty, incident.RowVersion);
        var revisions = await db.RfiResponses.OrderBy(item => item.RfiRequestId).ToListAsync();
        Assert.Equal(2, revisions.Count);
        Assert.All(revisions, item => Assert.True(item.IsLegacy));
        Assert.Equal("Original response", revisions[0].ResponseText);
        Assert.Equal("legacy-user", revisions[0].RespondedById);
        Assert.Equal("Người phản hồi cũ", revisions[0].ActorDisplayName);
        Assert.False(revisions[0].IsAccepted);
        Assert.Null(revisions[1].RespondedById);
        Assert.Null(revisions[1].RespondedAt);
        Assert.Equal("Không xác định (legacy)", revisions[1].ActorDisplayName);
        Assert.True(revisions[1].IsAccepted);
        using var check = connection.CreateCommand();
        check.CommandText = "PRAGMA foreign_key_check";
        await using var violations = await check.ExecuteReaderAsync();
        Assert.False(await violations.ReadAsync());
    }

    [Fact]
    public async System.Threading.Tasks.Task Startup_RequiresExplicitTask11OptIn()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options);
        await db.GetService<IMigrator>().MigrateAsync("20261128065458_Task10ConstructionLogWorkflow");
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            DbInitializer.ApplyMigrationsAsync(db, new ConfigurationBuilder().Build()));
        Assert.Contains("CPMS_ALLOW_TASK11_MIGRATION", error.Message);
        Assert.Contains(await db.Database.GetPendingMigrationsAsync(), item => item.EndsWith("_Task11QualityCompletion"));
        var task11Only = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        { ["CPMS_ALLOW_TASK11_MIGRATION"] = "true" }).Build();
        var task12Error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            DbInitializer.ApplyMigrationsAsync(db, task11Only));
        Assert.Contains("CPMS_ALLOW_TASK12_MIGRATION", task12Error.Message);
        var allowed = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        { ["CPMS_ALLOW_TASK11_MIGRATION"] = "true", ["CPMS_ALLOW_TASK12_MIGRATION"] = "true" }).Build();
        await DbInitializer.ApplyMigrationsAsync(db, allowed);
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
    }

    private static async System.Threading.Tasks.Task<List<string>> ReadRowsAsync(
        SqliteConnection connection, string table, IEnumerable<string> columns)
    {
        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {string.Join(",", columns.Select(column => $"\"{column}\""))} FROM \"{table}\" ORDER BY Id";
        await using var reader = await command.ExecuteReaderAsync();
        var rows = new List<string>();
        while (await reader.ReadAsync())
            rows.Add(System.Text.Json.JsonSerializer.Serialize(Enumerable.Range(0, reader.FieldCount)
                .Select(index => reader.IsDBNull(index) ? null : reader.GetValue(index)).ToArray()));
        return rows;
    }
}
