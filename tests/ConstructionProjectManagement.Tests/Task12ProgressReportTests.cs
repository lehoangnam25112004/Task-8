using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Helpers;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.Services;
using ConstructionProjectManagement.ViewModels;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TaskEntity = ConstructionProjectManagement.Models.Task;
using TaskStatus = ConstructionProjectManagement.Models.TaskStatus;
using Task = System.Threading.Tasks.Task;

namespace ConstructionProjectManagement.Tests;

public sealed class Task12ProgressReportTests : IAsyncLifetime
{
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private ApplicationDbContext db = null!;
    private Project project = null!;
    private readonly Dictionary<string, ApplicationUser> users = [];
    private ProgressReportService Service => new(db, TimeProvider.System);
    private ProgressReportFilter Filter => new()
    {
        ProjectId = project.Id, StartDate = new DateTime(2026, 3, 1), EndDate = new DateTime(2026, 3, 3)
    };

    public async Task InitializeAsync()
    {
        await connection.OpenAsync();
        db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options);
        await db.Database.MigrateAsync();
        project = new Project { ProjectCode = "PROGRESS", Name = "Progress", ClientName = "Client A", Status = ProjectStatus.InProgress };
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
    public async Task LiveReportListFiltersBeforePagingAndOnlyLoadsVisibleProjects()
    {
        var projects = Enumerable.Range(1, 25)
            .Select(id => new SelectListItem($"MATCH-{id:D2}", id.ToString())).ToList();
        projects.Add(new SelectListItem("OTHER", "26"));
        var loaded = new List<int>();
        Task<(ProgressReportViewModel? Data, string? Error)> Load(int id)
        {
            loaded.Add(id);
            return Task.FromResult<(ProgressReportViewModel?, string?)>((new ProgressReportViewModel(), null));
        }

        var list = await LiveReportListBuilder.BuildAsync(projects, null, Filter.StartDate, Filter.EndDate,
            "match", 2, Load, report => (report.Tasks.Count, 0));
        Assert.Equal(25, list.Page.Pagination.TotalCount);
        Assert.Equal(new[] { 21, 22, 23, 24, 25 }, loaded);
        Assert.Equal(5, list.Page.Items.Count);

        loaded.Clear();
        list = await LiveReportListBuilder.BuildAsync(projects, 25, Filter.StartDate, Filter.EndDate,
            "match", 1, Load, report => (report.Tasks.Count, 0));
        Assert.Equal(25, Assert.Single(list.Page.Items).ProjectId);
        Assert.Equal(new[] { 25 }, loaded);

        list = await LiveReportListBuilder.BuildAsync(projects, 25, Filter.StartDate, Filter.EndDate,
            null, 1, _ => Task.FromResult<(ProgressReportViewModel?, string?)>((null, "Không có quyền xem.")),
            report => (report.Tasks.Count, 0));
        Assert.Equal("Không có quyền xem.", Assert.Single(list.Page.Items).Error);
        Assert.Null(list.Page.Items[0].FirstCount);
    }

    [Fact]
    public async Task PlanOverlapUsesInclusiveLocalDatesAndLeafTasksWithRawActualDate()
    {
        var parent = NewTask("Parent", new DateTime(2026, 2, 1), new DateTime(2026, 3, 3));
        db.Tasks.Add(parent);
        await db.SaveChangesAsync();
        var child = NewTask("Child", new DateTime(2026, 3, 3), new DateTime(2026, 3, 4));
        child.ParentTaskId = parent.Id;
        child.Status = TaskStatus.Cancelled;
        child.ActualStartDate = new DateTime(2026, 3, 2, 19, 30, 0);
        db.Tasks.AddRange(child,
            NewTask("Boundary", new DateTime(2026, 2, 28), new DateTime(2026, 3, 1)),
            NewTask("Before", new DateTime(2026, 2, 1), new DateTime(2026, 2, 28)),
            NewTask("After", new DateTime(2026, 3, 4), new DateTime(2026, 3, 5)));
        await db.SaveChangesAsync();

        var (report, error) = await Service.GetAsync(Filter, users[RoleNames.ProjectManager].Id);
        Assert.Null(error);
        Assert.NotNull(report);
        Assert.Equal(2, report.Tasks.Count);
        Assert.Contains(report.Tasks, x => x.Title == "Boundary");
        var row = Assert.Single(report.Tasks, x => x.Title == "Child");
        Assert.Equal(TaskStatus.Cancelled, row.Status);
        Assert.Equal(new DateTime(2026, 3, 2, 19, 30, 0), row.ActualStart);
    }

    [Fact]
    public async Task EightRolesAndClientHybridsRespectProjectAssignmentAndMaterialLinks()
    {
        var assigned = NewTask("Assigned", new DateTime(2026, 3, 1), new DateTime(2026, 3, 2));
        assigned.Assignments.Add(new TaskAssignment { UserId = users[RoleNames.Worker].Id });
        var material = NewTask("Material", new DateTime(2026, 3, 1), new DateTime(2026, 3, 2));
        var general = NewTask("General", new DateTime(2026, 3, 1), new DateTime(2026, 3, 2));
        db.Tasks.AddRange(assigned, material, general);
        await db.SaveChangesAsync();
        db.MaterialRequests.Add(new MaterialRequest
        {
            ProjectId = project.Id, TaskId = material.Id, RequestedById = users[RoleNames.MaterialsStaff].Id
        });
        await db.SaveChangesAsync();
        foreach (var (role, user) in users)
        {
            var (report, _) = await Service.GetAsync(Filter, user.Id);
            if (role == RoleNames.ClientRepresentative) Assert.Null(report);
            else if (role == RoleNames.Worker) Assert.Equal("Assigned", Assert.Single(report!.Tasks).Title);
            else if (role == RoleNames.MaterialsStaff) Assert.Equal("Material", Assert.Single(report!.Tasks).Title);
            else Assert.Equal(3, report!.Tasks.Count);
        }
        var clientRole = await db.Roles.SingleAsync(x => x.Name == RoleNames.ClientRepresentative);
        var worker = users[RoleNames.Worker];
        db.UserRoles.Add(new IdentityUserRole<string> { UserId = worker.Id, RoleId = clientRole.Id });
        await db.SaveChangesAsync();
        var hybrid = await Service.GetAsync(Filter, worker.Id);
        Assert.Equal("Assigned", Assert.Single(hybrid.Data!.Tasks).Title);
        worker.OrganizationName = "Other";
        await db.SaveChangesAsync();
        Assert.Null((await Service.GetAsync(Filter, worker.Id)).Data);
    }

    private TaskEntity NewTask(string title, DateTime start, DateTime end) => new()
    {
        ProjectId = project.Id, Title = title, PlannedStartDate = start, PlannedEndDate = end
    };
}
