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
public sealed class ResourceReportController(ApplicationDbContext db, ResourceReportService reports,
    ResourceReportExportService exports, UserManager<ApplicationUser> users) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] ResourceReportFilter filter, CancellationToken ct,
        string? totalsKeyword = null, int totalsPage = 1, string? rowsKeyword = null, int rowsPage = 1,
        string? equipmentKeyword = null, int equipmentPage = 1, int? listProjectId = null,
        string? keyword = null, int page = 1)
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
                keyword, page, id => reports.GetAsync(new ResourceReportFilter
                { ProjectId = id, StartDate = filter.StartDate, EndDate = filter.EndDate }, userId, ct),
                report => (report.Rows.Count, report.EquipmentAssignments.Count));
            return View("Index", list);
        }
        if (!access.CanViewProject(filter.ProjectId)) return NotFound();
        if (ModelState.IsValid)
        {
            var (report, error) = await reports.GetAsync(filter, userId, ct);
            if (report is not null)
            {
                ViewBag.Report = report;
                var totalsFilters = new[] {
                    LiveReportTableFilters.FromRows(Request.Query, "totalsSource", "Nguồn", report.Totals, row => row.Source),
                    LiveReportTableFilters.FromRows(Request.Query, "totalsUnit", "Đơn vị", report.Totals, row => row.Unit)
                };
                var rowsFilters = new[] {
                    LiveReportTableFilters.FromRows(Request.Query, "rowsSource", "Nguồn", report.Rows, row => row.Source),
                    LiveReportTableFilters.FromRows(Request.Query, "rowsUnit", "Đơn vị", report.Rows, row => row.Unit)
                };
                var equipmentFilters = new[] {
                    LiveReportTableFilters.FromRows(Request.Query, "equipmentName", "Thiết bị", report.EquipmentAssignments, row => row.Equipment),
                    LiveReportTableFilters.Fixed(Request.Query, "equipmentState", "Tình trạng thu hồi",
                        new("open", "Chưa thu hồi"), new("returned", "Đã thu hồi"))
                };
                ViewBag.TotalsPage = PagedTableViewModel<ResourceQuantityTotal>.FromVisible(
                    report.Totals.Where(row => LiveReportTableFilters.Matches(totalsFilters[0], row.Source) &&
                        LiveReportTableFilters.Matches(totalsFilters[1], row.Unit)),
                    totalsKeyword, totalsPage, row => [row.Source, row.Name, row.Unit, row.Quantity.ToString()],
                    "totalsKeyword", "totalsPage", "resource-totals", totalsFilters);
                ViewBag.RowsPage = PagedTableViewModel<ResourceQuantityRow>.FromVisible(
                    report.Rows.Where(row => LiveReportTableFilters.Matches(rowsFilters[0], row.Source) &&
                        LiveReportTableFilters.Matches(rowsFilters[1], row.Unit)),
                    rowsKeyword, rowsPage, row => [row.Date.ToString("dd/MM/yyyy"), row.Source,
                        row.Name, row.Unit, row.Quantity.ToString()], "rowsKeyword", "rowsPage", "resource-rows", rowsFilters);
                ViewBag.EquipmentPage = PagedTableViewModel<ResourceEquipmentAssignmentRow>.FromVisible(
                    report.EquipmentAssignments.Where(row => LiveReportTableFilters.Matches(equipmentFilters[0], row.Equipment) &&
                        LiveReportTableFilters.Matches(equipmentFilters[1], row.ReturnedAtUtc.HasValue ? "returned" : "open")),
                    equipmentKeyword, equipmentPage, row =>
                        [row.Equipment, row.HandedOverAtUtc.AddHours(7).ToString("dd/MM/yyyy HH:mm"),
                            row.ReturnedAtUtc?.AddHours(7).ToString("dd/MM/yyyy HH:mm")],
                    "equipmentKeyword", "equipmentPage", "resource-equipment", equipmentFilters);
            }
            else ModelState.AddModelError(string.Empty, error!);
        }
        return View("Details", filter);
    }

    [HttpGet]
    public Task<IActionResult> Details([FromQuery] ResourceReportFilter filter, CancellationToken ct,
        string? totalsKeyword = null, int totalsPage = 1, string? rowsKeyword = null, int rowsPage = 1,
        string? equipmentKeyword = null, int equipmentPage = 1) =>
        Request.Query.ContainsKey("ProjectId")
            ? Index(filter, ct, totalsKeyword, totalsPage, rowsKeyword, rowsPage, equipmentKeyword, equipmentPage)
            : Task.FromResult<IActionResult>(BadRequest("Vui lòng chọn dự án."));

    [HttpGet]
    public async Task<IActionResult> Download([FromQuery] ResourceReportFilter filter, string format, CancellationToken ct)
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
        var (data, exportError) = exports.Export(report, filter.StartDate, filter.EndDate, format);
        if (data is null) return BadRequest(exportError);
        return File(data, format == "xlsx" ? "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" : "application/pdf",
            $"nguon-luc-{filter.ProjectId}.{format}");
    }
}
