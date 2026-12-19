using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Controllers;
using ConstructionProjectManagement.Helpers;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.Services;
using ConstructionProjectManagement.ViewModels;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Options;
using System.Security.Claims;
using TaskEntity = ConstructionProjectManagement.Models.Task;
using Task = System.Threading.Tasks.Task;
using System.Text.Json;
using ClosedXML.Excel;
using QuestPDF.Infrastructure;
using UglyToad.PdfPig;

namespace ConstructionProjectManagement.Tests;

public sealed class Task12CostReportTests : IAsyncLifetime
{
    private sealed class SnapshotIndexRouter : IRouter
    {
        public Task RouteAsync(RouteContext context) => Task.CompletedTask;
        public VirtualPathData? GetVirtualPath(VirtualPathContext context) => new(this, "CostSnapshot");
    }

    [Theory]
    [InlineData("CP-7-ad74b1598b6943b8b6153cb15eb8f6ad", "CP-CU-000042")]
    [InlineData("CP-8-ad74b1598b6943b8b6153cb15eb8f6ad", "CP-8-ad74b1598b6943b8b6153cb15eb8f6ad")]
    [InlineData("CP-CUSTOM-ABC", "CP-CUSTOM-ABC")]
    [InlineData(null, "Dữ liệu cũ")]
    public void ExpenseDisplayPreservesCustomAndLegacyCodes(string? stored, string expected)
    {
        var expense = new ExpenseReadViewModel { Id = 42, ProjectId = 7, ExpenseCode = stored };
        Assert.Equal(expected, expense.DisplayExpenseCode);
        Assert.Equal(stored, expense.ExpenseCode);
        Assert.Equal("Dự án #7", expense.DisplayProject);
    }

    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private ApplicationDbContext db = null!;
    private Project project = null!;
    private readonly Dictionary<string, ApplicationUser> users = [];
    private CostReportService Service => new(db, TimeProvider.System, NullLogger<CostReportService>.Instance);
    private CostSnapshotService Snapshots => new(db, Service, TimeProvider.System, NullLogger<CostSnapshotService>.Instance);
    private CostReportFilter Filter => new()
    {
        ProjectId = project.Id, StartDate = new DateTime(2026, 3, 1), EndDate = new DateTime(2026, 3, 3)
    };

    public async Task InitializeAsync()
    {
        await connection.OpenAsync();
        db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options);
        await db.Database.MigrateAsync();
        project = new Project { ProjectCode = "RPT", Name = "Report", ClientName = "Client A", Status = ProjectStatus.InProgress };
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
    public async Task LiveReportListShowsOnlyAccessibleProjectsAndUsesExistingCalculations()
    {
        var manager = users[RoleNames.ProjectManager];
        var outside = new Project { ProjectCode = "OUT", Name = "Outside", Status = ProjectStatus.InProgress };
        db.Projects.Add(outside);
        db.ProjectExpenses.Add(Expense("List test", 45m, ExpenseStatus.Confirmed, new DateTime(2026, 3, 2)));
        await db.SaveChangesAsync();
        using var userManager = new UserManager<ApplicationUser>(
            new UserStore<ApplicationUser, IdentityRole, ApplicationDbContext>(db),
            Options.Create(new IdentityOptions()), new PasswordHasher<ApplicationUser>(), [], [],
            new UpperInvariantLookupNormalizer(), new IdentityErrorDescriber(),
            new ServiceCollection().BuildServiceProvider(), NullLogger<UserManager<ApplicationUser>>.Instance);
        var controller = new CostReportController(db, Service, new MaintenanceReportExportService(), userManager)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, manager.Id)], "test"))
            } }
        };
        var result = Assert.IsType<ViewResult>(await controller.Index(CancellationToken.None,
            startDate: new DateTime(2026, 3, 1), endDate: new DateTime(2026, 3, 3)));
        var model = Assert.IsType<CostReportListViewModel>(result.Model);
        var row = Assert.Single(model.Page.Items);
        Assert.Equal(project.Id, row.Project.Id);
        Assert.Equal(45m, row.Report!.ConfirmedInPeriod);
        Assert.Equal(45m, row.Report.ConfirmedToCutoff);
        result = Assert.IsType<ViewResult>(await controller.Index(CancellationToken.None, keyword: "RPT",
            projectId: project.Id, startDate: new DateTime(2026, 4, 1), endDate: new DateTime(2026, 4, 3)));
        row = Assert.Single(Assert.IsType<CostReportListViewModel>(result.Model).Page.Items);
        Assert.Equal(project.Id, row.Project.Id);
        Assert.Equal(0m, row.Report!.ConfirmedInPeriod);
        Assert.IsType<NotFoundResult>(await controller.Index(CancellationToken.None, projectId: outside.Id));
        result = Assert.IsType<ViewResult>(await controller.Index(CancellationToken.None, keyword: "missing"));
        Assert.Empty(Assert.IsType<CostReportListViewModel>(result.Model).Page.Items);
        Assert.IsType<BadRequestObjectResult>(await controller.Index(CancellationToken.None,
            startDate: new DateTime(2026, 3, 3), endDate: new DateTime(2026, 3, 1)));
    }

    [Fact]
    public async Task SnapshotContextPrefillsOnlyWritableProjectsAndRejectsInvalidOrOutsideScope()
    {
        var manager = users[RoleNames.ProjectManager];
        using var userManager = new UserManager<ApplicationUser>(
            new UserStore<ApplicationUser, IdentityRole, ApplicationDbContext>(db),
            Options.Create(new IdentityOptions()), new PasswordHasher<ApplicationUser>(), [], [],
            new UpperInvariantLookupNormalizer(), new IdentityErrorDescriber(),
            new ServiceCollection().BuildServiceProvider(), NullLogger<UserManager<ApplicationUser>>.Instance);
        var controller = new CostSnapshotController(db, Snapshots, new CostSnapshotExportService(), userManager)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, manager.Id)], "test"))
            } }
        };
        var start = new DateTime(2026, 3, 1);
        var end = new DateTime(2026, 3, 3);
        Assert.IsType<ViewResult>(await controller.Index(CancellationToken.None, projectId: project.Id, startDate: start, endDate: end));
        var options = Assert.IsType<List<SelectListItem>>((object)controller.ViewBag.Projects);
        Assert.True(Assert.Single(options, option => option.Value == project.Id.ToString()).Selected);
        Assert.Equal("2026-03-01", (string)controller.ViewBag.DefaultStart);
        Assert.Equal("2026-03-03", (string)controller.ViewBag.DefaultEnd);
        Assert.IsType<BadRequestObjectResult>(await controller.Index(CancellationToken.None, startDate: end, endDate: start));
        var outside = new Project { ProjectCode = "OUT", Name = "Outside", Status = ProjectStatus.InProgress };
        db.Projects.Add(outside);
        await db.SaveChangesAsync();
        Assert.IsType<NotFoundResult>(await controller.Index(CancellationToken.None, projectId: outside.Id));

        project.Status = ProjectStatus.Completed;
        await db.SaveChangesAsync();
        Assert.IsType<ViewResult>(await controller.Index(CancellationToken.None, projectId: project.Id, startDate: start, endDate: end));
        Assert.DoesNotContain(Assert.IsType<List<SelectListItem>>((object)controller.ViewBag.Projects),
            option => option.Value == project.Id.ToString());
        Assert.True((bool)controller.ViewBag.ProjectUnavailable);
        Assert.Equal("RPT - Report", (string)controller.ViewBag.ReportProject);
    }

    [Theory]
    [InlineData("/CostSnapshot?keyword=keep", "/CostSnapshot?keyword=keep")]
    [InlineData("https://example.com", null)]
    [InlineData("/CostReport?keyword=other", null)]
    public async Task CreatingSnapshotKeepsOnlySafeSnapshotListReturnUrls(string target, string? expected)
    {
        var manager = users[RoleNames.ProjectManager];
        using var userManager = new UserManager<ApplicationUser>(
            new UserStore<ApplicationUser, IdentityRole, ApplicationDbContext>(db),
            Options.Create(new IdentityOptions()), new PasswordHasher<ApplicationUser>(), [], [],
            new UpperInvariantLookupNormalizer(), new IdentityErrorDescriber(),
            new ServiceCollection().BuildServiceProvider(), NullLogger<UserManager<ApplicationUser>>.Instance);
        var http = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, manager.Id)], "test"))
        };
        http.Request.Scheme = "http";
        http.Request.Host = new HostString("localhost");
        var route = new RouteData();
        route.Routers.Add(new SnapshotIndexRouter());
        var context = new ActionContext(http, route, new ControllerActionDescriptor());
        var controller = new CostSnapshotController(db, Snapshots, new CostSnapshotExportService(), userManager)
        {
            ControllerContext = new ControllerContext(context),
            Url = new UrlHelper(context)
        };
        var result = Assert.IsType<RedirectToActionResult>(await controller.Create(new ProgressSnapshotCreate
            { ProjectIds = [project.Id], StartDate = Filter.StartDate, EndDate = Filter.EndDate },
            CancellationToken.None, target, "/CostReport#cost-summary"));
        Assert.Equal("Details", result.ActionName);
        Assert.Equal(expected, result.RouteValues!["returnUrl"]);
        Assert.Equal("/CostReport#cost-summary", result.RouteValues["returnReport"]);
    }

    [Fact]
    public async Task SnapshotDetailsFilterFrozenTablesIndependentlyAndRejectInvalidFilters()
    {
        var manager = users[RoleNames.ProjectManager];
        var phase = new ProjectPhase { ProjectId = project.Id, Name = "Snapshot phase" };
        db.ProjectPhases.Add(phase);
        await db.SaveChangesAsync();
        var item = new WorkItem { ProjectId = project.Id, ProjectPhaseId = phase.Id, WbsCode = "1", Name = "Snapshot item", Level = 1 };
        var equipment = new Equipment { EquipmentCode = "FILTER-EQ", Name = "Snapshot equipment" };
        db.AddRange(item, equipment);
        await db.SaveChangesAsync();
        var draft = Expense("Draft", 40m, ExpenseStatus.Draft, Task12Rules.DateToUtc(new DateTime(2026, 3, 2)));
        draft.Category = "Labor";
        var confirmed = Expense("Confirmed", 60m, ExpenseStatus.Confirmed, Task12Rules.DateToUtc(new DateTime(2026, 3, 2)));
        confirmed.Category = "Other";
        db.ProjectExpenses.AddRange(draft, confirmed);
        db.EquipmentMaintenanceLogs.AddRange(
            new EquipmentMaintenanceLog { ProjectId = project.Id, EquipmentId = equipment.Id,
                MaintenanceType = "Repair", PerformedAt = new DateTime(2026, 3, 2), Cost = 1m },
            new EquipmentMaintenanceLog { ProjectId = project.Id, EquipmentId = equipment.Id,
                MaintenanceType = "Inspection", PerformedAt = new DateTime(2026, 3, 2), Cost = 2m });
        await db.SaveChangesAsync();
        var (snapshotId, error) = await Snapshots.CreateAsync(new ProgressSnapshotCreate
            { ProjectIds = [project.Id], StartDate = Filter.StartDate, EndDate = Filter.EndDate }, manager.Id);
        Assert.Null(error);
        draft.Category = "Changed";
        await db.SaveChangesAsync();

        using var userManager = new UserManager<ApplicationUser>(
            new UserStore<ApplicationUser, IdentityRole, ApplicationDbContext>(db),
            Options.Create(new IdentityOptions()), new PasswordHasher<ApplicationUser>(), [], [],
            new UpperInvariantLookupNormalizer(), new IdentityErrorDescriber(),
            new ServiceCollection().BuildServiceProvider(), NullLogger<UserManager<ApplicationUser>>.Instance);
        var controller = new CostSnapshotController(db, Snapshots, new CostSnapshotExportService(), userManager)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, manager.Id)], "test"))
            } }
        };
        var prefix = $"project{project.Id}";
        controller.Request.QueryString = new QueryString(
            $"?{prefix}CategoriesFilter=Labor&{prefix}WorkItemsFilter={item.Id}&{prefix}MaintenanceType=Repair&{prefix}ExpensesCategory=Other&{prefix}ExpensesStatus=Confirmed&{prefix}ExpensesKeyword=Confirmed");
        var view = Assert.IsType<ViewResult>(await controller.Details(snapshotId!.Value, CancellationToken.None));
        var report = Assert.Single(Assert.IsType<CostSnapshotRead>(view.Model).Projects).Internal!;
        Assert.Equal(100m, report.RecordedInPeriod);
        var table = Assert.IsAssignableFrom<IReadOnlyDictionary<int, CostSnapshotTables>>((object)controller.ViewBag.Tables)[project.Id];
        Assert.Equal("Labor", Assert.Single(table.Categories.Items).Category);
        Assert.Equal(item.Id, Assert.Single(table.WorkItems.Items).Id);
        Assert.Equal("Repair", Assert.Single(table.Maintenance.Items).MaintenanceType);
        Assert.Equal("Other", Assert.Single(table.Expenses.Items).Category);
        Assert.Equal("Confirmed", table.Expenses.Pagination.Filters.Single(filter => filter.Label == "Trạng thái").Value);

        controller.Request.QueryString = new QueryString($"?{prefix}ExpensesStatus=not-a-status");
        Assert.IsType<BadRequestObjectResult>(await controller.Details(snapshotId.Value, CancellationToken.None));
        controller.Request.QueryString = new QueryString($"?{prefix}WorkItemsFilter=not-an-id");
        Assert.IsType<BadRequestObjectResult>(await controller.Details(snapshotId.Value, CancellationToken.None));
    }

    [Fact]
    public async Task SnapshotProjectListKeepsEachVisibleFrozenPeriodAndFiltersByOverlap()
    {
        var manager = users[RoleNames.ProjectManager];
        foreach (var month in new[] { 2, 3 })
        {
            var (id, error) = await Snapshots.CreateAsync(new ProgressSnapshotCreate
            {
                ProjectIds = [project.Id], StartDate = new DateTime(2026, month, 1),
                EndDate = new DateTime(2026, month, 5)
            }, manager.Id);
            Assert.True(id.HasValue, error);
        }
        using var userManager = new UserManager<ApplicationUser>(
            new UserStore<ApplicationUser, IdentityRole, ApplicationDbContext>(db),
            Options.Create(new IdentityOptions()), new PasswordHasher<ApplicationUser>(), [], [],
            new UpperInvariantLookupNormalizer(), new IdentityErrorDescriber(),
            new ServiceCollection().BuildServiceProvider(), NullLogger<UserManager<ApplicationUser>>.Instance);
        var controller = new CostSnapshotController(db, Snapshots, new CostSnapshotExportService(), userManager)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, manager.Id)], "test"))
            } }
        };
        var result = Assert.IsType<ViewResult>(await controller.Index(CancellationToken.None));
        var rows = Assert.IsType<PagedTableViewModel<CostSnapshotListRow>>(result.Model);
        Assert.Equal(2, rows.Items.Count);
        Assert.All(rows.Items, row => Assert.NotNull(row.Report?.Internal));
        result = Assert.IsType<ViewResult>(await controller.Index(CancellationToken.None,
            keyword: "RPT", filterProjectId: project.Id, filterStartDate: new DateTime(2026, 3, 5), filterEndDate: new DateTime(2026, 3, 5)));
        rows = Assert.IsType<PagedTableViewModel<CostSnapshotListRow>>(result.Model);
        Assert.Equal(new DateTime(2026, 3, 1), Assert.Single(rows.Items).Snapshot!.StartUtc.AddHours(7));
        result = Assert.IsType<ViewResult>(await controller.Index(CancellationToken.None,
            filterStartDate: new DateTime(2026, 3, 6), filterEndDate: new DateTime(2026, 3, 6)));
        Assert.Empty(Assert.IsType<PagedTableViewModel<CostSnapshotListRow>>(result.Model).Items);

        controller.HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, users[RoleNames.ClientRepresentative].Id)], "test"));
        result = Assert.IsType<ViewResult>(await controller.Index(CancellationToken.None));
        rows = Assert.IsType<PagedTableViewModel<CostSnapshotListRow>>(result.Model);
        Assert.Null(Assert.Single(rows.Items).Snapshot);
    }

    [Fact]
    public async Task ExpenseHistoryFiltersBeforePagingAndDoesNotSearchHiddenAmounts()
    {
        var manager = users[RoleNames.ProjectManager];
        var expense = Expense("History", 12345m, ExpenseStatus.Draft, DateTime.UtcNow);
        expense.Discipline = ExpenseDiscipline.Site;
        for (var index = 0; index < 23; index++)
            expense.History.Add(new ExpenseHistory
            {
                ActionType = "Created", ActorId = manager.Id, ActorNameSnapshot = "Manager",
                Reason = "match", AmountSnapshot = 12345m, CreatedAt = DateTime.UtcNow.AddMinutes(index)
            });
        expense.History.Add(new ExpenseHistory
        {
            ActionType = "Updated", ActorId = manager.Id, ActorNameSnapshot = "Manager",
            Reason = "match", CreatedAt = DateTime.UtcNow.AddMinutes(24)
        });
        db.ProjectExpenses.Add(expense);
        await db.SaveChangesAsync();

        using var userManager = new UserManager<ApplicationUser>(
            new UserStore<ApplicationUser, IdentityRole, ApplicationDbContext>(db),
            Options.Create(new IdentityOptions()), new PasswordHasher<ApplicationUser>(), [], [],
            new UpperInvariantLookupNormalizer(), new IdentityErrorDescriber(),
            new ServiceCollection().BuildServiceProvider(), NullLogger<UserManager<ApplicationUser>>.Instance);
        var service = new ProjectCostService(db, new ProjectDocumentService(db, new TestEnvironment()),
            TimeProvider.System, NullLogger<ProjectCostService>.Instance);
        var controller = new CostController(db, service, userManager)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, manager.Id)], "test"))
                }
            }
        };
        Assert.IsType<ViewResult>(await controller.Details(expense.Id, CancellationToken.None, "match", 2, "Created"));
        var page = Assert.IsType<PagedTableViewModel<ExpenseHistoryReadViewModel>>((object)controller.ViewBag.History);
        Assert.Equal(23, page.Pagination.TotalCount);
        Assert.Equal(3, page.Items.Count);
        Assert.All(page.Items, row => Assert.Equal("Created", row.Action));
        Assert.Equal(new[] { "", "Created", "Updated" }, Assert.Single(page.Pagination.Filters).Options.Select(x => x.Value));
        Assert.IsType<BadRequestObjectResult>(await controller.Details(expense.Id, CancellationToken.None, historyAction: "Unknown"));
        var amount = 12345m.ToString("N2");
        Assert.IsType<ViewResult>(await controller.Details(expense.Id, CancellationToken.None, amount));
        page = Assert.IsType<PagedTableViewModel<ExpenseHistoryReadViewModel>>((object)controller.ViewBag.History);
        Assert.Equal(23, page.Pagination.TotalCount);

        controller.HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, users[RoleNames.SiteManager].Id)], "test"));
        Assert.IsType<ViewResult>(await controller.Details(expense.Id, CancellationToken.None, amount));
        page = Assert.IsType<PagedTableViewModel<ExpenseHistoryReadViewModel>>((object)controller.ViewBag.History);
        Assert.Equal(0, page.Pagination.TotalCount);
    }

    [Fact]
    public async Task CostAndBudgetFiltersRespectScopeAndBudgetHistoryVersion()
    {
        var manager = users[RoleNames.ProjectManager];
        var outside = new Project { ProjectCode = "OUT", Name = "Outside", Status = ProjectStatus.InProgress };
        db.Projects.Add(outside);
        await db.SaveChangesAsync();
        var draft = Expense("Draft", 10m, ExpenseStatus.Draft, DateTime.UtcNow);
        draft.Category = "Labor";
        var legacy = Expense("Legacy", 20m, null, DateTime.UtcNow);
        var other = Expense("Outside", 30m, ExpenseStatus.Draft, DateTime.UtcNow);
        other.ProjectId = outside.Id;
        other.Category = "Labor";
        db.ProjectExpenses.AddRange(draft, legacy, other);
        var budget = new ProjectBudgetVersion { ProjectId = project.Id, VersionNo = 1, CreatedById = manager.Id,
            ChangeReason = "A", CurrencyCode = "VND", Status = BudgetVersionStatus.Draft };
        var second = new ProjectBudgetVersion { ProjectId = project.Id, VersionNo = 2, CreatedById = manager.Id,
            ChangeReason = "B", CurrencyCode = "VND", Status = BudgetVersionStatus.Approved };
        db.ProjectBudgetVersions.AddRange(budget, second);
        await db.SaveChangesAsync();
        for (var index = 0; index < 23; index++)
            db.Set<Task12AuditLog>().Add(new Task12AuditLog { ProjectId = project.Id, BudgetVersionId = budget.Id,
                Action = "BudgetUpdated", ActorId = manager.Id, ActorNameSnapshot = "Manager",
                Reason = "match", CreatedAt = DateTime.UtcNow.AddSeconds(index) });
        db.Set<Task12AuditLog>().Add(new Task12AuditLog { ProjectId = project.Id, BudgetVersionId = second.Id,
            Action = "BudgetUpdated", ActorId = manager.Id, ActorNameSnapshot = "Manager", Reason = "other" });
        await db.SaveChangesAsync();
        using var userManager = new UserManager<ApplicationUser>(
            new UserStore<ApplicationUser, IdentityRole, ApplicationDbContext>(db),
            Options.Create(new IdentityOptions()), new PasswordHasher<ApplicationUser>(), [], [],
            new UpperInvariantLookupNormalizer(), new IdentityErrorDescriber(),
            new ServiceCollection().BuildServiceProvider(), NullLogger<UserManager<ApplicationUser>>.Instance);
        var service = new ProjectCostService(db, new ProjectDocumentService(db, new TestEnvironment()),
            TimeProvider.System, NullLogger<ProjectCostService>.Instance);
        var context = new ControllerContext { HttpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, manager.Id)], "test"))
        } };
        var costs = new CostController(db, service, userManager) { ControllerContext = context };
        var costResult = Assert.IsType<ViewResult>(await costs.Index(CancellationToken.None, projectId: project.Id, status: "Draft", category: "Labor"));
        var costsPage = Assert.IsType<PagedTableViewModel<ExpenseReadViewModel>>(costResult.Model);
        Assert.Equal(draft.Id, Assert.Single(costsPage.Items).Id);
        costResult = Assert.IsType<ViewResult>(await costs.Index(CancellationToken.None, status: "Legacy"));
        Assert.Equal(legacy.Id, Assert.Single(Assert.IsType<PagedTableViewModel<ExpenseReadViewModel>>(costResult.Model).Items).Id);
        Assert.IsType<BadRequestObjectResult>(await costs.Index(CancellationToken.None, status: "invalid"));
        var budgets = new BudgetController(db, service, userManager) { ControllerContext = context };
        var budgetResult = Assert.IsType<ViewResult>(await budgets.Index(CancellationToken.None, keyword: "Report", projectId: project.Id, status: "Draft"));
        var budgetPage = Assert.IsType<PagedTableViewModel<BudgetReadViewModel>>(budgetResult.Model);
        Assert.Equal(budget.Id, Assert.Single(budgetPage.Items).Id);
        Assert.Equal("RPT - Report", budgetPage.Items[0].DisplayProject);
        Assert.IsType<ViewResult>(await budgets.Details(budget.Id, CancellationToken.None, historyKeyword: "match",
            historyPage: 2, historyAction: "BudgetUpdated"));
        var history = Assert.IsType<PagedTableViewModel<BudgetHistoryReadViewModel>>((object)budgets.ViewBag.History);
        Assert.Equal(23, history.Pagination.TotalCount);
        Assert.Equal(3, history.Items.Count);
        Assert.IsType<BadRequestObjectResult>(await budgets.Details(budget.Id, CancellationToken.None, historyAction: "Unknown"));
        context.HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, users[RoleNames.Worker].Id)], "test"));
        Assert.IsType<NotFoundResult>(await budgets.Details(budget.Id, CancellationToken.None));
    }

    [Fact]
    public async Task LiveReportFiltersOnlyTablesAndKeepsTotalsAndExportsComplete()
    {
        var manager = users[RoleNames.ProjectManager];
        var draft = Expense("Draft", 40m, ExpenseStatus.Draft, Task12Rules.DateToUtc(new DateTime(2026, 3, 2)));
        draft.Category = "Labor";
        var confirmed = Expense("Confirmed", 60m, ExpenseStatus.Confirmed, Task12Rules.DateToUtc(new DateTime(2026, 3, 2)));
        confirmed.Category = "Other";
        db.ProjectExpenses.AddRange(draft, confirmed);
        var equipment = new Equipment { EquipmentCode = "RPT-EQ", Name = "Report equipment" };
        db.Equipment.Add(equipment);
        await db.SaveChangesAsync();
        db.EquipmentMaintenanceLogs.AddRange(
            new EquipmentMaintenanceLog { ProjectId = project.Id, EquipmentId = equipment.Id,
                MaintenanceType = "Repair", PerformedAt = new DateTime(2026, 3, 2), Cost = 1m },
            new EquipmentMaintenanceLog { ProjectId = project.Id, EquipmentId = equipment.Id,
                MaintenanceType = "Inspection", PerformedAt = new DateTime(2026, 3, 2), Cost = 2m });
        await db.SaveChangesAsync();
        using var userManager = new UserManager<ApplicationUser>(
            new UserStore<ApplicationUser, IdentityRole, ApplicationDbContext>(db),
            Options.Create(new IdentityOptions()), new PasswordHasher<ApplicationUser>(), [], [],
            new UpperInvariantLookupNormalizer(), new IdentityErrorDescriber(),
            new ServiceCollection().BuildServiceProvider(), NullLogger<UserManager<ApplicationUser>>.Instance);
        var controller = new CostReportController(db, Service, new MaintenanceReportExportService(), userManager)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, manager.Id)], "test"))
                }
            }
        };
        Assert.IsType<ViewResult>(await controller.Details(Filter, CancellationToken.None,
            categoryFilter: "Labor", maintenanceType: "Repair", expenseCategory: "Other", expenseStatus: "Confirmed"));
        var report = Assert.IsType<CostReportViewModel>((object)controller.ViewBag.Report);
        Assert.Equal(100m, report.RecordedInPeriod);
        Assert.Equal(60m, report.ConfirmedInPeriod);
        Assert.Equal("Labor", Assert.Single(Assert.IsType<PagedTableViewModel<CostReportCategory>>((object)controller.ViewBag.CategoriesPage).Items).Category);
        Assert.Equal("Repair", Assert.Single(Assert.IsType<PagedTableViewModel<CostReportMaintenance>>((object)controller.ViewBag.MaintenancePage).Items).MaintenanceType);
        Assert.Equal(confirmed.Id, Assert.Single(Assert.IsType<PagedTableViewModel<CostReportRow>>((object)controller.ViewBag.ExpensesPage).Items).Id);
        var file = Assert.IsType<FileContentResult>(await controller.DownloadMaintenance(Filter, "xlsx", CancellationToken.None));
        using var workbook = new XLWorkbook(new MemoryStream(file.FileContents));
        Assert.Contains(workbook.Worksheet("Bao tri").CellsUsed(), cell => cell.GetString() == "Inspection");
        Assert.IsType<BadRequestObjectResult>(await controller.Details(Filter, CancellationToken.None, expenseStatus: "not-a-status"));
        Assert.IsType<BadRequestObjectResult>(await controller.Details(new CostReportFilter(), CancellationToken.None));
        controller.HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, users[RoleNames.Worker].Id)], "test"));
        Assert.IsType<ForbidResult>(await controller.Details(Filter, CancellationToken.None));
    }

    [Fact]
    public async Task CostReportUsesInclusiveLocalPeriodAndAllocatesEachExpenseOnce()
    {
        var manager = users[RoleNames.ProjectManager];
        var director = users[RoleNames.ProjectDirector];
        var phase = new ProjectPhase { ProjectId = project.Id, Name = "Phase" };
        db.Add(phase);
        await db.SaveChangesAsync();
        var parent = new WorkItem { ProjectId = project.Id, ProjectPhaseId = phase.Id, WbsCode = "1", Name = "Parent", Level = 1 };
        db.Add(parent);
        await db.SaveChangesAsync();
        var child = new WorkItem { ProjectId = project.Id, ProjectPhaseId = phase.Id, ParentWorkItemId = parent.Id, WbsCode = "1.1", Name = "Child", Level = 2 };
        db.Add(child);
        await db.SaveChangesAsync();
        var task = new TaskEntity { ProjectId = project.Id, WorkItemId = child.Id, Title = "Task" };
        db.Add(task);
        await db.SaveChangesAsync();

        db.ProjectBudgetVersions.AddRange(
            new ProjectBudgetVersion
            {
                ProjectId = project.Id, VersionNo = 1, CreatedById = manager.Id, ApprovedById = director.Id,
                ApprovedAt = new DateTime(2026, 3, 10), EffectiveDate = Task12Rules.DateToUtc(new DateTime(2026, 3, 1)),
                Status = BudgetVersionStatus.Superseded, TotalBudgetAmount = 1000m, ChangeReason = "Baseline",
                Allocations = [new ProjectBudgetAllocation { WorkItemId = child.Id, AllocatedAmount = 600m }]
            },
            new ProjectBudgetVersion
            {
                ProjectId = project.Id, VersionNo = 2, CreatedById = manager.Id, ApprovedById = director.Id,
                ApprovedAt = new DateTime(2026, 3, 10), EffectiveDate = Task12Rules.DateToUtc(new DateTime(2026, 3, 4)),
                Status = BudgetVersionStatus.Approved, TotalBudgetAmount = 2000m, ChangeReason = "Later"
            });
        var original = Expense("Original", 100m, ExpenseStatus.Confirmed, Task12Rules.DateToUtc(new DateTime(2026, 2, 28)));
        original.WorkItemId = parent.Id;
        original.ConfirmedAt = new DateTime(2026, 3, 10);
        db.ProjectExpenses.Add(original);
        await db.SaveChangesAsync();
        var taskExpense = Expense("Task", 40m, ExpenseStatus.Confirmed, new DateTime(2026, 3, 3, 16, 59, 59, DateTimeKind.Utc));
        taskExpense.TaskId = task.Id;
        var correction = Expense("Correction", 10m, ExpenseStatus.Confirmed, Task12Rules.DateToUtc(new DateTime(2026, 3, 2)));
        correction.CorrectionOfExpenseId = original.Id;
        correction.CorrectionDirection = CorrectionDirection.Decrease;
        correction.WorkItemId = parent.Id;
        var legacy = Expense("Legacy", 20m, null, new DateTime(2026, 3, 1));
        legacy.Category = "Legacy";
        var excluded = Expense("After", 500m, ExpenseStatus.Confirmed, Task12Rules.DateToUtc(new DateTime(2026, 3, 4)));
        var rejected = Expense("Rejected", 200m, ExpenseStatus.Rejected, Task12Rules.DateToUtc(new DateTime(2026, 3, 1)));
        db.ProjectExpenses.AddRange(taskExpense, correction, legacy, excluded, rejected);
        await db.SaveChangesAsync();

        var (report, error) = await Service.GetAsync(Filter, manager.Id);
        Assert.Null(error);
        Assert.NotNull(report);
        Assert.Equal(1000m, report.Baseline);
        Assert.Equal(1, report.BaselineVersion);
        Assert.Equal(50m, report.RecordedInPeriod);
        Assert.Equal(30m, report.ConfirmedInPeriod);
        Assert.Equal(130m, report.ConfirmedToCutoff);
        Assert.Equal(-870m, report.Variance);
        Assert.Equal(-87m, report.VariancePercent);
        Assert.Equal(20m, report.UnallocatedRecorded);
        Assert.Equal(30m, Assert.Single(report.Categories, x => x.Category == "Other").Recorded);
        Assert.Equal(20m, Assert.Single(report.Categories, x => x.Category == "Legacy").Recorded);
        var parentRow = Assert.Single(report.WorkItems, x => x.Id == parent.Id);
        var childRow = Assert.Single(report.WorkItems, x => x.Id == child.Id);
        Assert.Equal(-10m, parentRow.DirectRecorded);
        Assert.Equal(30m, parentRow.SubtreeRecorded);
        Assert.Equal(90m, parentRow.DirectConfirmed);
        Assert.Equal(130m, parentRow.SubtreeConfirmed);
        Assert.Equal(600m, parentRow.SubtreeBudget);
        Assert.Equal(40m, childRow.DirectConfirmed);
        Assert.Equal(3, report.Expenses.Count);
    }

    [Fact]
    public async Task ReportRejectsBaselineWithDifferentCurrency()
    {
        var manager = users[RoleNames.ProjectManager];
        db.ProjectBudgetVersions.Add(new ProjectBudgetVersion
        {
            ProjectId = project.Id, VersionNo = 1, CreatedById = manager.Id,
            ApprovedById = users[RoleNames.ProjectDirector].Id, ApprovedAt = DateTime.UtcNow,
            EffectiveDate = Task12Rules.DateToUtc(new DateTime(2026, 3, 1)),
            Status = BudgetVersionStatus.Approved, CurrencyCode = "USD", TotalBudgetAmount = 100m, ChangeReason = "Invalid currency"
        });
        await db.SaveChangesAsync();
        var (report, error) = await Service.GetAsync(Filter, manager.Id);
        Assert.Null(report);
        Assert.NotNull(error);
    }

    [Fact]
    public async Task ReportCanReadWithinAnExistingSnapshotTransaction()
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        var (report, error) = await Service.GetAsync(Filter, users[RoleNames.ProjectManager].Id);
        Assert.Null(error);
        Assert.NotNull(report);
        await transaction.RollbackAsync();
    }

    [Fact]
    public async Task MaintenanceUsesTask09LocalPerformedDateAndIsSeparateFromExpenseTotals()
    {
        var equipment = new Equipment { EquipmentCode = "RPT-EQ", Name = "Equipment" };
        var other = new Project { ProjectCode = "RPT-OTHER", Name = "Other" };
        db.AddRange(equipment, other);
        await db.SaveChangesAsync();
        db.EquipmentMaintenanceLogs.AddRange(
            new EquipmentMaintenanceLog { EquipmentId = equipment.Id, ProjectId = project.Id, MaintenanceType = "Repair",
                PerformedAt = new DateTime(2026, 3, 3, 23, 59, 59), Cost = 72.25m },
            new EquipmentMaintenanceLog { EquipmentId = equipment.Id, ProjectId = project.Id, MaintenanceType = "Periodic",
                PerformedAt = new DateTime(2026, 3, 4), Cost = 100m },
            new EquipmentMaintenanceLog { EquipmentId = equipment.Id, ProjectId = project.Id, MaintenanceType = "Inspection",
                PerformedAt = new DateTime(2026, 3, 1), Cost = null },
            new EquipmentMaintenanceLog { EquipmentId = equipment.Id, ProjectId = other.Id, MaintenanceType = "Repair",
                PerformedAt = new DateTime(2026, 3, 1), Cost = 200m });
        db.ProjectExpenses.Add(Expense("Confirmed", 10m, ExpenseStatus.Confirmed,
            Task12Rules.DateToUtc(new DateTime(2026, 3, 2))));
        await db.SaveChangesAsync();

        var (report, error) = await Service.GetAsync(Filter, users[RoleNames.ProjectManager].Id);
        Assert.Null(error);
        Assert.NotNull(report);
        var reference = Assert.Single(report.Maintenance);
        Assert.Equal(72.25m, reference.Cost);
        Assert.Equal(new DateTime(2026, 3, 3, 23, 59, 59), reference.PerformedAt);
        Assert.Equal(10m, report.RecordedInPeriod);
        Assert.Equal(10m, report.ConfirmedToCutoff);
    }

    [Fact]
    public async Task ReportRechecksRoleScopeActiveAndHidesMoneyFromClientHybrid()
    {
        foreach (var roleName in RoleNames.All)
        {
            var (report, _) = await Service.GetAsync(Filter, users[roleName].Id);
            Assert.Equal(roleName is RoleNames.Admin or RoleNames.ProjectDirector or RoleNames.ProjectManager, report is not null);
            if (report is not null)
            {
                Assert.Null(report.Baseline);
                Assert.Null(report.Variance);
                Assert.Null(report.VariancePercent);
            }
        }
        var manager = users[RoleNames.ProjectManager];
        var crRole = await db.Roles.SingleAsync(x => x.Name == RoleNames.ClientRepresentative);
        db.UserRoles.Add(new IdentityUserRole<string> { UserId = manager.Id, RoleId = crRole.Id });
        await db.SaveChangesAsync();
        Assert.Null((await Service.GetAsync(Filter, manager.Id)).Data);
        var director = users[RoleNames.ProjectDirector];
        var member = await db.ProjectMembers.SingleAsync(x => x.ProjectId == project.Id && x.UserId == director.Id);
        member.IsActive = false;
        await db.SaveChangesAsync();
        Assert.Null((await Service.GetAsync(Filter, director.Id)).Data);
        var admin = users[RoleNames.Admin];
        admin.IsActive = false;
        await db.SaveChangesAsync();
        Assert.Null((await Service.GetAsync(Filter, admin.Id)).Data);
    }

    [Fact]
    public async Task CostPublicationIsFrozenMinimalAndAllowsDirectorClientPreview()
    {
        var manager = users[RoleNames.ProjectManager];
        var director = users[RoleNames.ProjectDirector];
        var client = users[RoleNames.ClientRepresentative];
        var clientRole = await db.Roles.SingleAsync(x => x.Name == RoleNames.ClientRepresentative);
        db.UserRoles.Add(new IdentityUserRole<string> { UserId = director.Id, RoleId = clientRole.Id });
        db.ProjectBudgetVersions.Add(new ProjectBudgetVersion
        {
            ProjectId = project.Id, VersionNo = 1, CreatedById = manager.Id, ApprovedById = director.Id,
            ApprovedAt = new DateTime(2026, 3, 10), EffectiveDate = Task12Rules.DateToUtc(new DateTime(2026, 3, 1)),
            Status = BudgetVersionStatus.Approved, TotalBudgetAmount = 1000m, ChangeReason = "Baseline"
        });
        var confirmed = Expense("Private confirmed detail", 100m, ExpenseStatus.Confirmed,
            Task12Rules.DateToUtc(new DateTime(2026, 2, 28)));
        confirmed.ConfirmedAt = new DateTime(2026, 3, 10);
        db.ProjectExpenses.AddRange(confirmed,
            Expense("Private draft", 400m, ExpenseStatus.Draft, Task12Rules.DateToUtc(new DateTime(2026, 3, 2))),
            Expense("Private submitted", 300m, ExpenseStatus.Submitted, Task12Rules.DateToUtc(new DateTime(2026, 3, 2))),
            Expense("Private legacy", 200m, null, new DateTime(2026, 3, 2)));
        var equipment = new Equipment { EquipmentCode = "PRIVATE", Name = "Private equipment" };
        db.Equipment.Add(equipment);
        await db.SaveChangesAsync();
        db.EquipmentMaintenanceLogs.Add(new EquipmentMaintenanceLog { ProjectId = project.Id, EquipmentId = equipment.Id,
            MaintenanceType = "Private maintenance", PerformedAt = new DateTime(2026, 3, 2), Cost = 9999m });
        await db.SaveChangesAsync();
        var (id, error) = await Snapshots.CreateAsync(new ProgressSnapshotCreate
            { ProjectIds = [project.Id], StartDate = Filter.StartDate, EndDate = Filter.EndDate }, manager.Id);
        Assert.Null(error);
        Assert.Null((await Snapshots.GetAsync(id!.Value, client.Id)).Data);
        Assert.Null((await Snapshots.GetForExportAsync(id.Value, client.Id)).Data);
        var hidden = (await Snapshots.GetForExportAsync(id.Value, director.Id)).Data!;
        Assert.Null(Assert.Single(hidden.Projects).Internal);
        Assert.Null(Assert.Single(hidden.Projects).Client);
        var preview = (await Snapshots.GetClientPreviewAsync(id.Value, director.Id)).Data!;
        var publication = Assert.Single(preview.Projects);
        Assert.Null(publication.Internal);
        Assert.Equal(100m, publication.Client!.ConfirmedToCutoff);
        Assert.Equal(1000m, publication.Client.Baseline);
        Assert.Equal(-900m, publication.Client.Variance);
        Assert.DoesNotContain("Private", JsonSerializer.Serialize(preview));
        Assert.False((await Snapshots.PublishAsync(id.Value, Guid.NewGuid(), director.Id, null)).Succeeded);
        Assert.True((await Snapshots.PublishAsync(id.Value, preview.RowVersion, director.Id, null)).Succeeded);
        db.ProjectExpenses.Add(Expense("Later confirmation", 900m, ExpenseStatus.Confirmed,
            Task12Rules.DateToUtc(new DateTime(2026, 3, 2))));
        await db.SaveChangesAsync();
        var frozen = (await Snapshots.GetForExportAsync(id.Value, client.Id)).Data!;
        Assert.Equal(100m, Assert.Single(frozen.Projects).Client!.ConfirmedToCutoff);
        var exporter = new CostSnapshotExportService();
        var (xlsx, xlsxError) = exporter.Export(frozen, "xlsx");
        Assert.Null(xlsxError);
        using (var workbook = new XLWorkbook(new MemoryStream(xlsx!)))
        {
            var cells = workbook.Worksheet("Chi phi").CellsUsed().Select(x => x.GetString()).ToArray();
            Assert.DoesNotContain(cells, x => x.Contains("Private") || x.Contains("Ghi nhận") || x.Contains("Bảo trì"));
            Assert.Equal(100m, workbook.Worksheet("Chi phi").Cell(6, 2).GetValue<decimal>());
        }
        QuestPDF.Settings.License = LicenseType.Community;
        var (pdf, pdfError) = exporter.Export(frozen, "pdf");
        Assert.Null(pdfError);
        using (var document = PdfDocument.Open(pdf!))
        {
            var text = document.GetPage(1).Text;
            Assert.Contains("Xác nhận lũy kế", text);
            Assert.DoesNotContain("Private", text);
            Assert.DoesNotContain("Ghi nhận", text);
            Assert.DoesNotContain("Bảo trì", text);
        }
        await db.ProjectExpenses.Where(x => x.Id == confirmed.Id).ExecuteUpdateAsync(x => x.SetProperty(e => e.IsDeleted, true));
        Assert.Null((await Snapshots.GetAsync(id.Value, client.Id)).Data);
        Assert.Null((await Snapshots.GetForExportAsync(id.Value, client.Id)).Data);
    }

    [Fact]
    public async Task SnapshotRequiresEntireMultiProjectScopeAndIndependentApproval()
    {
        var manager = users[RoleNames.ProjectManager];
        var director = users[RoleNames.ProjectDirector];
        var client = users[RoleNames.ClientRepresentative];
        var second = new Project { ProjectCode = "COST2", Name = "Second", ClientName = "Client A", Status = ProjectStatus.InProgress };
        foreach (var user in new[] { manager, director, client })
            second.Members.Add(new ProjectMember { UserId = user.Id, IsActive = true });
        db.Projects.Add(second);
        await db.SaveChangesAsync();
        var (id, error) = await Snapshots.CreateAsync(new ProgressSnapshotCreate
            { ProjectIds = [project.Id, second.Id], StartDate = Filter.StartDate, EndDate = Filter.EndDate }, manager.Id);
        Assert.Null(error);
        var read = (await Snapshots.GetAsync(id!.Value, manager.Id)).Data!;
        Assert.False((await Snapshots.PublishAsync(id.Value, read.RowVersion, manager.Id, null)).Succeeded);
        Assert.True((await Snapshots.PublishAsync(id.Value, read.RowVersion, director.Id, null)).Succeeded);
        Assert.Equal(2, (await Snapshots.GetAsync(id.Value, client.Id)).Data!.Projects.Count);
        var membership = await db.ProjectMembers.SingleAsync(x => x.ProjectId == second.Id && x.UserId == client.Id);
        membership.IsActive = false;
        await db.SaveChangesAsync();
        Assert.Null((await Snapshots.GetAsync(id.Value, client.Id)).Data);
        Assert.Null((await Snapshots.GetForExportAsync(id.Value, client.Id)).Data);
    }

    [Fact]
    public async Task PublishedCostRejectsChangedTaskAssociationAndDirectorClientMayCreateWithoutDetail()
    {
        var manager = users[RoleNames.ProjectManager];
        var director = users[RoleNames.ProjectDirector];
        var client = users[RoleNames.ClientRepresentative];
        var role = await db.Roles.SingleAsync(x => x.Name == RoleNames.ClientRepresentative);
        db.UserRoles.Add(new IdentityUserRole<string> { UserId = director.Id, RoleId = role.Id });
        var phase = new ProjectPhase { ProjectId = project.Id, Name = "Phase" };
        db.ProjectPhases.Add(phase);
        await db.SaveChangesAsync();
        var item = new WorkItem { ProjectId = project.Id, ProjectPhaseId = phase.Id, WbsCode = "1", Name = "Item", Level = 1 };
        db.WorkItems.Add(item);
        await db.SaveChangesAsync();
        var task = new TaskEntity { ProjectId = project.Id, WorkItemId = item.Id, Title = "Task" };
        db.Tasks.Add(task);
        await db.SaveChangesAsync();
        var expense = Expense("Private", 50m, ExpenseStatus.Confirmed, Task12Rules.DateToUtc(new DateTime(2026, 3, 2)));
        expense.TaskId = task.Id;
        db.ProjectExpenses.Add(expense);
        await db.SaveChangesAsync();
        var input = new ProgressSnapshotCreate { ProjectIds = [project.Id], StartDate = Filter.StartDate, EndDate = Filter.EndDate };
        var (hybridId, hybridError) = await Snapshots.CreateAsync(input, director.Id);
        Assert.Null(hybridError);
        var hybrid = (await Snapshots.GetAsync(hybridId!.Value, director.Id)).Data!;
        Assert.Null(Assert.Single(hybrid.Projects).Internal);
        Assert.Null(Assert.Single(hybrid.Projects).Client);
        Assert.False((await Snapshots.PublishAsync(hybridId.Value, hybrid.RowVersion, director.Id, null)).Succeeded);
        var (id, error) = await Snapshots.CreateAsync(input, manager.Id);
        Assert.Null(error);
        var preview = (await Snapshots.GetClientPreviewAsync(id!.Value, director.Id)).Data!;
        Assert.True((await Snapshots.PublishAsync(id.Value, preview.RowVersion, director.Id, null)).Succeeded);
        Assert.NotNull((await Snapshots.GetAsync(id.Value, client.Id)).Data);
        await db.Tasks.Where(x => x.Id == task.Id).ExecuteUpdateAsync(x => x.SetProperty(t => t.WorkItemId, (int?)null));
        Assert.Null((await Snapshots.GetForExportAsync(id.Value, client.Id)).Data);
    }

    [Theory]
    [InlineData(ProjectStatus.Completed, false)]
    [InlineData(ProjectStatus.Cancelled, false)]
    [InlineData(ProjectStatus.InProgress, true)]
    public async Task ClosedProjectsPermitInternalExportButNotUnpublishedClient(ProjectStatus status, bool archived)
    {
        var (id, error) = await Snapshots.CreateAsync(new ProgressSnapshotCreate
            { ProjectIds = [project.Id], StartDate = Filter.StartDate, EndDate = Filter.EndDate }, users[RoleNames.ProjectManager].Id);
        Assert.Null(error);
        project = await db.Projects.SingleAsync(x => x.Id == project.Id);
        project.Status = status;
        project.IsArchived = archived;
        await db.SaveChangesAsync();
        Assert.NotNull((await Snapshots.GetForExportAsync(id!.Value, users[RoleNames.ProjectManager].Id)).Data);
        Assert.Null((await Snapshots.GetForExportAsync(id.Value, users[RoleNames.ClientRepresentative].Id)).Data);
    }

    private ProjectExpense Expense(string description, decimal amount, ExpenseStatus? status, DateTime date) => new()
    {
        ProjectId = project.Id, RecordedById = users[RoleNames.ProjectManager].Id, Category = "Other",
        Description = description, Amount = amount, Status = status, ExpenseDate = date
    };

    private sealed class TestEnvironment : IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = "Tests";
        public string EnvironmentName { get; set; } = "Testing";
        public string ContentRootPath { get; set; } = "";
        public string WebRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
    }
}
