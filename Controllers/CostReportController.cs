using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Helpers;
using ConstructionProjectManagement.Services;
using ConstructionProjectManagement.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using ConstructionProjectManagement.Models;
using Task = System.Threading.Tasks.Task;

namespace ConstructionProjectManagement.Controllers;

[Authorize]
public sealed class CostReportController(ApplicationDbContext db, CostReportService reports,
    MaintenanceReportExportService exports, UserManager<ApplicationUser> users) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct, int? projectId = null, DateTime? startDate = null,
        DateTime? endDate = null, string? keyword = null, int page = 1)
    {
        var userId = users.GetUserId(User);
        if (userId is null) return Challenge();
        var access = await Task12Access.LoadAsync(db, userId, ct);
        if (access is null || !access.CanSeeMoney) return Forbid();
        var today = Task12Rules.LocalDate(DateTime.UtcNow);
        var start = (startDate ?? new DateTime(today.Year, today.Month, 1)).Date;
        var end = (endDate ?? today).Date;
        if (!ModelState.IsValid || projectId is <= 0 || start == DateTime.MinValue.Date ||
            end == DateTime.MaxValue.Date || start > end)
            return BadRequest("Bộ lọc báo cáo chi phí không hợp lệ.");
        if (projectId.HasValue && !access.CanViewProject(projectId.Value)) return NotFound();
        var projects = await db.Projects.AsNoTracking().Where(x => access.ProjectIds.Contains(x.Id))
            .OrderBy(x => x.ProjectCode).Select(x => new CostReportProject(x.Id, x.ProjectCode, x.Name)).ToListAsync(ct);
        var selected = projects.Where(x => !projectId.HasValue || x.Id == projectId.Value);
        var projectPage = PagedTableViewModel<CostReportProject>.FromVisible(selected, keyword, page,
            x => [x.Code, x.Name], resetFilterNames: ["projectId", "startDate", "endDate"]);
        var rows = new List<CostReportListRow>();
        foreach (var project in projectPage.Items)
        {
            var (report, error) = await reports.GetAsync(new CostReportFilter
                { ProjectId = project.Id, StartDate = start, EndDate = end }, userId, ct);
            rows.Add(new CostReportListRow(project, report, error));
        }
        var options = projects.Select(x => new SelectListItem(x.Code + " - " + x.Name, x.Id.ToString(),
            x.Id == projectId)).ToList();
        return View(new CostReportListViewModel(start, end, projectId, options,
            new PagedTableViewModel<CostReportListRow> { Items = rows, Pagination = projectPage.Pagination }));
    }

    [HttpGet]
    public async Task<IActionResult> Details([FromQuery] CostReportFilter filter, CancellationToken ct,
        string? categoryKeyword = null, int categoryPage = 1, string? workItemKeyword = null, int workItemPage = 1,
        string? maintenanceKeyword = null, int maintenancePage = 1, string? expenseKeyword = null, int expensePage = 1,
        string? categoryFilter = null, string? maintenanceType = null, string? expenseCategory = null, string? expenseStatus = null)
    {
        var userId = users.GetUserId(User);
        if (userId is null) return Challenge();
        var access = await Task12Access.LoadAsync(db, userId, ct);
        if (access is null || !access.CanSeeMoney) return Forbid();
        if (filter.ProjectId == 0) return BadRequest("Vui lòng chọn dự án từ danh sách báo cáo.");
        if (!access.CanViewProject(filter.ProjectId)) return NotFound();
        if (!string.IsNullOrEmpty(expenseStatus) && expenseStatus != "Legacy" &&
            !Enum.GetNames<ExpenseStatus>().Contains(expenseStatus, StringComparer.Ordinal))
            return BadRequest("Trạng thái chi phí không hợp lệ.");
        if (ModelState.IsValid)
        {
            var (report, error) = await reports.GetAsync(filter, userId, ct);
            if (report is not null)
            {
                ViewBag.Report = report;
                var categories = TableFilter.FromValues("categoryFilter", "Danh mục", categoryFilter, report.Categories.Select(row => row.Category), Helpers.UiDisplay.Category);
                var maintenance = TableFilter.FromValues("maintenanceType", "Loại bảo trì", maintenanceType, report.Maintenance.Select(row => row.MaintenanceType), Helpers.UiDisplay.Category);
                var expenseCategories = TableFilter.FromValues("expenseCategory", "Danh mục", expenseCategory, report.Expenses.Select(row => row.Category), Helpers.UiDisplay.Category);
                var expenseStatuses = new TableFilter("expenseStatus", "Trạng thái", expenseStatus,
                    new[] { new TableFilterOption("", "Tất cả trạng thái"), new TableFilterOption("Legacy", "Dữ liệu cũ") }
                        .Concat(Enum.GetValues<ExpenseStatus>().Select(value => new TableFilterOption(value.ToString(), value.DisplayName()))).ToArray());
                ViewBag.CategoriesPage = PagedTableViewModel<CostReportCategory>.FromVisible(
                    report.Categories.Where(row => string.IsNullOrEmpty(categoryFilter) || row.Category == categoryFilter), categoryKeyword, categoryPage,
                    row => [row.Category, row.Recorded.ToString("N2"), row.Confirmed.ToString("N2")],
                    "categoryKeyword", "categoryPage", "cost-categories", [categories]);
                ViewBag.WorkItemsPage = PagedTableViewModel<CostReportWorkItem>.FromVisible(
                    report.WorkItems, workItemKeyword, workItemPage, row => [row.Code, row.Name,
                        row.DirectRecorded.ToString("N2"), row.SubtreeRecorded.ToString("N2"),
                        row.DirectConfirmed.ToString("N2"), row.SubtreeConfirmed.ToString("N2"),
                        report.Baseline.HasValue ? row.SubtreeBudget.ToString("N2") : null],
                    "workItemKeyword", "workItemPage", "cost-work-items");
                ViewBag.MaintenancePage = PagedTableViewModel<CostReportMaintenance>.FromVisible(
                    report.Maintenance.Where(row => string.IsNullOrEmpty(maintenanceType) || row.MaintenanceType == maintenanceType), maintenanceKeyword, maintenancePage,
                    row => [row.PerformedAt.ToString("dd/MM/yyyy"), row.EquipmentCode, row.EquipmentName,
                        row.MaintenanceType, Helpers.UiDisplay.Category(row.MaintenanceType), row.Cost.ToString("N2")],
                    "maintenanceKeyword", "maintenancePage", "cost-maintenance", [maintenance]);
                ViewBag.ExpensesPage = PagedTableViewModel<CostReportRow>.FromVisible(
                    report.Expenses.Where(row => (string.IsNullOrEmpty(expenseCategory) || row.Category == expenseCategory) &&
                        (string.IsNullOrEmpty(expenseStatus) || (row.Status?.ToString() ?? "Legacy") == expenseStatus)),
                    expenseKeyword, expensePage, row => [row.ExpenseDate.ToString("dd/MM/yyyy"),
                        row.Category, row.Description, row.Status?.ToString() ?? "Legacy", row.Status?.DisplayName(), row.Amount.ToString("N2")],
                    "expenseKeyword", "expensePage", "cost-expenses", [expenseCategories, expenseStatuses]);
            }
            else ModelState.AddModelError(string.Empty, error!);
        }
        return View(filter);
    }

    [HttpGet]
    public async Task<IActionResult> DownloadMaintenance([FromQuery] CostReportFilter filter, string format,
        CancellationToken ct)
    {
        var userId = users.GetUserId(User);
        if (userId is null) return Challenge();
        if (!ModelState.IsValid) return BadRequest("Dữ liệu xuất báo cáo không hợp lệ.");
        var (report, error) = await reports.GetAsync(filter, userId, ct);
        if (report is null)
        {
            var access = await Task12Access.LoadAsync(db, userId, ct);
            return access is null || !access.CanSeeMoney || !access.CanViewProject(filter.ProjectId)
                ? NotFound() : BadRequest(error);
        }
        var (data, exportError) = exports.Export(report, format);
        if (data is null) return BadRequest(exportError);
        return File(data, format == "xlsx" ? "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" : "application/pdf",
            $"bao-tri-{filter.ProjectId}.{format}");
    }
}
