using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Controllers;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.Services;
using ConstructionProjectManagement.Services.Interfaces;
using ConstructionProjectManagement.ViewModels;
using System.Security.Claims;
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
using Task = System.Threading.Tasks.Task;

namespace ConstructionProjectManagement.Tests;

public sealed class Task03ContractServiceTests : IAsyncLifetime
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private ApplicationDbContext _db = null!;
    private ContractService _service = null!;

    public async Task InitializeAsync()
    {
        await _connection.OpenAsync();
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(_connection).Options;
        _db = new ApplicationDbContext(options);
        await _db.Database.MigrateAsync();
        _service = new ContractService(_db);
    }

    public async Task DisposeAsync()
    {
        await _db.DisposeAsync();
        await _connection.DisposeAsync();
    }

    [Fact]
    public async Task VisiblePage_FiltersBeforePagingAndRespectsScope()
    {
        var project = await AddProjectAsync();
        var otherProject = await AddProjectAsync();
        var user = new ApplicationUser { Id = "pagination-manager", UserName = "pagination-manager" };
        _db.Users.Add(user);
        await _db.SaveChangesAsync();
        await AddRoleAsync(user.Id, "Project Manager");
        _db.ProjectMembers.Add(new ProjectMember { ProjectId = project.Id, UserId = user.Id, IsActive = true });
        for (var i = 0; i < 26; i++)
        {
            var linkedProject = i == 25 ? otherProject : project;
            _db.Contracts.Add(new Contract
            {
                ContractNumber = $"PAGE-{i:00}", Title = "HỢP ĐỒNG thử",
#pragma warning disable CS0618
                ProjectId = linkedProject.Id, CreatedById = user.Id, Status = ContractStatus.Draft,
#pragma warning restore CS0618
                ContractProjects = [new ContractProject { ProjectId = linkedProject.Id }]
            });
        }
        await _db.SaveChangesAsync();

        var result = await _service.GetVisiblePageAsync(user.Id, false, false, "hợp đồng thử",
            ContractStatus.Draft, null, 99, 20);
        Assert.Equal(25, result.Total);
        Assert.Equal(2, result.Page);
        Assert.Equal(5, result.Items.Count);
        Assert.DoesNotContain(result.Items, contract => contract.ContractNumber == "PAGE-25");
    }

    [Fact]
    public async Task VisiblePage_CombinesFiltersAndHandlesValueBoundariesAndScopedYears()
    {
        var project = await AddProjectAsync();
        var other = await AddProjectAsync();
        project.Name = "Dự án liên kết";
        var user = new ApplicationUser { Id = "filter-manager", UserName = "filter-manager" };
        _db.Users.Add(user);
        await _db.SaveChangesAsync();
        await AddRoleAsync(user.Id, "Project Manager");
        _db.ProjectMembers.Add(new ProjectMember { ProjectId = project.Id, UserId = user.Id, IsActive = true });
        var values = new[] { 499_999_999m, 500_000_000m, 2_000_000_000m, 2_000_000_001m };
        for (var index = 0; index < values.Length; index++)
        {
            _db.Contracts.Add(new Contract
            {
                ContractNumber = $"FILTER-{index}", Title = "Kiểm thử", ClientName = "Đối tác thử",
#pragma warning disable CS0618
                ProjectId = project.Id,
#pragma warning restore CS0618
                CurrentValue = values[index], EffectiveDate = new DateTime(2023, 5, 1),
                Status = ContractStatus.InProgress, ContractType = ContractType.Construction,
                IsArchived = index == 3,
                ContractProjects = [new ContractProject { ProjectId = project.Id }]
            });
        }
        _db.Contracts.Add(new Contract
        {
            ContractNumber = "FILTER-OUTSIDE", Title = "Ngoài phạm vi",
#pragma warning disable CS0618
            ProjectId = other.Id,
#pragma warning restore CS0618
            CurrentValue = 500_000_000m, EffectiveDate = new DateTime(2045, 1, 1),
            ContractProjects = [new ContractProject { ProjectId = other.Id }]
        });
        await _db.SaveChangesAsync();

        async Task<(IReadOnlyCollection<Contract> Items, int Total, int Page)> Find(
            ContractValueRange? range = null, bool archived = false, string? keyword = null,
            int? year = null, int? selectedProject = null, ContractStatus? status = null,
            ContractType? type = null, int page = 1) =>
            await _service.GetVisiblePageAsync(user.Id, false, archived, keyword, status, type,
                page, 1, projectId: selectedProject, valueRange: range, effectiveYear: year);

        Assert.Equal(1, (await Find(ContractValueRange.Below500Million)).Total);
        var middle = await Find(ContractValueRange.From500MillionTo2Billion, keyword: "đối tác",
            year: 2023, selectedProject: project.Id, status: ContractStatus.InProgress,
            type: ContractType.Construction, page: 2);
        Assert.Equal(2, middle.Total);
        Assert.Equal(2, middle.Page);
        Assert.Contains(Assert.Single(middle.Items).CurrentValue, new[] { 500_000_000m, 2_000_000_000m });
        Assert.Equal(0, (await Find(ContractValueRange.Above2Billion)).Total);
        Assert.Equal(1, (await Find(ContractValueRange.Above2Billion, archived: true)).Total);
        Assert.Equal(3, (await Find(keyword: "dự án liên kết")).Total);
        Assert.Equal(3, (await Find(keyword: project.ProjectCode)).Total);
        Assert.Equal(0, (await Find(year: 2045)).Total);
        Assert.Equal(0, (await Find(selectedProject: other.Id)).Total);
        Assert.Equal(0, (await Find(status: ContractStatus.Completed)).Total);
        Assert.Equal(0, (await Find(type: ContractType.Survey)).Total);
        Assert.Equal(new[] { 2023 }, await _service.GetVisibleEffectiveYearsAsync(user.Id, false));
    }

    [Fact]
    public async Task ApproveAmendment_AppliesValueAndExpirationExactlyOnce()
    {
        var project = await AddProjectAsync();
        var creator = new ApplicationUser { Id = "creator", UserName = "creator", OrganizationName = "Owner" };
        var director = new ApplicationUser { Id = "director", UserName = "director" };
        _db.Users.AddRange(creator, director);
        await AddRoleAsync(director.Id, "Project Director");
        await _db.SaveChangesAsync();

        var contract = new Contract
        {
            ContractNumber = "HD-TEST-0001",
            Title = "Hợp đồng thử nghiệm",
            ProjectId = project.Id,
            OriginalValue = 100,
            CurrentValue = 100,
            ContractValue = 100,
            EffectiveDate = DateTime.UtcNow.Date,
            EndDate = DateTime.UtcNow.Date.AddDays(30),
            CreatedById = creator.Id,
            Status = ContractStatus.InProgress
        };
        _db.Contracts.Add(contract);
        await _db.SaveChangesAsync();
        _db.ContractProjects.Add(new ContractProject { ContractId = contract.Id, ProjectId = project.Id, AllocatedValue = 100 });
        _db.ProjectMembers.Add(new ProjectMember { ProjectId = project.Id, UserId = director.Id, IsActive = true });
        var amendment = new ContractAmendment
        {
            ContractId = contract.Id,
            AmendmentNumber = "HD-TEST-0001-PL01",
            Title = "Điều chỉnh",
            EffectiveDate = DateTime.UtcNow.Date,
            ChangeDescription = "Tăng giá trị và gia hạn",
            ValueAdjustment = 25,
            NewExpirationDate = DateTime.UtcNow.Date.AddDays(60),
            ApprovalStatus = AmendmentApprovalStatus.PendingApproval,
            CreatedById = creator.Id
        };
        _db.ContractAmendments.Add(amendment);
        await _db.SaveChangesAsync();

        var result = await _service.ApproveAmendmentAsync(amendment.Id, director.Id, false);
        Assert.True(result.Succeeded, result.Error);
        await _db.Entry(contract).ReloadAsync();
        Assert.Equal(125m, contract.CurrentValue);
        Assert.Equal(DateTime.UtcNow.Date.AddDays(60), contract.EndDate!.Value);
        Assert.Single(await _db.ContractValueHistories.Where(item => item.AmendmentId == amendment.Id).ToListAsync());

        var repeated = await _service.ApproveAmendmentAsync(amendment.Id, director.Id, false);
        Assert.False(repeated.Succeeded);
    }

    [Fact]
    public async Task CreateAsync_AllowsMultipleProjectAllocations()
    {
        var project1 = await AddProjectAsync();
        var project2 = await AddProjectAsync();
        var manager = new ApplicationUser { Id = "manager-ui", UserName = "manager-ui" };
        _db.Users.Add(manager);
        await AddRoleAsync(manager.Id, "Project Manager");
        _db.ProjectMembers.AddRange(
            new ProjectMember { ProjectId = project1.Id, UserId = manager.Id, IsActive = true },
            new ProjectMember { ProjectId = project2.Id, UserId = manager.Id, IsActive = true });
        await _db.SaveChangesAsync();

        var contract = new Contract
        {
            ContractNumber = "TAM",
            Title = "[FAKE-TASK03] Hợp đồng nhiều dự án",
            ProjectId = project1.Id,
            OriginalValue = 123456,
            CurrentValue = 123456,
            ContractValue = 123456,
            EffectiveDate = DateTime.UtcNow.Date,
            EndDate = DateTime.UtcNow.Date.AddMonths(6),
            Status = ContractStatus.Draft,
            ContractProjects =
            [
                new ContractProject { ProjectId = project1.Id, AllocatedValue = 80000 },
                new ContractProject { ProjectId = project2.Id, AllocatedValue = 43456 }
            ]
        };
        var result = await _service.CreateAsync(contract, manager.Id, false);
        Assert.True(result.Succeeded, result.Error);
        Assert.StartsWith("HD-", contract.ContractNumber);
        Assert.Equal(2, await _db.ContractProjects.CountAsync(item => item.ContractId == contract.Id));
    }

    [Fact]
    public async Task SelfApproval_IsRejected()
    {
        var project = await AddProjectAsync();
        var user = new ApplicationUser { Id = "user-self", UserName = "user-self" };
        _db.Users.Add(user);
        await _db.SaveChangesAsync();
        var contract = new Contract
        {
            ContractNumber = "HD-TEST-SELF",
            Title = "Tự duyệt",
            ProjectId = project.Id,
            OriginalValue = 10,
            CurrentValue = 10,
            ContractValue = 10,
            CreatedById = user.Id,
            Status = ContractStatus.PendingApproval,
            ApprovalStep = 2
        };
        _db.Contracts.Add(contract);
        await _db.SaveChangesAsync();
        var result = await _service.ApproveAsync(contract.Id, user.Id, false);
        Assert.False(result.Succeeded);
    }

    [Fact]
    public async Task ArchivedContract_RemainsVisibleInArchiveViewAndCanBeRestoredInScope()
    {
        var project = await AddProjectAsync();
        var manager = new ApplicationUser
        {
            Id = "manager-archive",
            UserName = "manager-archive",
            FullName = "Quản lý kiểm thử"
        };
        _db.Users.Add(manager);
        await AddRoleAsync(manager.Id, "Project Manager");
        _db.ProjectMembers.Add(new ProjectMember
        {
            ProjectId = project.Id,
            UserId = manager.Id,
            IsActive = true
        });
        await _db.SaveChangesAsync();

        var contract = new Contract
        {
            ContractNumber = "HD-TEST-ARCHIVED",
            Title = "Hợp đồng đã lưu trữ",
            ProjectId = project.Id,
            OriginalValue = 100,
            CurrentValue = 100,
            ContractValue = 100,
            CreatedById = manager.Id,
            IsArchived = true,
            ArchiveReason = "Kiểm thử archive",
            ArchivedAt = DateTime.UtcNow,
            ContractProjects =
            [
                new ContractProject { ProjectId = project.Id, AllocatedValue = 100 }
            ],
            AuditLogs =
            [
                new ContractAuditLog
                {
                    Action = "Archived",
                    PerformedById = manager.Id,
                    Comment = "Kiểm thử archive"
                }
            ]
        };
        _db.Contracts.Add(contract);
        await _db.SaveChangesAsync();

        Assert.Empty(await _service.GetVisibleAsync(manager.Id, false));
        var archivedContracts = await _service.GetVisibleAsync(
            manager.Id, false, CancellationToken.None, includeArchived: true);
        Assert.Contains(archivedContracts, item => item.Id == contract.Id && item.IsArchived);

        var details = await _service.GetByIdAsync(contract.Id, manager.Id, false);
        Assert.NotNull(details);
        Assert.True(details.IsArchived);
        Assert.Equal("Kiểm thử archive", Assert.Single(details.AuditLogs).Comment);

        var restore = await _service.RestoreAsync(contract.Id, manager.Id, false);

        Assert.True(restore.Succeeded, restore.Error);
        await _db.Entry(contract).ReloadAsync();
        Assert.False(contract.IsArchived);
        Assert.Null(contract.ArchivedAt);
        Assert.Null(contract.ArchiveReason);
        Assert.Contains(
            await _db.ContractAuditLogs.Where(item => item.ContractId == contract.Id).ToListAsync(),
            item => item.Action == "Restored" && item.PerformedById == manager.Id);
    }

    [Fact]
    public async Task ArchivedContract_CannotBeViewedOrRestoredOutsideProjectScope()
    {
        var project = await AddProjectAsync();
        var manager = new ApplicationUser { Id = "manager-outside", UserName = "manager-outside" };
        _db.Users.Add(manager);
        await AddRoleAsync(manager.Id, "Project Manager");
        await _db.SaveChangesAsync();

        var contract = new Contract
        {
            ContractNumber = "HD-TEST-OUTSIDE",
            Title = "Ngoài phạm vi",
            ProjectId = project.Id,
            OriginalValue = 100,
            CurrentValue = 100,
            ContractValue = 100,
            IsArchived = true,
            ContractProjects =
            [
                new ContractProject { ProjectId = project.Id, AllocatedValue = 100 }
            ]
        };
        _db.Contracts.Add(contract);
        await _db.SaveChangesAsync();

        Assert.Null(await _service.GetByIdAsync(contract.Id, manager.Id, false));
        Assert.True(await _service.ExistsAsync(contract.Id));
        var restore = await _service.RestoreAsync(contract.Id, manager.Id, false);

        Assert.False(restore.Succeeded);
        Assert.True((await _db.Contracts.SingleAsync(item => item.Id == contract.Id)).IsArchived);
        Assert.Empty(await _db.ContractAuditLogs.Where(item => item.ContractId == contract.Id).ToListAsync());
    }

    [Fact]
    public async Task DirectorCreatesAndEditsWithinScope_AdminStillCannotCreateOrEdit()
    {
        var project = await AddProjectAsync();
        var outside = await AddProjectAsync();
        var director = new ApplicationUser { Id = "director-create", UserName = "director-create" };
        var admin = new ApplicationUser { Id = "admin-create", UserName = "admin-create" };
        _db.Users.AddRange(director, admin);
        await _db.SaveChangesAsync();
        await AddRoleAsync(director.Id, RoleNames.ProjectDirector);
        await AddRoleAsync(admin.Id, RoleNames.Admin);
        await AddRoleAsync(admin.Id, RoleNames.ProjectDirector);
        _db.ProjectMembers.Add(new ProjectMember { ProjectId = project.Id, UserId = director.Id, IsActive = true });
        await _db.SaveChangesAsync();

        using var users = new UserManager<ApplicationUser>(
            new UserStore<ApplicationUser, IdentityRole, ApplicationDbContext>(_db),
            Options.Create(new IdentityOptions()), new PasswordHasher<ApplicationUser>(), [], [],
            new UpperInvariantLookupNormalizer(), new IdentityErrorDescriber(),
            new ServiceCollection().BuildServiceProvider(), NullLogger<UserManager<ApplicationUser>>.Instance);
        ContractsController Controller(ApplicationUser user, params string[] roles)
        {
            var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, user.Id) };
            claims.AddRange(roles.Select(role => new Claim(ClaimTypes.Role, role)));
            var context = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(claims, "test"))
            };
            return new ContractsController(_service, null!, new ProjectService(_db), _db, users)
            {
                ControllerContext = new ControllerContext { HttpContext = context },
                TempData = new TempDataDictionary(context, new TestTempDataProvider())
            };
        }

        var controller = Controller(director, RoleNames.ProjectDirector);
        var model = new ContractEditViewModel { Title = "Director contract", ProjectIds = [project.Id], ContractValue = 100 };
        Assert.IsType<RedirectToActionResult>(await controller.Create(model, default));
        var contract = await _db.Contracts.SingleAsync();
#pragma warning disable CS0618
        Assert.Equal(project.Id, contract.ProjectId);
#pragma warning restore CS0618
        model.Id = contract.Id;
        model.Title = "Updated by director";
        Assert.IsType<RedirectToActionResult>(await controller.Edit(contract.Id, model, default));
        await _db.Entry(contract).ReloadAsync();
        Assert.Equal(model.Title, contract.Title);

        var other = new Contract
        {
#pragma warning disable CS0618
            ContractNumber = "OUTSIDE", Title = "Outside", ProjectId = outside.Id,
#pragma warning restore CS0618
            ContractProjects = [new ContractProject { ProjectId = outside.Id }]
        };
        _db.Contracts.Add(other);
        await _db.SaveChangesAsync();
        model.Id = other.Id;
        Assert.IsType<ForbidResult>(await controller.Edit(other.Id, model, default));

        var adminController = Controller(admin, RoleNames.Admin, RoleNames.ProjectDirector);
        model.Id = contract.Id;
        model.Title = "Admin edit";
        Assert.IsType<ViewResult>(await adminController.Edit(contract.Id, model, default));
        Assert.IsType<ViewResult>(await adminController.Create(model, default));
        await _db.Entry(contract).ReloadAsync();
        Assert.Equal("Updated by director", contract.Title);
    }

    private sealed class TestTempDataProvider : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();
        public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
    }

    private async Task<Project> AddProjectAsync()
    {
        var project = new Project
        {
            ProjectCode = "CP-" + Guid.NewGuid().ToString("N")[..6],
            Name = "Dự án thử nghiệm",
            StartDate = DateTime.UtcNow,
            ExpectedEndDate = DateTime.UtcNow.AddDays(90)
        };
        _db.Projects.Add(project);
        await _db.SaveChangesAsync();
        return project;
    }

    private async Task AddRoleAsync(string userId, string roleName)
    {
        var role = await _db.Roles.SingleOrDefaultAsync(item => item.Name == roleName);
        if (role is null)
        {
            role = new IdentityRole(roleName) { Id = Guid.NewGuid().ToString("N") };
            _db.Roles.Add(role);
            await _db.SaveChangesAsync();
        }
        _db.UserRoles.Add(new IdentityUserRole<string> { UserId = userId, RoleId = role.Id });
        await _db.SaveChangesAsync();
    }
}
