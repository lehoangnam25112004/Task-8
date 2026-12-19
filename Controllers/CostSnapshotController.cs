using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Helpers;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.Services;
using ConstructionProjectManagement.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Task = System.Threading.Tasks.Task;

namespace ConstructionProjectManagement.Controllers;

[Authorize]
public sealed class CostSnapshotController(ApplicationDbContext db, CostSnapshotService snapshots,
    CostSnapshotExportService exports, UserManager<ApplicationUser> users) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct, string? keyword = null, int page = 1,
        int? projectId = null, DateTime? startDate = null, DateTime? endDate = null,
        int? filterProjectId = null, DateTime? filterStartDate = null, DateTime? filterEndDate = null)
    {
        var userId = users.GetUserId(User);
        if (userId is null) return Challenge();
        var access = await Task12Access.LoadAsync(db, userId, ct);
        if (access is null) return Forbid();
        if (!ModelState.IsValid || projectId is <= 0 || filterProjectId is <= 0 ||
            startDate?.Date == DateTime.MinValue.Date || endDate?.Date == DateTime.MaxValue.Date ||
            filterStartDate?.Date == DateTime.MinValue.Date || filterEndDate?.Date == DateTime.MaxValue.Date ||
            startDate.HasValue && endDate.HasValue && startDate.Value.Date > endDate.Value.Date ||
            filterStartDate.HasValue && filterEndDate.HasValue && filterStartDate.Value.Date > filterEndDate.Value.Date)
            return BadRequest("Tham số báo cáo đã chốt không hợp lệ.");
        if (projectId.HasValue && !access.CanViewProject(projectId.Value) ||
            filterProjectId.HasValue && !access.CanViewProject(filterProjectId.Value)) return NotFound();
        var ids = await db.ReportSnapshots.AsNoTracking().Where(x => x.ReportType == ProjectReportType.Cost.ToString())
            .OrderByDescending(x => x.GeneratedAt).ThenByDescending(x => x.Id).Select(x => x.Id).ToArrayAsync(ct);
        var visible = new List<CostSnapshotRead>();
        foreach (var id in ids)
        {
            var (snapshot, _) = await snapshots.GetAsync(id, userId, ct);
            if (snapshot is not null) visible.Add(snapshot);
        }
        ViewBag.CanCreate = access.CanGenerateSnapshot;
        ViewBag.IsAdmin = access.IsAdmin;
        var accessibleProjects = await db.Projects.AsNoTracking().Where(x => access.ProjectIds.Contains(x.Id))
            .OrderBy(x => x.ProjectCode).Select(x => new CostReportProject(x.Id, x.ProjectCode, x.Name)).ToListAsync(ct);
        ViewBag.FilterProjects = accessibleProjects.Select(x => new SelectListItem(x.Code + " - " + x.Name,
            x.Id.ToString(), x.Id == filterProjectId)).ToList();
        ViewBag.FilterStart = filterStartDate?.ToString("yyyy-MM-dd");
        ViewBag.FilterEnd = filterEndDate?.ToString("yyyy-MM-dd");
        var projects = await db.Projects.AsNoTracking().Where(x => access.Scope.WritableProjectIds.Contains(x.Id))
            .OrderBy(x => x.ProjectCode)
            .Select(x => new SelectListItem(x.ProjectCode + " - " + x.Name, x.Id.ToString())).ToListAsync(ct);
        foreach (var project in projects)
            project.Selected = projectId.HasValue && project.Value == projectId.Value.ToString();
        ViewBag.Projects = projects;
        if (projectId.HasValue)
        {
            ViewBag.ReportProject = await db.Projects.AsNoTracking().Where(x => x.Id == projectId.Value)
                .Select(x => x.ProjectCode + " - " + x.Name).SingleAsync(ct);
            ViewBag.ProjectUnavailable = !projects.Any(project => project.Selected);
        }
        var today = Task12Rules.LocalDate(DateTime.UtcNow);
        ViewBag.DefaultStart = (startDate ?? new DateTime(today.Year, today.Month, 1)).ToString("yyyy-MM-dd");
        ViewBag.DefaultEnd = (endDate ?? today).ToString("yyyy-MM-dd");
        var startUtc = filterStartDate.HasValue ? Task12Rules.DateToUtc(filterStartDate.Value.Date) : (DateTime?)null;
        var endUtc = filterEndDate.HasValue ? Task12Rules.DateToUtc(filterEndDate.Value.Date.AddDays(1)) : (DateTime?)null;
        var rows = new List<CostSnapshotListRow>();
        foreach (var project in accessibleProjects.Where(x => !filterProjectId.HasValue || x.Id == filterProjectId.Value))
        {
            var matches = visible.Where(snapshot => (!startUtc.HasValue || snapshot.EndUtc > startUtc.Value) &&
                    (!endUtc.HasValue || snapshot.StartUtc < endUtc.Value))
                .SelectMany(snapshot => snapshot.Projects.Where(item => item.ProjectId == project.Id)
                    .Select(item => new CostSnapshotListRow(project, snapshot, item))).ToArray();
            if (matches.Length > 0) rows.AddRange(matches);
            else if (!startUtc.HasValue && !endUtc.HasValue) rows.Add(new CostSnapshotListRow(project, null, null));
        }
        return View(PagedTableViewModel<CostSnapshotListRow>.FromVisible(rows, keyword, page, row =>
            [row.Project.Code, row.Project.Name, row.Snapshot?.GeneratedBy,
                row.Snapshot is null ? "Chưa có báo cáo được phép xem" :
                row.Snapshot.PublishedAt.HasValue ? "Đã công bố" : "Chưa công bố"]));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ProgressSnapshotCreate input, CancellationToken ct,
        string? returnUrl = null, string? returnReport = null)
    {
        var userId = users.GetUserId(User);
        if (userId is null) return Challenge();
        if (!ModelState.IsValid) return BadRequest("Dữ liệu chốt báo cáo không hợp lệ.");
        var indexPath = Url.Action(nameof(Index))!.TrimEnd('/');
        var baseUri = new Uri($"{Request.Scheme}://{Request.Host}");
        var safeReturnUrl = Url.IsLocalUrl(returnUrl) && Uri.TryCreate(baseUri, returnUrl, out var requested) &&
            (requested.AbsolutePath.TrimEnd('/').Equals(indexPath, StringComparison.OrdinalIgnoreCase) ||
             requested.AbsolutePath.TrimEnd('/').Equals(indexPath + "/Index", StringComparison.OrdinalIgnoreCase))
            ? returnUrl : null;
        var (id, error) = await snapshots.CreateAsync(input, userId, ct);
        if (id.HasValue) return RedirectToAction(nameof(Details), new { id, returnUrl = safeReturnUrl, returnReport });
        TempData["ErrorMessage"] = error;
        return safeReturnUrl is null ? RedirectToAction(nameof(Index)) : LocalRedirect(safeReturnUrl);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        var userId = users.GetUserId(User);
        if (userId is null) return Challenge();
        var (snapshot, _) = await snapshots.GetAsync(id, userId, ct);
        return snapshot is null ? NotFound() : RenderSnapshot(snapshot);
    }

    [HttpGet]
    public async Task<IActionResult> Preview(int id, CancellationToken ct)
    {
        var userId = users.GetUserId(User);
        if (userId is null) return Challenge();
        var (snapshot, _) = await snapshots.GetClientPreviewAsync(id, userId, ct);
        if (snapshot is null) return NotFound();
        ViewBag.Preview = true;
        return RenderSnapshot(snapshot);
    }

    private IActionResult RenderSnapshot(CostSnapshotRead snapshot)
    {
        var tables = new Dictionary<int, CostSnapshotTables>();
        foreach (var project in snapshot.Projects)
        {
            if (project.Internal is not { } report) continue;
            var prefix = $"project{project.ProjectId}";
            var category = Request.Query[prefix + "CategoriesFilter"].ToString();
            var workItem = Request.Query[prefix + "WorkItemsFilter"].ToString();
            var maintenanceType = Request.Query[prefix + "MaintenanceType"].ToString();
            var expenseCategory = Request.Query[prefix + "ExpensesCategory"].ToString();
            var expenseStatus = Request.Query[prefix + "ExpensesStatus"].ToString();
            var workItemId = 0;
            if ((!string.IsNullOrEmpty(workItem) && (!int.TryParse(workItem, out workItemId) || workItemId <= 0)) ||
                (!string.IsNullOrEmpty(expenseStatus) && expenseStatus != "Legacy" &&
                 !Enum.GetNames<ExpenseStatus>().Contains(expenseStatus, StringComparer.Ordinal)))
                return BadRequest("Bộ lọc báo cáo chi phí không hợp lệ.");
            var categoryFilter = TableFilter.FromValues(prefix + "CategoriesFilter", "Danh mục", category, report.Categories.Select(row => row.Category), Helpers.UiDisplay.Category);
            var maintenanceFilter = TableFilter.FromValues(prefix + "MaintenanceType", "Loại bảo trì", maintenanceType, report.Maintenance.Select(row => row.MaintenanceType), Helpers.UiDisplay.Category);
            var expenseCategoryFilter = TableFilter.FromValues(prefix + "ExpensesCategory", "Danh mục", expenseCategory, report.Expenses.Select(row => row.Category), Helpers.UiDisplay.Category);
            var workItemOptions = report.WorkItems.Select(row => new TableFilterOption(row.Id.ToString(), $"{row.Code} - {row.Name}")).ToList();
            if (!string.IsNullOrEmpty(workItem) && !workItemOptions.Any(option => option.Value == workItem))
                workItemOptions.Add(new TableFilterOption(workItem, $"Hạng mục #{workItem}"));
            var workItemFilter = new TableFilter(prefix + "WorkItemsFilter", "Hạng mục WBS", workItem,
                new[] { new TableFilterOption("", "Tất cả hạng mục") }.Concat(workItemOptions).ToArray());
            var statusFilter = new TableFilter(prefix + "ExpensesStatus", "Trạng thái", expenseStatus,
                new[] { new TableFilterOption("", "Tất cả trạng thái"), new TableFilterOption("Legacy", "Dữ liệu cũ") }
                    .Concat(Enum.GetValues<ExpenseStatus>().Select(value => new TableFilterOption(value.ToString(), value.DisplayName()))).ToArray());
            if (!PagedTableViewModel<CostReportCategory>.TryFromQuery(
                    report.Categories.Where(row => string.IsNullOrEmpty(category) || row.Category == category), Request.Query,
                    prefix + "Categories", prefix + "-categories",
                    row => [row.Category, row.Recorded.ToString("N2"), row.Confirmed.ToString("N2")], out var categories, [categoryFilter]) ||
                !PagedTableViewModel<CostReportWorkItem>.TryFromQuery(
                    report.WorkItems.Where(row => string.IsNullOrEmpty(workItem) || row.Id == workItemId), Request.Query,
                    prefix + "WorkItems", prefix + "-work-items", row => [row.Code, row.Name,
                        row.DirectRecorded.ToString("N2"), row.SubtreeRecorded.ToString("N2"),
                        row.DirectConfirmed.ToString("N2"), row.SubtreeConfirmed.ToString("N2"), row.SubtreeBudget.ToString("N2")], out var workItems, [workItemFilter]) ||
                !PagedTableViewModel<CostReportRow>.TryFromQuery(
                    report.Expenses.Where(row => (string.IsNullOrEmpty(expenseCategory) || row.Category == expenseCategory) &&
                        (string.IsNullOrEmpty(expenseStatus) || (row.Status?.ToString() ?? "Legacy") == expenseStatus)), Request.Query,
                    prefix + "Expenses", prefix + "-expenses", row => [row.ExpenseDate.ToString("dd/MM/yyyy"),
                        row.Category, row.Description, row.Status?.ToString() ?? "Legacy", row.Status?.DisplayName(), row.Amount.ToString("N2")], out var expenses, [expenseCategoryFilter, statusFilter]) ||
                !PagedTableViewModel<CostReportMaintenance>.TryFromQuery(
                    report.Maintenance.Where(row => string.IsNullOrEmpty(maintenanceType) || row.MaintenanceType == maintenanceType), Request.Query,
                    prefix + "Maintenance", prefix + "-maintenance", row => [row.EquipmentCode, row.EquipmentName,
                        row.PerformedAt.ToString("dd/MM/yyyy"), row.MaintenanceType, Helpers.UiDisplay.Category(row.MaintenanceType),
                        row.Cost.ToString("N2")], out var maintenance, [maintenanceFilter]))
                return BadRequest("Trang báo cáo chi phí không hợp lệ.");
            tables.Add(project.ProjectId, new CostSnapshotTables(categories, workItems, expenses, maintenance));
        }
        ViewBag.Tables = tables;
        return View("Details", snapshot);
    }

    [HttpGet]
    public async Task<IActionResult> Download(int id, string format, CancellationToken ct)
    {
        var userId = users.GetUserId(User);
        if (userId is null) return Challenge();
        var (snapshot, _) = await snapshots.GetForExportAsync(id, userId, ct);
        if (snapshot is null) return NotFound();
        var (data, error) = exports.Export(snapshot, format);
        if (data is null) return BadRequest(error);
        return File(data, format == "xlsx" ? "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" : "application/pdf",
            $"chi-phi-{id}.{format}");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Publish(int id, Guid rowVersion, string? reason, CancellationToken ct)
    {
        var userId = users.GetUserId(User);
        if (userId is null) return Challenge();
        if (!ModelState.IsValid || rowVersion == Guid.Empty) return BadRequest("Dữ liệu công bố không hợp lệ.");
        var result = await snapshots.PublishAsync(id, rowVersion, userId, reason, ct);
        TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] =
            result.Succeeded ? "Đã công bố báo cáo chi phí." : result.Error;
        return RedirectToAction(nameof(Preview), new { id });
    }
}
