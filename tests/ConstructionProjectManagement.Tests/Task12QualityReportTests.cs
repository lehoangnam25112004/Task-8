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

public sealed class Task12QualityReportTests : IAsyncLifetime
{
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private ApplicationDbContext db = null!;
    private Project project = null!;
    private readonly Dictionary<string, ApplicationUser> users = [];
    private QualityReportService Service => new(db, TimeProvider.System);
    private QualitySnapshotService Snapshots => new(db, Service, TimeProvider.System, NullLogger<QualitySnapshotService>.Instance);
    private QualityReportFilter Filter => new()
    {
        ProjectId = project.Id, StartDate = new DateTime(2026, 3, 1), EndDate = new DateTime(2026, 3, 3)
    };

    public async Task InitializeAsync()
    {
        await connection.OpenAsync();
        db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options);
        await db.Database.MigrateAsync();
        project = new Project { ProjectCode = "QUALITY", Name = "Quality", ClientName = "Client A", Status = ProjectStatus.InProgress };
        db.Projects.Add(project);
        foreach (var roleName in RoleNames.All)
        {
            var role = new IdentityRole(roleName) { NormalizedName = roleName.ToUpperInvariant() };
            var user = new ApplicationUser { UserName = roleName, IsActive = true, OrganizationName = "Client A" };
            users.Add(roleName, user);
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
    public async Task UsesUtc7PeriodAndLatestOutsidePeriodWithoutLeakingHiddenInspection()
    {
        var task = new TaskEntity { ProjectId = project.Id, Title = "Task",
            PlannedStartDate = new DateTime(2026, 3, 1), PlannedEndDate = new DateTime(2026, 3, 3) };
        db.Tasks.Add(task);
        await db.SaveChangesAsync();
        var manager = users[RoleNames.ProjectManager].Id;
        var startUtc = new DateTime(2026, 2, 28, 17, 0, 0, DateTimeKind.Utc);
        var endUtc = new DateTime(2026, 3, 3, 17, 0, 0, DateTimeKind.Utc);
        db.Incidents.AddRange(
            new Incident { ProjectId = project.Id, Title = "Occurred", Description = "A", ReportedById = manager,
                Category = IncidentCategory.Materials, OccurredAt = endUtc.AddTicks(-1), CreatedAt = endUtc.AddDays(1) },
            new Incident { ProjectId = project.Id, Title = "Fallback", Description = "B", ReportedById = manager,
                Category = IncidentCategory.Materials, CreatedAt = startUtc },
            new Incident { ProjectId = project.Id, Title = "Outside", Description = "C", ReportedById = manager,
                Category = IncidentCategory.Materials, OccurredAt = endUtc, CreatedAt = startUtc });
        db.RfiRequests.AddRange(
            new RfiRequest { ProjectId = project.Id, Subject = "Inside", Question = "Q", CreatedById = manager,
                IsMaterialsRelated = true, CreatedAt = endUtc.AddTicks(-1) },
            new RfiRequest { ProjectId = project.Id, Subject = "Outside", Question = "Q", CreatedById = manager,
                IsMaterialsRelated = true, CreatedAt = endUtc });
        db.InspectionRequests.AddRange(
            new InspectionRequest { ProjectId = project.Id, TaskId = task.Id, RequestedById = manager,
                RequestedAt = startUtc, Result = InspectionResult.Passed, IsMaterialsRelated = true },
            new InspectionRequest { ProjectId = project.Id, TaskId = task.Id, RequestedById = manager,
                RequestedAt = endUtc, Result = InspectionResult.Failed, IsMaterialsRelated = false });
        await db.SaveChangesAsync();
        var managerReport = (await Service.GetAsync(Filter, manager)).Data!;
        Assert.Equal(2, managerReport.Incidents.Count);
        Assert.Equal("Inside", Assert.Single(managerReport.Rfis).Subject);
        var managerGroup = Assert.Single(managerReport.Inspections);
        Assert.Equal(InspectionResult.Passed, Assert.Single(managerGroup.History).Result);
        Assert.True(managerGroup.LatestVisible);
        Assert.Equal(InspectionResult.Failed, managerGroup.Latest!.Result);
        var materialsReport = (await Service.GetAsync(Filter, users[RoleNames.MaterialsStaff].Id)).Data!;
        var materialsGroup = Assert.Single(materialsReport.Inspections);
        Assert.False(materialsGroup.LatestVisible);
        Assert.Null(materialsGroup.Latest);
        Assert.Equal(InspectionResult.Passed, Assert.Single(materialsGroup.History).Result);
    }

    [Fact]
    public async Task ClientHybridUsesOnlyInternalLiveQualityPermissionsAndCurrentClientScope()
    {
        var manager = users[RoleNames.ProjectManager].Id;
        db.RfiRequests.AddRange(
            new RfiRequest { ProjectId = project.Id, Subject = "Materials", Question = "Q", CreatedById = manager,
                IsMaterialsRelated = true, CreatedAt = new DateTime(2026, 3, 2) },
            new RfiRequest { ProjectId = project.Id, Subject = "Other", Question = "Q", CreatedById = manager,
                IsMaterialsRelated = false, CreatedAt = new DateTime(2026, 3, 2) });
        await db.SaveChangesAsync();
        Assert.Null((await Service.GetAsync(Filter, users[RoleNames.ClientRepresentative].Id)).Data);
        var ms = users[RoleNames.MaterialsStaff];
        var clientRole = await db.Roles.SingleAsync(x => x.Name == RoleNames.ClientRepresentative);
        db.UserRoles.Add(new IdentityUserRole<string> { UserId = ms.Id, RoleId = clientRole.Id });
        await db.SaveChangesAsync();
        var report = (await Service.GetAsync(Filter, ms.Id)).Data!;
        Assert.Equal("Materials", Assert.Single(report.Rfis).Subject);
        ms.OrganizationName = "Other client";
        await db.SaveChangesAsync();
        Assert.Null((await Service.GetAsync(Filter, ms.Id)).Data);
    }

    [Fact]
    public async Task QualitySnapshotPublishesFrozenPublicProjectionAndRechecksSourcePermissions()
    {
        var manager = users[RoleNames.ProjectManager];
        var director = users[RoleNames.ProjectDirector];
        var client = users[RoleNames.ClientRepresentative];
        var publicIncident = new Incident { ProjectId = project.Id, Title = "Public", Description = "A",
            ReportedById = manager.Id, IsInternal = false, CreatedAt = new DateTime(2026, 3, 2) };
        var internalIncident = new Incident { ProjectId = project.Id, Title = "Internal", Description = "B",
            ReportedById = manager.Id, IsInternal = true, CreatedAt = new DateTime(2026, 3, 2) };
        db.Incidents.AddRange(publicIncident, internalIncident);
        await db.SaveChangesAsync();
        var (id, error) = await Snapshots.CreateAsync(new ProgressSnapshotCreate
        {
            ProjectIds = [project.Id], StartDate = Filter.StartDate, EndDate = Filter.EndDate
        }, manager.Id);
        Assert.Null(error);
        var frozen = (await Snapshots.GetAsync(id!.Value, manager.Id)).Data!;
        Assert.Equal(2, Assert.Single(frozen.Projects).Report.Incidents.Count);
        Assert.Equal(publicIncident.RowVersion, Assert.Single(frozen.Projects).Report.Incidents.Single(x => x.Id == publicIncident.Id).RowVersion);
        Assert.Null((await Snapshots.GetAsync(id.Value, client.Id)).Data);
        Assert.False((await Snapshots.PublishAsync(id.Value, frozen.RowVersion, manager.Id, null)).Succeeded);
        Assert.False((await Snapshots.PublishAsync(id.Value, Guid.NewGuid(), director.Id, null)).Succeeded);
        var preview = (await Snapshots.GetClientPreviewAsync(id.Value, director.Id)).Data!;
        Assert.Equal("Public", Assert.Single(Assert.Single(preview.Projects).Report.Incidents).Title);
        Assert.Null((await Snapshots.GetClientPreviewAsync(id.Value, manager.Id)).Data);
        Assert.True((await Snapshots.PublishAsync(id.Value, frozen.RowVersion, director.Id, null)).Succeeded);
        publicIncident = await db.Incidents.SingleAsync(x => x.Id == publicIncident.Id);
        publicIncident.Title = "Changed";
        await db.SaveChangesAsync();
        var published = (await Snapshots.GetAsync(id.Value, client.Id)).Data!;
        Assert.Equal("Public", Assert.Single(Assert.Single(published.Projects).Report.Incidents).Title);
        publicIncident.IsInternal = true;
        await db.SaveChangesAsync();
        Assert.Null((await Snapshots.GetAsync(id.Value, client.Id)).Data);
    }

    [Fact]
    public async Task QualitySnapshotRejectsChangedInspectionTaskInsteadOfReturningFrozenGroup()
    {
        var manager = users[RoleNames.ProjectManager];
        var first = new TaskEntity { ProjectId = project.Id, Title = "First",
            PlannedStartDate = Filter.StartDate, PlannedEndDate = Filter.EndDate };
        var second = new TaskEntity { ProjectId = project.Id, Title = "Second",
            PlannedStartDate = Filter.StartDate, PlannedEndDate = Filter.EndDate };
        db.Tasks.AddRange(first, second);
        await db.SaveChangesAsync();
        var inspection = new InspectionRequest { ProjectId = project.Id, TaskId = first.Id,
            RequestedById = manager.Id, RequestedAt = new DateTime(2026, 3, 2), Result = InspectionResult.Passed };
        db.InspectionRequests.Add(inspection);
        await db.SaveChangesAsync();
        var (id, error) = await Snapshots.CreateAsync(new ProgressSnapshotCreate
        {
            ProjectIds = [project.Id], StartDate = Filter.StartDate, EndDate = Filter.EndDate
        }, manager.Id);
        Assert.Null(error);
        Assert.NotNull((await Snapshots.GetAsync(id!.Value, manager.Id)).Data);
        inspection.TaskId = second.Id;
        await db.SaveChangesAsync();
        Assert.Null((await Snapshots.GetAsync(id.Value, manager.Id)).Data);
    }

    [Fact]
    public async Task QualitySnapshotRechecksWorkerAssignmentAndHybridClientScope()
    {
        var manager = users[RoleNames.ProjectManager];
        var worker = users[RoleNames.Worker];
        var director = users[RoleNames.ProjectDirector];
        var clientRole = await db.Roles.SingleAsync(x => x.Name == RoleNames.ClientRepresentative);
        db.UserRoles.Add(new IdentityUserRole<string> { UserId = director.Id, RoleId = clientRole.Id });
        var task = new TaskEntity { ProjectId = project.Id, Title = "Assigned",
            PlannedStartDate = Filter.StartDate, PlannedEndDate = Filter.EndDate,
            Assignments = [new TaskAssignment { UserId = worker.Id }] };
        db.Tasks.Add(task);
        await db.SaveChangesAsync();
        db.Incidents.Add(new Incident { ProjectId = project.Id, TaskId = task.Id, Title = "Assigned incident",
            Description = "A", ReportedById = manager.Id, IsInternal = false, CreatedAt = new DateTime(2026, 3, 2) });
        await db.SaveChangesAsync();
        var (id, error) = await Snapshots.CreateAsync(new ProgressSnapshotCreate
        {
            ProjectIds = [project.Id], StartDate = Filter.StartDate, EndDate = Filter.EndDate
        }, manager.Id);
        Assert.Null(error);
        Assert.NotNull((await Snapshots.GetAsync(id!.Value, worker.Id)).Data);
        Assert.NotNull((await Snapshots.GetAsync(id.Value, director.Id)).Data);
        var preview = (await Snapshots.GetClientPreviewAsync(id.Value, director.Id)).Data!;
        Assert.True(preview.CanPublish);
        db.TaskAssignments.Remove(await db.TaskAssignments.SingleAsync(x => x.TaskId == task.Id && x.UserId == worker.Id));
        director.OrganizationName = "Other client";
        await db.SaveChangesAsync();
        Assert.Null((await Snapshots.GetAsync(id.Value, worker.Id)).Data);
        Assert.Null((await Snapshots.GetClientPreviewAsync(id.Value, director.Id)).Data);
    }
}
