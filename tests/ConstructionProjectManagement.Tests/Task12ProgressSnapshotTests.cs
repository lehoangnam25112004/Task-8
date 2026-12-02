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

public sealed class Task12ProgressSnapshotTests : IAsyncLifetime
{
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private ApplicationDbContext db = null!;
    private Project first = null!;
    private Project second = null!;
    private readonly Dictionary<string, ApplicationUser> users = [];
    private ProgressSnapshotService Service => new(db, new ProgressReportService(db, TimeProvider.System),
        TimeProvider.System, NullLogger<ProgressSnapshotService>.Instance);

    public async Task InitializeAsync()
    {
        await connection.OpenAsync();
        db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options);
        await db.Database.MigrateAsync();
        first = new Project { ProjectCode = "SNAP-A", Name = "A", ClientName = "Client A", Status = ProjectStatus.InProgress };
        second = new Project { ProjectCode = "SNAP-B", Name = "B", ClientName = "Client A", Status = ProjectStatus.InProgress };
        db.Projects.AddRange(first, second);
        foreach (var roleName in RoleNames.All)
        {
            var role = new IdentityRole(roleName) { NormalizedName = roleName.ToUpperInvariant() };
            var user = new ApplicationUser { UserName = roleName, IsActive = true, OrganizationName = "Client A" };
            users.Add(roleName, user);
            db.AddRange(role, user);
            db.UserRoles.Add(new IdentityUserRole<string> { UserId = user.Id, RoleId = role.Id });
            first.Members.Add(new ProjectMember { UserId = user.Id, IsActive = true });
            second.Members.Add(new ProjectMember { UserId = user.Id, IsActive = true });
        }
        await db.SaveChangesAsync();
    }

    public async Task DisposeAsync()
    {
        await db.DisposeAsync();
        await connection.DisposeAsync();
    }

    [Fact]
    public async Task SnapshotIsFrozenAndClientPublicationRequiresIndependentDirectorAndCurrentScope()
    {
        var task = NewTask(first.Id, "Original");
        db.Tasks.Add(task);
        await db.SaveChangesAsync();
        var manager = users[RoleNames.ProjectManager];
        var director = users[RoleNames.ProjectDirector];
        var client = users[RoleNames.ClientRepresentative];
        var (id, error) = await Service.CreateAsync(Input(first.Id), manager.Id);
        Assert.Null(error);
        Assert.NotNull(id);
        task.Title = "Changed";
        await db.SaveChangesAsync();
        Assert.Null((await Service.GetAsync(id.Value, client.Id)).Data);
        Assert.Null((await Service.GetForExportAsync(id.Value, client.Id)).Data);
        var saved = (await Service.GetAsync(id.Value, manager.Id)).Data!;
        Assert.Equal("Original", Assert.Single(Assert.Single(saved.Payload.Projects).Report.Tasks).Title);
        var directorRole = await db.Roles.SingleAsync(x => x.Name == RoleNames.ProjectDirector);
        db.UserRoles.Add(new IdentityUserRole<string> { UserId = manager.Id, RoleId = directorRole.Id });
        await db.SaveChangesAsync();
        Assert.False((await Service.PublishAsync(id.Value, saved.RowVersion, manager.Id, null)).Succeeded);
        Assert.False((await Service.PublishAsync(id.Value, Guid.NewGuid(), director.Id, null)).Succeeded);
        Assert.True((await Service.PublishAsync(id.Value, saved.RowVersion, director.Id, null)).Succeeded);
        var published = (await Service.GetAsync(id.Value, client.Id)).Data!;
        Assert.NotNull((await Service.GetForExportAsync(id.Value, client.Id)).Data);
        Assert.Equal("Original", Assert.Single(Assert.Single(published.Payload.Projects).Report.Tasks).Title);
        Assert.False((await Service.PublishAsync(id.Value, published.RowVersion, director.Id, null)).Succeeded);
        var currentClient = await db.Users.SingleAsync(x => x.Id == client.Id);
        currentClient.OrganizationName = "Other";
        await db.SaveChangesAsync();
        Assert.Null((await Service.GetAsync(id.Value, client.Id)).Data);
    }

    [Fact]
    public async Task SnapshotDeniesWholePayloadAfterProjectOrTaskScopeIsLost()
    {
        var worker = users[RoleNames.Worker];
        var one = NewTask(first.Id, "One");
        var two = NewTask(second.Id, "Two");
        one.Assignments.Add(new TaskAssignment { UserId = worker.Id });
        two.Assignments.Add(new TaskAssignment { UserId = worker.Id });
        db.Tasks.AddRange(one, two);
        await db.SaveChangesAsync();
        var manager = users[RoleNames.ProjectManager];
        var (id, error) = await Service.CreateAsync(Input(first.Id, second.Id), manager.Id);
        Assert.Null(error);
        Assert.NotNull(id);
        Assert.NotNull((await Service.GetAsync(id.Value, worker.Id)).Data);
        Assert.Null((await Service.GetForExportAsync(id.Value, worker.Id)).Data);
        var assignment = await db.TaskAssignments.SingleAsync(x => x.TaskId == two.Id && x.UserId == worker.Id);
        db.TaskAssignments.Remove(assignment);
        await db.SaveChangesAsync();
        Assert.Null((await Service.GetAsync(id.Value, worker.Id)).Data);
        var director = users[RoleNames.ProjectDirector];
        var snapshot = (await Service.GetAsync(id.Value, manager.Id)).Data!;
        Assert.True((await Service.PublishAsync(id.Value, snapshot.RowVersion, director.Id, null)).Succeeded);
        var client = users[RoleNames.ClientRepresentative];
        Assert.NotNull((await Service.GetAsync(id.Value, client.Id)).Data);
        var membership = await db.ProjectMembers.SingleAsync(x => x.ProjectId == second.Id && x.UserId == client.Id);
        membership.IsActive = false;
        await db.SaveChangesAsync();
        Assert.Null((await Service.GetAsync(id.Value, client.Id)).Data);
        Assert.Null((await Service.GetForExportAsync(id.Value, client.Id)).Data);
    }

    [Fact]
    public async Task PublishedClientSnapshotIsDeniedIfSourceTaskLeavesItsRecordedProject()
    {
        var task = NewTask(first.Id, "Original scope");
        db.Tasks.Add(task);
        await db.SaveChangesAsync();
        var manager = users[RoleNames.ProjectManager];
        var director = users[RoleNames.ProjectDirector];
        var client = users[RoleNames.ClientRepresentative];
        var (id, error) = await Service.CreateAsync(Input(first.Id), manager.Id);
        Assert.Null(error);
        var snapshot = (await Service.GetAsync(id!.Value, manager.Id)).Data!;
        Assert.True((await Service.PublishAsync(id.Value, snapshot.RowVersion, director.Id, null)).Succeeded);
        Assert.NotNull((await Service.GetAsync(id.Value, client.Id)).Data);
        task.ProjectId = second.Id;
        await db.SaveChangesAsync();
        Assert.Null((await Service.GetAsync(id.Value, client.Id)).Data);
        Assert.Null((await Service.GetForExportAsync(id.Value, client.Id)).Data);
    }

    [Fact]
    public async Task InvalidSnapshotPayloadReturnsErrorInsteadOfServingPartialData()
    {
        var manager = users[RoleNames.ProjectManager];
        var (id, error) = await Service.CreateAsync(Input(first.Id), manager.Id);
        Assert.Null(error);
        var invalid = """{"Projects":[null]}""";
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE ReportSnapshots SET PayloadJson = {invalid} WHERE Id = {id!.Value}");
        var (data, readError) = await Service.GetAsync(id.Value, manager.Id);
        Assert.Null(data);
        Assert.Contains("không hợp lệ", readError);
    }

    [Fact]
    public async Task SnapshotRejectsFilterMetadataThatDoesNotMatchItsProjects()
    {
        var manager = users[RoleNames.ProjectManager];
        var (id, error) = await Service.CreateAsync(Input(first.Id), manager.Id);
        Assert.Null(error);
        var otherFilter = $$"""{"ProjectIds":[{{second.Id}}]}""";
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE ReportSnapshots SET FilterCriteriaJson = {otherFilter} WHERE Id = {id!.Value}");
        var (data, readError) = await Service.GetAsync(id.Value, manager.Id);
        Assert.Null(data);
        Assert.Contains("không hợp lệ", readError);
    }

    private static ProgressSnapshotCreate Input(params int[] ids) => new()
    {
        ProjectIds = ids.ToList(), StartDate = new DateTime(2026, 3, 1), EndDate = new DateTime(2026, 3, 3)
    };

    private static TaskEntity NewTask(int projectId, string title) => new()
    {
        ProjectId = projectId, Title = title, PlannedStartDate = new DateTime(2026, 3, 1),
        PlannedEndDate = new DateTime(2026, 3, 3)
    };
}
