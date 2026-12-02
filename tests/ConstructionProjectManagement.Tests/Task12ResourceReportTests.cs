using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.Services;
using ConstructionProjectManagement.ViewModels;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TaskEntity = ConstructionProjectManagement.Models.Task;
using Task = System.Threading.Tasks.Task;

namespace ConstructionProjectManagement.Tests;

public sealed class Task12ResourceReportTests : IAsyncLifetime
{
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private ApplicationDbContext db = null!;
    private Project project = null!;
    private readonly Dictionary<string, ApplicationUser> users = [];
    private ResourceReportService Service => new(db, new ConstructionLogAccessService(db), TimeProvider.System);
    private ResourceSnapshotService Snapshots => new(db, Service, new ConstructionLogAccessService(db),
        TimeProvider.System, NullLogger<ResourceSnapshotService>.Instance);
    private ResourceReportFilter Filter => new()
    {
        ProjectId = project.Id, StartDate = new DateTime(2026, 3, 1), EndDate = new DateTime(2026, 3, 3)
    };

    public async Task InitializeAsync()
    {
        await connection.OpenAsync();
        db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options);
        await db.Database.MigrateAsync();
        project = new Project { ProjectCode = "RESOURCE", Name = "Resource", ClientName = "Client A", Status = ProjectStatus.InProgress };
        db.Projects.Add(project);
        foreach (var name in RoleNames.All)
        {
            var role = new IdentityRole(name) { NormalizedName = name.ToUpperInvariant() };
            var user = new ApplicationUser { UserName = name, IsActive = true, OrganizationName = "Client A" };
            users.Add(name, user);
            db.AddRange(role, user);
            db.UserRoles.Add(new IdentityUserRole<string> { UserId = user.Id, RoleId = role.Id });
            project.Members.Add(new ProjectMember { UserId = user.Id, IsActive = true });
        }
        await db.SaveChangesAsync();
    }

    public async Task DisposeAsync()
    {
        await db.DisposeAsync();
        await connection.DisposeAsync();
    }

    [Fact]
    public async Task ReportSeparatesSourcesRespectsLogStatusAndUsesInclusivePeriod()
    {
        var manager = users[RoleNames.ProjectManager].Id;
        var material = new Material { MaterialCode = "M", Name = "Steel", Unit = "kg" };
        var equipment = new Equipment { EquipmentCode = "E", Name = "Crane" };
        db.AddRange(material, equipment);
        await db.SaveChangesAsync();
        var log = new ConstructionLog { ProjectId = project.Id, CreatedById = manager,
            LogDate = new DateTime(2026, 3, 3), Status = ConstructionLogStatus.Confirmed,
            Workforces = [new ConstructionLogWorkforce { RoleOrTrade = "Builder", Headcount = 3 }],
            Materials = [new ConstructionLogMaterial { MaterialNameSnapshot = "Steel", Unit = "kg", QuantityUsed = 2 }],
            Equipments = [new ConstructionLogEquipment { EquipmentId = equipment.Id, OperatingHours = 4 }] };
        var draft = new ConstructionLog { ProjectId = project.Id, CreatedById = manager,
            LogDate = new DateTime(2026, 3, 3), Status = ConstructionLogStatus.Draft,
            Workforces = [new ConstructionLogWorkforce { RoleOrTrade = "Draft only", Headcount = 9 }] };
        db.ConstructionLogs.AddRange(log, draft);
        var startUtc = new DateTime(2026, 2, 28, 17, 0, 0);
        var endUtc = new DateTime(2026, 3, 3, 17, 0, 0);
        db.MaterialTransactions.AddRange(
            new MaterialTransaction { ProjectId = project.Id, MaterialId = material.Id, PerformedById = manager,
                Type = MaterialTransactionType.Issue, Quantity = -7, QuantityBefore = 10, QuantityAfter = 3, CreatedAt = startUtc },
            new MaterialTransaction { ProjectId = project.Id, MaterialId = material.Id, PerformedById = manager,
                Type = MaterialTransactionType.Issue, Quantity = -9, QuantityBefore = 10, QuantityAfter = 1, CreatedAt = endUtc });
        db.EquipmentAssignments.AddRange(
            new EquipmentAssignment { ProjectId = project.Id, EquipmentId = equipment.Id, AssignedToId = manager,
                HandedOverAt = startUtc.AddDays(-1), ReturnedAt = startUtc },
            new EquipmentAssignment { ProjectId = project.Id, EquipmentId = equipment.Id, AssignedToId = manager,
                HandedOverAt = endUtc });
        await db.SaveChangesAsync();
        var report = (await Service.GetAsync(Filter, manager)).Data!;
        Assert.DoesNotContain(report.Rows, x => x.Name == "Draft only");
        Assert.Equal(3, Assert.Single(report.Rows, x => x.Source == "Nhật ký nhân lực").Quantity);
        Assert.Equal(2, Assert.Single(report.Rows, x => x.Source == "Nhật ký vật tư").Quantity);
        Assert.Equal(-7, Assert.Single(report.Rows, x => x.Source == "Phiếu kho (Issue)").Quantity);
        Assert.Equal(4, Assert.Single(report.Rows, x => x.Source == "Nhật ký giờ máy").Quantity);
        Assert.Single(report.EquipmentAssignments);
        var workforce = Assert.Single(report.Rows, x => x.SourceKind == ResourceSourceKind.Workforce);
        Assert.Equal(Assert.Single(log.Workforces).Id, workforce.SourceId);
        Assert.Equal(log.Id, workforce.LogId);
        Assert.Equal(log.RowVersion, workforce.LogVersion);
        var stock = Assert.Single(report.Rows, x => x.SourceKind == ResourceSourceKind.StockTransaction);
        Assert.True(stock.SourceId > 0);
        Assert.Null(stock.LogId);
        Assert.True(Assert.Single(report.EquipmentAssignments).SourceId > 0);
        var ms = (await Service.GetAsync(Filter, users[RoleNames.MaterialsStaff].Id)).Data!;
        Assert.Empty(ms.EquipmentAssignments);
        Assert.DoesNotContain(ms.Rows, x => x.Source is "Nhật ký nhân lực" or "Nhật ký giờ máy");
        Assert.Equal(2, Assert.Single(ms.Rows, x => x.Source == "Nhật ký vật tư").Quantity);
    }

    [Fact]
    public async Task WorkerRequiresLogPermissionAndDirectTaskLinkWhileHybridClientIsScoped()
    {
        var worker = users[RoleNames.Worker];
        var manager = users[RoleNames.ProjectManager];
        var task = new TaskEntity { ProjectId = project.Id, Title = "Assigned",
            PlannedStartDate = new DateTime(2026, 3, 1), PlannedEndDate = new DateTime(2026, 3, 3),
            Assignments = [new TaskAssignment { UserId = worker.Id }] };
        db.Tasks.Add(task);
        await db.SaveChangesAsync();
        db.ConstructionLogs.AddRange(
            new ConstructionLog { ProjectId = project.Id, CreatedById = worker.Id, LogDate = new DateTime(2026, 3, 1),
                Status = ConstructionLogStatus.Locked, Workforces = [new ConstructionLogWorkforce { RoleOrTrade = "Unlinked", Headcount = 5 }],
                Activities = [new ConstructionLogActivity { TaskId = task.Id, ActivityDescription = "Linked", ActualQuantity = 2, Unit = "m" },
                    new ConstructionLogActivity { ActivityDescription = "Unlinked", ActualQuantity = 3, Unit = "m" }] },
            new ConstructionLog { ProjectId = project.Id, CreatedById = manager.Id, LogDate = new DateTime(2026, 3, 1),
                Status = ConstructionLogStatus.Confirmed,
                Activities = [new ConstructionLogActivity { TaskId = task.Id, ActivityDescription = "Hidden log", ActualQuantity = 1, Unit = "m" }] });
        await db.SaveChangesAsync();
        var report = (await Service.GetAsync(Filter, worker.Id)).Data!;
        Assert.Equal("Linked", Assert.Single(report.Rows).Name);
        var clientRole = await db.Roles.SingleAsync(x => x.Name == RoleNames.ClientRepresentative);
        db.UserRoles.Add(new IdentityUserRole<string> { UserId = worker.Id, RoleId = clientRole.Id });
        await db.SaveChangesAsync();
        Assert.Equal("Linked", Assert.Single((await Service.GetAsync(Filter, worker.Id)).Data!.Rows).Name);
        worker.OrganizationName = "Other";
        await db.SaveChangesAsync();
        Assert.Null((await Service.GetAsync(Filter, worker.Id)).Data);
    }

    [Fact]
    public async Task SnapshotPublishesFrozenPublicRowsWithoutStockAndRechecksSourceAccess()
    {
        var manager = users[RoleNames.ProjectManager];
        var director = users[RoleNames.ProjectDirector];
        var client = users[RoleNames.ClientRepresentative];
        var material = new Material { MaterialCode = "R", Name = "Steel", Unit = "kg" };
        db.Materials.Add(material);
        await db.SaveChangesAsync();
        var log = new ConstructionLog
        {
            ProjectId = project.Id, CreatedById = manager.Id, LogDate = new DateTime(2026, 3, 2),
            Status = ConstructionLogStatus.Confirmed,
            Workforces = [new ConstructionLogWorkforce { RoleOrTrade = "Builder", Headcount = 3 }]
        };
        db.ConstructionLogs.Add(log);
        db.MaterialTransactions.Add(new MaterialTransaction
        {
            ProjectId = project.Id, MaterialId = material.Id, PerformedById = manager.Id,
            Type = MaterialTransactionType.Issue, Quantity = -7, QuantityBefore = 10, QuantityAfter = 3,
            CreatedAt = new DateTime(2026, 3, 2)
        });
        await db.SaveChangesAsync();
        var (id, error) = await Snapshots.CreateAsync(new ProgressSnapshotCreate
        {
            ProjectIds = [project.Id], StartDate = Filter.StartDate, EndDate = Filter.EndDate
        }, manager.Id);
        Assert.Null(error);
        var internalReport = (await Snapshots.GetAsync(id!.Value, manager.Id)).Data!;
        Assert.Equal(2, Assert.Single(internalReport.Projects).Report.Rows.Count);
        Assert.Null((await Snapshots.GetAsync(id.Value, client.Id)).Data);
        var preview = (await Snapshots.GetClientPreviewAsync(id.Value, director.Id)).Data!;
        var publicReport = Assert.Single(preview.Projects).Report;
        Assert.Equal(3m, Assert.Single(publicReport.Rows).Quantity);
        Assert.DoesNotContain(publicReport.Totals, x => x.Source.StartsWith("Phiếu kho"));
        Assert.False((await Snapshots.PublishAsync(id.Value, Guid.NewGuid(), director.Id, null)).Succeeded);
        Assert.True((await Snapshots.PublishAsync(id.Value, preview.RowVersion, director.Id, null)).Succeeded);
        var workforce = await db.ConstructionLogWorkforces.SingleAsync();
        workforce.Headcount = 9;
        await db.SaveChangesAsync();
        var frozen = (await Snapshots.GetAsync(id.Value, client.Id)).Data!;
        Assert.Equal(3m, Assert.Single(Assert.Single(frozen.Projects).Report.Rows).Quantity);
        Assert.Equal(3m, Assert.Single(Assert.Single(frozen.Projects).Report.Totals).Quantity);
        log = await db.ConstructionLogs.SingleAsync(x => x.Id == log.Id);
        log.Status = ConstructionLogStatus.Draft;
        await db.SaveChangesAsync();
        Assert.Null((await Snapshots.GetAsync(id.Value, client.Id)).Data);
    }

    [Fact]
    public async Task SnapshotHybridRechecksAssignmentAndClientProjectScope()
    {
        var manager = users[RoleNames.ProjectManager];
        var worker = users[RoleNames.Worker];
        var clientRole = await db.Roles.SingleAsync(x => x.Name == RoleNames.ClientRepresentative);
        db.UserRoles.Add(new IdentityUserRole<string> { UserId = worker.Id, RoleId = clientRole.Id });
        var task = new TaskEntity { ProjectId = project.Id, Title = "Assigned",
            PlannedStartDate = Filter.StartDate, PlannedEndDate = Filter.EndDate,
            Assignments = [new TaskAssignment { UserId = worker.Id }] };
        db.Tasks.Add(task);
        await db.SaveChangesAsync();
        db.ConstructionLogs.Add(new ConstructionLog { ProjectId = project.Id, CreatedById = worker.Id,
            LogDate = new DateTime(2026, 3, 2), Status = ConstructionLogStatus.Confirmed,
            Activities = [new ConstructionLogActivity { TaskId = task.Id, ActivityDescription = "Assigned",
                ActualQuantity = 4, Unit = "m" }] });
        await db.SaveChangesAsync();
        var (id, error) = await Snapshots.CreateAsync(new ProgressSnapshotCreate
        {
            ProjectIds = [project.Id], StartDate = Filter.StartDate, EndDate = Filter.EndDate
        }, manager.Id);
        Assert.Null(error);
        Assert.NotNull((await Snapshots.GetAsync(id!.Value, worker.Id)).Data);
        Assert.Null((await Snapshots.GetForExportAsync(id.Value, worker.Id)).Data);
        var assignment = await db.TaskAssignments.SingleAsync(x => x.TaskId == task.Id && x.UserId == worker.Id);
        db.TaskAssignments.Remove(assignment);
        await db.SaveChangesAsync();
        Assert.Null((await Snapshots.GetAsync(id.Value, worker.Id)).Data);
        db.TaskAssignments.Add(new TaskAssignment { TaskId = task.Id, UserId = worker.Id });
        worker.OrganizationName = "Other client";
        await db.SaveChangesAsync();
        Assert.Null((await Snapshots.GetAsync(id.Value, worker.Id)).Data);
    }

    [Fact]
    public async Task MultiProjectSnapshotIsDeniedCompletelyWhenClientLosesOneProject()
    {
        var manager = users[RoleNames.ProjectManager];
        var director = users[RoleNames.ProjectDirector];
        var client = users[RoleNames.ClientRepresentative];
        var second = new Project { ProjectCode = "RESOURCE2", Name = "Resource 2",
            ClientName = "Client A", Status = ProjectStatus.InProgress };
        foreach (var user in new[] { manager, director, client })
            second.Members.Add(new ProjectMember { UserId = user.Id, IsActive = true });
        db.Projects.Add(second);
        await db.SaveChangesAsync();
        foreach (var current in new[] { project, second })
            db.ConstructionLogs.Add(new ConstructionLog { ProjectId = current.Id, CreatedById = manager.Id,
                LogDate = new DateTime(2026, 3, 2), Status = ConstructionLogStatus.Confirmed,
                Workforces = [new ConstructionLogWorkforce { RoleOrTrade = current.ProjectCode, Headcount = 2 }] });
        await db.SaveChangesAsync();
        var (id, error) = await Snapshots.CreateAsync(new ProgressSnapshotCreate
        {
            ProjectIds = [project.Id, second.Id], StartDate = Filter.StartDate, EndDate = Filter.EndDate
        }, manager.Id);
        Assert.Null(error);
        var preview = (await Snapshots.GetClientPreviewAsync(id!.Value, director.Id)).Data!;
        Assert.True((await Snapshots.PublishAsync(id.Value, preview.RowVersion, director.Id, null)).Succeeded);
        Assert.Equal(2, (await Snapshots.GetForExportAsync(id.Value, client.Id)).Data!.Projects.Count);
        var membership = await db.ProjectMembers.SingleAsync(x => x.ProjectId == second.Id && x.UserId == client.Id);
        membership.IsActive = false;
        await db.SaveChangesAsync();
        Assert.Null((await Snapshots.GetAsync(id.Value, client.Id)).Data);
        Assert.Null((await Snapshots.GetForExportAsync(id.Value, client.Id)).Data);
    }

    [Fact]
    public async Task PublishedSnapshotRejectsChangedSourceTaskLinkWithoutExposingTrace()
    {
        var manager = users[RoleNames.ProjectManager];
        var director = users[RoleNames.ProjectDirector];
        var client = users[RoleNames.ClientRepresentative];
        var task = new TaskEntity { ProjectId = project.Id, Title = "Task",
            PlannedStartDate = Filter.StartDate, PlannedEndDate = Filter.EndDate };
        db.Tasks.Add(task);
        await db.SaveChangesAsync();
        db.ConstructionLogs.Add(new ConstructionLog { ProjectId = project.Id, CreatedById = manager.Id,
            LogDate = new DateTime(2026, 3, 2), Status = ConstructionLogStatus.Confirmed,
            Activities = [new ConstructionLogActivity { TaskId = task.Id, ActivityDescription = "Activity",
                ActualQuantity = 4, Unit = "m" }] });
        await db.SaveChangesAsync();
        var (id, error) = await Snapshots.CreateAsync(new ProgressSnapshotCreate
        {
            ProjectIds = [project.Id], StartDate = Filter.StartDate, EndDate = Filter.EndDate
        }, manager.Id);
        Assert.Null(error);
        var preview = (await Snapshots.GetClientPreviewAsync(id!.Value, director.Id)).Data!;
        Assert.Null(Assert.Single(Assert.Single(preview.Projects).Report.Rows).ScopeTaskId);
        Assert.True((await Snapshots.PublishAsync(id.Value, preview.RowVersion, director.Id, null)).Succeeded);
        Assert.NotNull((await Snapshots.GetAsync(id.Value, client.Id)).Data);
        var activity = await db.ConstructionLogActivities.SingleAsync();
        activity.TaskId = null;
        await db.SaveChangesAsync();
        Assert.Null((await Snapshots.GetAsync(id.Value, client.Id)).Data);
        Assert.Null((await Snapshots.GetForExportAsync(id.Value, client.Id)).Data);
    }

    [Theory]
    [InlineData(ProjectStatus.Completed, false)]
    [InlineData(ProjectStatus.Cancelled, false)]
    [InlineData(ProjectStatus.InProgress, true)]
    public async Task ClosedProjectAllowsInternalExportButNotUnpublishedClient(ProjectStatus status, bool archived)
    {
        var manager = users[RoleNames.ProjectManager];
        var (id, error) = await Snapshots.CreateAsync(new ProgressSnapshotCreate
        {
            ProjectIds = [project.Id], StartDate = Filter.StartDate, EndDate = Filter.EndDate
        }, manager.Id);
        Assert.Null(error);
        project = await db.Projects.SingleAsync(x => x.Id == project.Id);
        project.Status = status;
        project.IsArchived = archived;
        await db.SaveChangesAsync();
        Assert.NotNull((await Snapshots.GetForExportAsync(id!.Value, manager.Id)).Data);
        Assert.Null((await Snapshots.GetForExportAsync(id.Value, users[RoleNames.ClientRepresentative].Id)).Data);
    }
}
