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
public sealed class QualityReportController(ApplicationDbContext db, QualityReportService reports,
    QualitySnapshotExportService exports, UserManager<ApplicationUser> users) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] QualityReportFilter filter, CancellationToken ct,
        string? incidentKeyword = null, int incidentPage = 1, string? rfiKeyword = null, int rfiPage = 1,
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
                keyword, page, id => reports.GetAsync(new QualityReportFilter
                { ProjectId = id, StartDate = filter.StartDate, EndDate = filter.EndDate }, userId, ct),
                report => (report.Incidents.Count, report.Rfis.Count));
            return View("Index", list);
        }
        if (!access.CanViewProject(filter.ProjectId)) return NotFound();
        if (ModelState.IsValid)
        {
            var (report, error) = await reports.GetAsync(filter, userId, ct);
            if (report is not null)
            {
                ViewBag.Report = report;
                var incidents = report.Incidents;
                var incidentFilters = new[] {
                    LiveReportTableFilters.FromRows(Request.Query, "incidentStatus", "Trạng thái", incidents,
                        row => row.Status.ToString(), row => row.Status.DisplayName()),
                    LiveReportTableFilters.FromRows(Request.Query, "incidentDate", "Ngày xảy ra / tạo", incidents,
                        row => row.OccurredAtUtc.AddHours(7).ToString("yyyy-MM-dd"),
                        row => row.OccurredAtUtc.AddHours(7).ToString("dd/MM/yyyy"))
                };
                var rfis = report.Rfis;
                var rfiFilters = new[] {
                    LiveReportTableFilters.FromRows(Request.Query, "rfiStatus", "Trạng thái", rfis,
                        row => row.Status.ToString(), row => row.Status.DisplayName()),
                    LiveReportTableFilters.FromRows(Request.Query, "rfiDate", "Ngày tạo", rfis,
                        row => row.CreatedAtUtc.AddHours(7).ToString("yyyy-MM-dd"),
                        row => row.CreatedAtUtc.AddHours(7).ToString("dd/MM/yyyy"))
                };
                var inspections = report.Inspections.SelectMany(group => group.History.Select(row =>
                    new QualityInspectionTableRow(group.TaskId, group.TaskTitle, group.LatestVisible, group.Latest, row))).ToArray();
                var inspectionFilters = new[] {
                    LiveReportTableFilters.FromRows(Request.Query, "inspectionTask", "Công việc nghiệm thu", inspections,
                        row => row.TaskId.ToString(), row => row.TaskTitle),
                    LiveReportTableFilters.FromRows(Request.Query, "inspectionResult", "Kết quả", inspections,
                        row => row.History.Result.ToString(), row => row.History.Result.DisplayName())
                };
                if (!int.TryParse(Request.Query["inspectionGroupPage"].FirstOrDefault() ?? "1", out var inspectionPage) || inspectionPage < 1)
                    return BadRequest("Trang lịch sử nghiệm thu không hợp lệ.");
                ViewBag.IncidentsPage = PagedTableViewModel<QualityIncidentRow>.FromVisible(
                    incidents.Where(row => LiveReportTableFilters.Matches(incidentFilters[0], row.Status.ToString()) &&
                        LiveReportTableFilters.Matches(incidentFilters[1], row.OccurredAtUtc.AddHours(7).ToString("yyyy-MM-dd"))),
                    incidentKeyword, incidentPage,
                    row => [row.OccurredAtUtc.AddHours(7).ToString("dd/MM/yyyy HH:mm"), row.Title, row.Status.ToString(), row.Status.DisplayName()],
                    "incidentKeyword", "incidentPage", "report-incidents", incidentFilters);
                ViewBag.RfisPage = PagedTableViewModel<QualityRfiRow>.FromVisible(
                    rfis.Where(row => LiveReportTableFilters.Matches(rfiFilters[0], row.Status.ToString()) &&
                        LiveReportTableFilters.Matches(rfiFilters[1], row.CreatedAtUtc.AddHours(7).ToString("yyyy-MM-dd"))),
                    rfiKeyword, rfiPage,
                    row => [row.CreatedAtUtc.AddHours(7).ToString("dd/MM/yyyy HH:mm"), row.Subject, row.Status.ToString(), row.Status.DisplayName()],
                    "rfiKeyword", "rfiPage", "report-rfis", rfiFilters);
                ViewBag.InspectionsPage = PagedTableViewModel<QualityInspectionTableRow>.FromVisible(
                    inspections.Where(row => LiveReportTableFilters.Matches(inspectionFilters[0], row.TaskId.ToString()) &&
                        LiveReportTableFilters.Matches(inspectionFilters[1], row.History.Result.ToString())),
                    Request.Query["inspectionGroupKeyword"].ToString(), inspectionPage,
                    row => [row.TaskTitle, row.History.RequestedAtUtc.AddHours(7).ToString("dd/MM/yyyy HH:mm"),
                        row.History.Result.ToString(), row.History.Result.DisplayName()], "inspectionGroupKeyword", "inspectionGroupPage",
                    "report-inspections", inspectionFilters);
            }
            else ModelState.AddModelError(string.Empty, error!);
        }
        return View("Details", filter);
    }

    [HttpGet]
    public Task<IActionResult> Details([FromQuery] QualityReportFilter filter, CancellationToken ct,
        string? incidentKeyword = null, int incidentPage = 1, string? rfiKeyword = null, int rfiPage = 1) =>
        Request.Query.ContainsKey("ProjectId")
            ? Index(filter, ct, incidentKeyword, incidentPage, rfiKeyword, rfiPage)
            : Task.FromResult<IActionResult>(BadRequest("Vui lòng chọn dự án."));

    [HttpGet]
    public async Task<IActionResult> Download([FromQuery] QualityReportFilter filter, string format, CancellationToken ct)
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
            $"chat-luong-hien-hanh-{filter.ProjectId}.{format}");
    }
}
