using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Task = System.Threading.Tasks.Task;
using WorkTask = ConstructionProjectManagement.Models.Task;
using WorkStatus = ConstructionProjectManagement.Models.TaskStatus;

namespace ConstructionProjectManagement.Tests;

public sealed class Task09SeedTests : IAsyncLifetime
{
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private ServiceProvider provider = null!;
    private AsyncServiceScope scope;
    private ApplicationDbContext db = null!;
    private UserManager<ApplicationUser> users = null!;
    private const string Password = "Temporary-test-987";

    public async Task InitializeAsync()
    {
        await connection.OpenAsync();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(connection));
        services.AddIdentityCore<ApplicationUser>().AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<ApplicationDbContext>();
        provider = services.BuildServiceProvider();
        scope = provider.CreateAsyncScope();
        db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        await db.Database.MigrateAsync();
        db.Roles.AddRange(RoleNames.All.Select(role => new IdentityRole(role) { NormalizedName = role.ToUpperInvariant() }));
        var primary = new Project
        {
            ProjectCode = "TASK08-A", Name = "Existing", ClientName = "Existing client",
            Status = ProjectStatus.InProgress, StartDate = DateTime.Today, ExpectedEndDate = DateTime.Today.AddMonths(2)
        };
        var outside = new Project
        {
            ProjectCode = "FAKE-TASK03-P01", Name = "Outside", Status = ProjectStatus.InProgress,
            StartDate = DateTime.Today, ExpectedEndDate = DateTime.Today.AddMonths(2)
        };
        db.Projects.AddRange(primary, outside);
        await db.SaveChangesAsync();
        var phase = new ProjectPhase { ProjectId = primary.Id, Name = "Existing phase" };
        var item = new WorkItem { ProjectId = primary.Id, ProjectPhase = phase, WbsCode = "OLD", Name = "Old", Level = 1 };
        db.Tasks.AddRange(
            new WorkTask
            {
                ProjectId = primary.Id, WorkItem = item, Title = "Original task",
                PlannedStartDate = DateTime.Today, PlannedEndDate = DateTime.Today.AddDays(10),
                Status = WorkStatus.InProgress, PercentComplete = 37
            },
            new WorkTask
            {
                ProjectId = outside.Id, Title = "Outside task", PlannedStartDate = DateTime.Today,
                PlannedEndDate = DateTime.Today.AddDays(10), Status = WorkStatus.InProgress
            });
        db.ConstructionTeams.Add(new ConstructionTeam
            { ProjectId = primary.Id, Name = "Existing team", NormalizedName = "EXISTING TEAM" });
        db.Materials.Add(new Material
            { MaterialCode = "TASK08-CEMENT", Name = "Existing material", NormalizedName = "EXISTING MATERIAL", Unit = "kg" });
        await db.SaveChangesAsync();
    }

    public async Task DisposeAsync()
    {
        await scope.DisposeAsync();
        await provider.DisposeAsync();
        await connection.DisposeAsync();
    }

    [Fact]
    public async Task Seed_ProducesLinkedLifecycleScenariosAndIsIdempotent()
    {
        var seeder = new Task09TestDataSeeder(db, users, new TestEnvironment());
        Assert.False(await seeder.SeedAsync(Password));
        var counts = await CountsAsync();
        Assert.True(await seeder.SeedAsync(Password));
        Assert.Equal(counts, await CountsAsync());
        Assert.Equal(37, (await db.Tasks.SingleAsync(t => t.Title == "Original task")).PercentComplete);
        Assert.Equal(13, await db.Users.CountAsync(u => u.Id.StartsWith("task09-")));
        var statuses = await db.Equipment.Where(e => e.EquipmentCode.StartsWith("TASK09-"))
            .Select(e => e.Status).Distinct().ToListAsync();
        Assert.Equal(Enum.GetValues<EquipmentStatus>().Order(), statuses.Order());
        var conditions = await db.EquipmentAssignments.Where(a => a.Equipment.EquipmentCode.StartsWith("TASK09-") &&
            a.ReturnedAt != null).Select(a => a.ReturnCondition).Distinct().ToListAsync();
        Assert.Equal(Enum.GetValues<EquipmentCondition>().Select(c => (EquipmentCondition?)c).Order(), conditions.Order());
        Assert.Equal(2, await db.EquipmentAssignments.CountAsync(a => a.Equipment.EquipmentCode == "TASK09-SHARED"));
        Assert.Equal(2, await db.ConstructionLogs.CountAsync(l => l.Equipment!.EquipmentCode == "TASK09-SHARED"));
        Assert.False((await db.Employees.SingleAsync(e => e.UserId == "task09-retired")).IsActive);
        Assert.False((await db.ProjectMembers.SingleAsync(m => m.UserId == "task09-left")).IsActive);
        Assert.Equal(2, await db.EquipmentAssignments.CountAsync(a => a.ReturnedAt == null &&
            (a.Project.Status == ProjectStatus.Completed || a.Project.Status == ProjectStatus.Cancelled) &&
            a.Equipment.EquipmentCode.StartsWith("TASK09-")));

        var client = await EquipmentActorContext.LoadAsync(db, "task09-client");
        var mismatch = await EquipmentActorContext.LoadAsync(db, "task09-mismatch");
        var multi = await EquipmentActorContext.LoadAsync(db, "task09-multi");
        Assert.Single(client!.AccessibleProjectIds);
        Assert.Empty(mismatch!.AccessibleProjectIds);
        Assert.False((await new EquipmentService(db).GetIndexAsync(multi!)).CanCreate);
        Assert.Single(multi!.AccessibleProjectIds);
    }

    [Fact]
    public async Task Seed_RejectsCollisionBeforeCreatingAccounts()
    {
        db.Equipment.Add(new Equipment { EquipmentCode = "TASK09-CONFLICT", Name = "Existing" });
        await db.SaveChangesAsync();
        var seeder = new Task09TestDataSeeder(db, users, new TestEnvironment());
        await Assert.ThrowsAsync<InvalidOperationException>(() => seeder.SeedAsync(Password));
        Assert.Empty(await db.Users.Where(u => u.Id.StartsWith("task09-")).ToListAsync());
    }

    private async Task<(int Users, int Equipment, int Assignments, int Audit, int Logs)> CountsAsync() =>
        (await db.Users.CountAsync(), await db.Equipment.CountAsync(), await db.EquipmentAssignments.CountAsync(),
            await db.EquipmentAuditLogs.CountAsync(), await db.ConstructionLogs.CountAsync());

    private sealed class TestEnvironment : IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = "Tests";
        public string EnvironmentName { get; set; } = "Development";
        public string ContentRootPath { get; set; } = Path.GetTempPath();
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public string WebRootPath { get; set; } = Path.GetTempPath();
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
    }
}
