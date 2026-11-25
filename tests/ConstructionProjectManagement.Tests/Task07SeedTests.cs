using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Task = System.Threading.Tasks.Task;
using WorkTask = ConstructionProjectManagement.Models.Task;
using WorkStatus = ConstructionProjectManagement.Models.TaskStatus;

namespace ConstructionProjectManagement.Tests;

public sealed class Task07SeedTests : IAsyncLifetime
{
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private ApplicationDbContext db = null!;
    private string actor = "";

    public async Task InitializeAsync()
    {
        await connection.OpenAsync();
        db = new(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options);
        await db.Database.MigrateAsync();
        foreach (var role in RoleNames.All)
        {
            var identityRole = new IdentityRole(role) { NormalizedName = role.ToUpperInvariant() };
            db.Roles.Add(identityRole);
            var stem = role switch
            {
                "Project Director" => "director", "Project Manager" => "manager",
                "Site Manager" => "site", "Supervising Engineer" => "engineer",
                "Materials Staff" => "materials", "Client Representative" => "client",
                _ => role.ToLowerInvariant()
            };
            AddUser(stem + "@task05-fixture.invalid", identityRole.Id);
            if (role is "Project Director" or "Project Manager" or "Worker")
                AddUser("fake.task03." + stem + "@example.local", identityRole.Id);
        }
        await db.SaveChangesAsync();
        actor = (await db.Users.SingleAsync(u => u.Email == Task07TestDataSeeder.ActorEmail)).Id;
        var manager = await db.Users.SingleAsync(u => u.Email == "manager@task05-fixture.invalid");
        var primary = new Project
        {
            ProjectCode = "T05F26-A", Name = "Existing project", ProjectManagerId = manager.Id,
            StartDate = DateTime.Today, ExpectedEndDate = DateTime.Today.AddMonths(3),
            Status = ProjectStatus.InProgress
        };
        var documents = new Project
        {
            ProjectCode = "FAKE-TASK03-P01", Name = "Existing document project",
            StartDate = DateTime.Today, ExpectedEndDate = DateTime.Today.AddMonths(3),
            Status = ProjectStatus.InProgress
        };
        db.Projects.AddRange(primary, documents);
        await db.SaveChangesAsync();
        foreach (var user in await db.Users.ToListAsync())
            foreach (var project in new[] { primary, documents })
                db.ProjectMembers.Add(new() { ProjectId = project.Id, UserId = user.Id, IsActive = true });
        var phase = new ProjectPhase { ProjectId = primary.Id, Name = "Existing phase" };
        var item = new WorkItem { ProjectId = primary.Id, ProjectPhase = phase,
            WbsCode = "EXISTING", Name = "Existing WBS", Level = 1 };
        db.WorkItems.Add(item);
        var worker = await db.Users.SingleAsync(u => u.Email == "worker@task05-fixture.invalid");
        var task = new WorkTask
        {
            ProjectId = primary.Id, WorkItem = item, Title = "Original task: do not modify",
            PlannedStartDate = DateTime.Today, PlannedEndDate = DateTime.Today.AddDays(30),
            Status = WorkStatus.InProgress, PercentComplete = 37
        };
        task.Assignments.Add(new() { UserId = worker.Id });
        db.Tasks.Add(task);
        db.ProjectDocuments.Add(new()
        {
            ProjectId = documents.Id, DocumentCode = "ORIGINAL-DOC", Title = "Original document",
            FileName = "original.pdf", StoredFileName = "original.pdf", ContentType = "application/pdf",
            Category = "Design", CategoryId = 6, CreatedByUserId = actor, UploadedById = actor
        });
        await db.SaveChangesAsync();
    }

    private void AddUser(string email, string roleId)
    {
        var user = new ApplicationUser
        {
            UserName = email, NormalizedUserName = email.ToUpperInvariant(), Email = email,
            NormalizedEmail = email.ToUpperInvariant(), FullName = email, PasswordHash = "original-hash",
            SecurityStamp = "original-stamp"
        };
        db.Users.Add(user);
        db.UserRoles.Add(new() { UserId = user.Id, RoleId = roleId });
    }

    public async Task DisposeAsync()
    {
        await db.DisposeAsync();
        await connection.DisposeAsync();
    }

    [Fact]
    public async Task Seed_IsIdempotent_ClosesNewProjectsAndPreservesLegacyTaskAndCredentials()
    {
        var original = await db.Tasks.AsNoTracking().SingleAsync();
        var first = await new Task07TestDataSeeder(db).SeedAsync(actor);
        Assert.False(first.AlreadySeeded);
        Assert.Equal(13, first.Employees);
        Assert.Equal(6, first.Teams.Count);
        Assert.Equal(1, first.HandoverWarning.OpenTasks);
        Assert.Equal(1, first.HandoverWarning.Equipment);
        Assert.Equal(1, first.HandoverWarning.VacantTeams);
        Assert.Equal(2, await db.Projects.CountAsync(p => p.ProjectCode.StartsWith("TASK07-") &&
            (p.Status == ProjectStatus.Completed || p.Status == ProjectStatus.Cancelled)));
        var auditCount = await db.HrAuditLogs.CountAsync();
        var stages = await db.TeamMembers.CountAsync();
        var second = await new Task07TestDataSeeder(db).SeedAsync(actor);
        Assert.True(second.AlreadySeeded);
        Assert.Equal(auditCount, await db.HrAuditLogs.CountAsync());
        Assert.Equal(stages, await db.TeamMembers.CountAsync());
        Assert.Equal(13, await db.Employees.CountAsync());
        Assert.Equal(2, await db.Tasks.CountAsync());
        var saved = await db.Tasks.AsNoTracking().SingleAsync(t => t.Id == original.Id);
        Assert.Equal(original.PercentComplete, saved.PercentComplete);
        Assert.Equal(original.ConcurrencyStamp, saved.ConcurrencyStamp);
        Assert.Equal("original-hash", (await db.Users.AsNoTracking().SingleAsync(u => u.Id == actor)).PasswordHash);
        Assert.Equal("original-stamp", (await db.Users.AsNoTracking().SingleAsync(u => u.Id == actor)).SecurityStamp);
        Assert.True(await db.TeamMembers.AnyAsync(m => !m.IsActive && m.LeftAt != null && m.Employee.IsActive));
        Assert.False((await db.Employees.SingleAsync(e => e.Id == first.RetiredEmployeeId)).IsActive);
        Assert.True((await db.Users.SingleAsync(u => u.Id ==
            db.Employees.Where(e => e.Id == first.RetiredEmployeeId).Select(e => e.UserId).Single())).IsActive);
    }

    [Fact]
    public async Task Seed_MissingSourceAccountStopsBeforeCreatingAnyFixture()
    {
        var user = await db.Users.SingleAsync(u => u.Email == "fake.task03.worker@example.local");
        user.IsActive = false;
        await db.SaveChangesAsync();
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new Task07TestDataSeeder(db).SeedAsync(actor));
        Assert.Contains("thiếu tài khoản/role", error.Message);
        Assert.Empty(await db.Employees.ToListAsync());
        Assert.Empty(await db.ConstructionTeams.ToListAsync());
        Assert.Empty(await db.HrAuditLogs.ToListAsync());
        Assert.Equal(6, await db.Departments.CountAsync());
    }

    [Fact]
    public async Task Seed_UnauthorizedActorCannotCreateFixtures()
    {
        var worker = await db.Users.SingleAsync(u => u.Email == "worker@task05-fixture.invalid");
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new Task07TestDataSeeder(db).SeedAsync(worker.Id));
        Assert.Empty(await db.Employees.ToListAsync());
    }

    [Fact]
    public async Task Seed_RerunDoesNotUndoSubsequentUiChanges()
    {
        await new Task07TestDataSeeder(db).SeedAsync(actor);
        var department = await db.Departments.SingleAsync(d => d.Name.StartsWith("[TASK07]"));
        Assert.True((await new DepartmentService(db).ToggleStatusAsync(department.Id, actor)).Succeeded);
        var worker = await db.TeamMembers.SingleAsync(m => m.Team.Name == "[TASK07] Đội thi công A" &&
            m.Employee.EmployeeCode == "T07-WORKER" && m.IsActive);
        Assert.True((await new TeamService(db).RemoveMemberAsync(worker.Id, actor)).Succeeded);
        var stages = await db.TeamMembers.CountAsync();
        var auditCount = await db.HrAuditLogs.CountAsync();
        Assert.True((await new Task07TestDataSeeder(db).SeedAsync(actor)).AlreadySeeded);
        Assert.True((await db.Departments.SingleAsync(d => d.Id == department.Id)).IsActive);
        Assert.False((await db.TeamMembers.SingleAsync(m => m.Id == worker.Id)).IsActive);
        Assert.Equal(stages, await db.TeamMembers.CountAsync());
        Assert.Equal(auditCount, await db.HrAuditLogs.CountAsync());
    }
}
