using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Controllers;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using System.Security.Claims;
using TaskEntity = ConstructionProjectManagement.Models.Task;
using TaskStatus = ConstructionProjectManagement.Models.TaskStatus;
using Task = System.Threading.Tasks.Task;

namespace ConstructionProjectManagement.Tests;

public sealed class Task12ArchiveTests : IAsyncLifetime
{
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private ApplicationDbContext db = null!;
    private readonly Dictionary<string, ApplicationUser> users = [];
    private CompletionService Service => new(db);

    public async Task InitializeAsync()
    {
        await connection.OpenAsync();
        db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options);
        await db.Database.MigrateAsync();
        foreach (var roleName in RoleNames.All)
        {
            var role = new IdentityRole(roleName) { NormalizedName = roleName.ToUpperInvariant() };
            var user = new ApplicationUser { UserName = roleName, FullName = roleName, OrganizationName = "Client A", IsActive = true };
            users.Add(roleName, user);
            db.AddRange(role, user);
            db.UserRoles.Add(new IdentityUserRole<string> { UserId = user.Id, RoleId = role.Id });
        }
        await db.SaveChangesAsync();
    }

    public async Task DisposeAsync()
    {
        await db.DisposeAsync();
        await connection.DisposeAsync();
    }

    [Fact]
    public async Task ArchiveRequiresCurrentRoleMembershipClientScopeAndAdminReason()
    {
        foreach (var roleName in RoleNames.All)
        {
            var project = await ProjectAsync(ProjectStatus.InProgress);
            var user = users[roleName];
            await AddMemberAsync(project.Id, user.Id);
            await LegacyHandoverAsync(project.Id);
            var result = await Service.ArchiveProjectAsync(project.Id, user.Id, "Lý do ngoại lệ");
            var permitted = roleName is RoleNames.Admin or RoleNames.ProjectDirector or RoleNames.ProjectManager;
            Assert.Equal(permitted, result.Succeeded);
            var saved = await db.Projects.AsNoTracking().SingleAsync(x => x.Id == project.Id);
            Assert.Equal(permitted, saved.IsArchived);
            Assert.Equal(permitted ? 1 : 0, await db.Set<Task12AuditLog>().CountAsync(x => x.ProjectId == project.Id));
        }
        var noReason = await ProjectAsync(ProjectStatus.InProgress);
        await LegacyHandoverAsync(noReason.Id);
        Assert.False((await Service.ArchiveProjectAsync(noReason.Id, users[RoleNames.Admin].Id, null)).Succeeded);

        var outside = await ProjectAsync(ProjectStatus.InProgress);
        await LegacyHandoverAsync(outside.Id);
        Assert.False((await Service.ArchiveProjectAsync(outside.Id, users[RoleNames.ProjectManager].Id, null)).Succeeded);
        await AddMemberAsync(outside.Id, users[RoleNames.ProjectManager].Id);
        var crRole = await db.Roles.SingleAsync(x => x.Name == RoleNames.ClientRepresentative);
        db.UserRoles.Add(new IdentityUserRole<string> { UserId = users[RoleNames.ProjectManager].Id, RoleId = crRole.Id });
        var current = await db.Users.SingleAsync(x => x.Id == users[RoleNames.ProjectManager].Id);
        current.OrganizationName = "Other client";
        await db.SaveChangesAsync();
        Assert.False((await Service.ArchiveProjectAsync(outside.Id, current.Id, null)).Succeeded);
    }

    [Fact]
    public async Task ArchiveHonorsStatusAndRequiresWholeProjectClientOrConfirmedLegacyHandover()
    {
        foreach (var status in Enum.GetValues<ProjectStatus>())
        {
            var project = await ProjectAsync(status);
            await AddMemberAsync(project.Id, users[RoleNames.ProjectManager].Id);
            await LegacyHandoverAsync(project.Id);
            var result = await Service.ArchiveProjectAsync(project.Id, users[RoleNames.ProjectManager].Id, null);
            Assert.Equal(status is not (ProjectStatus.Completed or ProjectStatus.Cancelled), result.Succeeded);
        }
        var internalOnly = await ProjectAsync(ProjectStatus.InProgress);
        await AddMemberAsync(internalOnly.Id, users[RoleNames.ProjectManager].Id);
        db.ProjectHandovers.Add(new ProjectHandover
        {
            ProjectId = internalOnly.Id, Title = "Internal", HandedOverById = users[RoleNames.ProjectManager].Id,
            ReceivedByName = "Receiver", HandoverType = HandoverType.InternalHandover,
            Status = HandoverStatus.Accepted, IsConfirmed = true
        });
        await db.SaveChangesAsync();
        Assert.False((await Service.ArchiveProjectAsync(internalOnly.Id, users[RoleNames.ProjectManager].Id, null)).Succeeded);
        db.ProjectHandovers.Add(new ProjectHandover
        {
            ProjectId = internalOnly.Id, Title = "Client", HandedOverById = users[RoleNames.ProjectManager].Id,
            ReceivedByName = "Receiver", HandoverType = HandoverType.ClientHandover,
            Status = HandoverStatus.Accepted, IsConfirmed = true
        });
        await db.SaveChangesAsync();
        Assert.True((await Service.ArchiveProjectAsync(internalOnly.Id, users[RoleNames.ProjectManager].Id, null)).Succeeded);
    }

    [Fact]
    public async Task ArchiveRechecksEveryGlobalTaskAndQualityGate()
    {
        var project = await ProjectAsync(ProjectStatus.InProgress);
        var actorId = users[RoleNames.ProjectManager].Id;
        await AddMemberAsync(project.Id, actorId);
        await LegacyHandoverAsync(project.Id);
        var task = new TaskEntity { ProjectId = project.Id, Title = "Task", Status = TaskStatus.Pending };
        var incident = new Incident { ProjectId = project.Id, Title = "Incident", Description = "Details", ReportedById = actorId };
        var rfi = new RfiRequest { ProjectId = project.Id, Subject = "RFI", Question = "Question", CreatedById = actorId };
        db.AddRange(task, incident, rfi);
        await db.SaveChangesAsync();
        var inspection = new InspectionRequest { ProjectId = project.Id, TaskId = task.Id, RequestedById = actorId };
        var punch = new PunchListItem { IncidentId = incident.Id, Description = "Punch", Status = PunchListStatus.Open };
        db.AddRange(inspection, punch);
        await db.SaveChangesAsync();
        foreach (var (table, sql) in new[]
        {
            ("Task", "UPDATE Tasks SET Status = 4 WHERE Id = {0}"),
            ("Incident", "UPDATE Incidents SET Status = 2 WHERE Id = {0}"),
            ("RFI", "UPDATE RfiRequests SET Status = 2 WHERE Id = {0}"),
            ("Inspection", "UPDATE InspectionRequests SET Result = 1 WHERE Id = {0}"),
            ("Punch", "UPDATE PunchListItems SET Status = 3 WHERE Id = {0}")
        })
        {
            var denied = await Service.ArchiveProjectAsync(project.Id, actorId, null);
            Assert.False(denied.Succeeded);
            var id = table switch { "Task" => task.Id, "Incident" => incident.Id, "RFI" => rfi.Id,
                "Inspection" => inspection.Id, _ => punch.Id };
            await db.Database.ExecuteSqlRawAsync(sql, id);
        }
        Assert.True((await Service.ArchiveProjectAsync(project.Id, actorId, null)).Succeeded);
        Assert.Equal(1, await db.Set<Task12AuditLog>().CountAsync(x => x.ProjectId == project.Id));
    }

    [Fact]
    public async Task ArchiveControllerReportsOnlySuccessfulProjectAndPreservesFailure()
    {
        var project = await ProjectAsync(ProjectStatus.InProgress);
        var manager = users[RoleNames.ProjectManager];
        await AddMemberAsync(project.Id, manager.Id);
        using var usersManager = new UserManager<ApplicationUser>(
            new UserStore<ApplicationUser, IdentityRole, ApplicationDbContext>(db),
            Options.Create(new IdentityOptions()), new PasswordHasher<ApplicationUser>(), [], [],
            new UpperInvariantLookupNormalizer(), new IdentityErrorDescriber(),
            new ServiceCollection().BuildServiceProvider(), NullLogger<UserManager<ApplicationUser>>.Instance);
        var context = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, manager.Id)], "test"))
        };
        var controller = new CompletionController(db, Service, usersManager)
        {
            ControllerContext = new ControllerContext { HttpContext = context },
            TempData = new TempDataDictionary(context, new TestTempDataProvider())
        };
        var rejected = Assert.IsType<RedirectToActionResult>(await controller.Archive(project.Id, null, default));
        Assert.Equal("completion-handovers", rejected.Fragment);
        Assert.NotNull(controller.TempData["ErrorMessage"]);
        Assert.Null(controller.TempData["SuccessMessage"]);

        await LegacyHandoverAsync(project.Id);
        var accepted = Assert.IsType<RedirectToActionResult>(await controller.Archive(project.Id, null, default));
        Assert.Equal("completion-handovers", accepted.Fragment);
        var message = Assert.IsType<string>(controller.TempData["SuccessMessage"]);
        Assert.Contains(project.ProjectCode, message);
        Assert.Contains(project.Name, message);
        Assert.Contains("Chỉ đọc", message);
        Assert.Contains("nhật ký kiểm toán", message);
        Assert.Equal(1, await db.Set<Task12AuditLog>().CountAsync(x => x.ProjectId == project.Id));
    }

    private sealed class TestTempDataProvider : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();
        public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
    }

    private async Task<Project> ProjectAsync(ProjectStatus status)
    {
        var project = new Project { ProjectCode = Guid.NewGuid().ToString("N")[..20], Name = "Project",
            ClientName = "Client A", Status = status };
        db.Projects.Add(project);
        await db.SaveChangesAsync();
        return project;
    }

    private async Task AddMemberAsync(int projectId, string userId)
    {
        db.ProjectMembers.Add(new ProjectMember { ProjectId = projectId, UserId = userId, IsActive = true });
        await db.SaveChangesAsync();
    }

    private async Task LegacyHandoverAsync(int projectId)
    {
        db.ProjectHandovers.Add(new ProjectHandover
        {
            ProjectId = projectId, Title = "Legacy", HandedOverById = users[RoleNames.ProjectManager].Id,
            ReceivedByName = "Receiver", IsConfirmed = true
        });
        await db.SaveChangesAsync();
    }
}
