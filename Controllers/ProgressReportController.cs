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
public sealed class ProgressReportController(ApplicationDbContext db, ProgressReportService reports,
    ProgressSnapshotExportService exports, UserManager<ApplicationUser> users) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] ProgressReportFilter filter, CancellationToken ct,
        string? activeKeyword = null, int activePage = 1, string? cancelledKeyword = null, int cancelledPage = 1,
        int? listProjectId = null, string? keyword = null, int page = 1)
    {
        var userId = users.GetUserId(User);
        if (userId is null) return Challenge();
        var access = await Task12Access.LoadAsync(db, userId, ct);
        if (access is null || !ProgressReportService.CanViewLive(access)) return Forbid();
        ViewBag.CanExport = access.IsManager || access.Has(RoleNames.SiteManager) ||
            access.Has(RoleNames.SupervisingEngineer) || access.Has(RoleNames.MaterialsStaff);
        var projects = await db.Projects.AsNoTracking().Where(x => access.ProjectIds.Contains(x.Id))
            .OrderBy(x => x.ProjectCode)
            .Select(x => new SelectListItem(x.ProjectCode + " - " + x.Name, x.Id.ToString())).ToListAsync(ct);
        ViewBag.Projects = projects;
        if (!Request.Query.ContainsKey("ProjectId"))
        {
            ModelState.Remove(nameof(filter.ProjectId));
            var today = Task12Rules.LocalDate(DateTime.UtcNow);
            if (!Request.Query.ContainsKey("StartDate")) filter.StartDate = new DateTime(today.Year, today.Month, 1);
            if (!Request.Query.ContainsKey("EndDate")) filter.EndDate = today;
            if (listProjectId.HasValue && !access.CanViewProject(listProjectId.Value)) return NotFound();
            if (!ModelState.IsValid || page < 1 || filter.StartDate == default ||
                filter.EndDate == default || filter.StartDate.Date > filter.EndDate.Date ||
                filter.EndDate.Date == DateTime.MaxValue.Date)
                return BadRequest("Bộ lọc báo cáo không hợp lệ.");
            var list = await LiveReportListBuilder.BuildAsync(projects, listProjectId, filter.StartDate, filter.EndDate,
                keyword, page, id => reports.GetAsync(new ProgressReportFilter
                { ProjectId = id, StartDate = filter.StartDate, EndDate = filter.EndDate }, userId, ct),
                report => (report.Tasks.Count(row => row.Status != Models.TaskStatus.Cancelled),
                    report.Tasks.Count(row => row.Status == Models.TaskStatus.Cancelled)));
            return View("Index", list);
        }
        if (!access.CanViewProject(filter.ProjectId)) return NotFound();
        if (ModelState.IsValid)
        {
            var (report, error) = await reports.GetAsync(filter, userId, ct);
            if (report is not null)
            {
                ViewBag.Report = report;
                var activeTasks = report.Tasks.Where(row => row.Status != Models.TaskStatus.Cancelled).ToArray();
                var cancelledTasks = report.Tasks.Where(row => row.Status == Models.TaskStatus.Cancelled).ToArray();
                TableFilter Completion(string name) => LiveReportTableFilters.Fixed(Request.Query, name, "Mức hoàn thành",
                    new("zero", "0%"), new("partial", "Trên 0% đến dưới 100%"), new("complete", "100%"),
                    new("other", "Giá trị khác"));
                var activeFilters = new[] {
                    LiveReportTableFilters.Wbs(Request.Query, "activeWbs", activeTasks.Select(row => row.WbsCode)),
                    LiveReportTableFilters.FromRows(Request.Query, "activeStatus", "Trạng thái hiện tại",
                        activeTasks, row => row.Status.ToString(), row => row.Status.DisplayName()),
                    Completion("activeCompletion")
                };
                var cancelledFilters = new[] {
                    LiveReportTableFilters.Wbs(Request.Query, "cancelledWbs", cancelledTasks.Select(row => row.WbsCode)),
                    Completion("cancelledCompletion")
                };
                ViewBag.ActiveTasks = PagedTableViewModel<ProgressReportRow>.FromVisible(
                    activeTasks.Where(row => LiveReportTableFilters.MatchesWbs(activeFilters[0], row.WbsCode) &&
                        LiveReportTableFilters.Matches(activeFilters[1], row.Status.ToString()) &&
                        LiveReportTableFilters.Matches(activeFilters[2], LiveReportTableFilters.Completion(row.PercentComplete))),
                    activeKeyword, activePage, row => row.SearchFields(), "activeKeyword", "activePage", "active-tasks", activeFilters);
                ViewBag.CancelledTasks = PagedTableViewModel<ProgressReportRow>.FromVisible(
                    cancelledTasks.Where(row => LiveReportTableFilters.MatchesWbs(cancelledFilters[0], row.WbsCode) &&
                        LiveReportTableFilters.Matches(cancelledFilters[1], LiveReportTableFilters.Completion(row.PercentComplete))),
                    cancelledKeyword, cancelledPage, row => row.SearchFields(), "cancelledKeyword", "cancelledPage", "cancelled-tasks", cancelledFilters);
            }
            else ModelState.AddModelError(string.Empty, error!);
        }
        return View("Details", filter);
    }

    [HttpGet]
    public Task<IActionResult> Details([FromQuery] ProgressReportFilter filter, CancellationToken ct,
        string? activeKeyword = null, int activePage = 1, string? cancelledKeyword = null, int cancelledPage = 1) =>
        Request.Query.ContainsKey("ProjectId")
            ? Index(filter, ct, activeKeyword, activePage, cancelledKeyword, cancelledPage)
            : Task.FromResult<IActionResult>(BadRequest("Vui lòng chọn dự án."));

    [HttpGet]
    public async Task<IActionResult> Download([FromQuery] ProgressReportFilter filter, string format, CancellationToken ct)
    {
        var userId = users.GetUserId(User);
        if (userId is null) return Challenge();
        if (!ModelState.IsValid) return BadRequest("Dữ liệu xuất báo cáo không hợp lệ.");
        var access = await Task12Access.LoadAsync(db, userId, ct);
        if (access is null || !access.CanViewProject(filter.ProjectId) ||
            !(access.IsManager || access.Has(RoleNames.SiteManager) || access.Has(RoleNames.SupervisingEngineer) ||
              access.Has(RoleNames.MaterialsStaff)))
            return NotFound();
        var (report, error) = await reports.GetAsync(filter, userId, ct);
        if (report is null) return BadRequest(error);
        var (data, exportError) = exports.ExportLive(report, filter.StartDate, filter.EndDate, format);
        if (data is null) return BadRequest(exportError);
        return File(data, format == "xlsx" ? "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" : "application/pdf",
            $"tien-do-hien-hanh-{filter.ProjectId}.{format}");
    }
}
