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
public sealed class ResourceSnapshotController(ApplicationDbContext db, ResourceSnapshotService snapshots,
    ResourceReportExportService exports, UserManager<ApplicationUser> users) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct, string? keyword = null, int page = 1,
        int? filterProjectId = null, DateTime? filterStartDate = null, DateTime? filterEndDate = null)
    {
        var userId = users.GetUserId(User);
        if (userId is null) return Challenge();
        var access = await Task12Access.LoadAsync(db, userId, ct);
        if (access is null) return Forbid();
        if (!ModelState.IsValid || !ReportSnapshotUi.ValidFilters(filterProjectId, filterStartDate, filterEndDate))
            return BadRequest("Bộ lọc báo cáo đã chốt không hợp lệ.");
        if (filterProjectId.HasValue && !access.CanViewProject(filterProjectId.Value)) return NotFound();
        var ids = await db.ReportSnapshots.AsNoTracking().Where(x => x.ReportType == ProjectReportType.Resources.ToString())
            .OrderByDescending(x => x.GeneratedAt).ThenByDescending(x => x.Id).Select(x => x.Id).ToArrayAsync(ct);
        var visible = new List<ResourceSnapshotRead>();
        foreach (var id in ids)
        {
            var (snapshot, _) = await snapshots.GetAsync(id, userId, ct);
            if (snapshot is not null) visible.Add(snapshot);
        }
        ViewBag.CanCreate = access.CanGenerateSnapshot;
        ViewBag.IsAdmin = access.IsAdmin;
        var labels = await ReportSnapshotUi.ProjectsAsync(db, access.ProjectIds, ct);
        var names = labels.ToDictionary(project => project.Id, project => project.Name);
        ViewBag.ProjectNames = names;
        ViewBag.FilterProjects = labels.Select(project => new SelectListItem($"{project.Code} - {project.Name}",
            project.Id.ToString(), project.Id == filterProjectId)).ToList();
        ViewBag.FilterStart = filterStartDate?.ToString("yyyy-MM-dd");
        ViewBag.FilterEnd = filterEndDate?.ToString("yyyy-MM-dd");
        ViewBag.Projects = await db.Projects.AsNoTracking().Where(x => access.Scope.WritableProjectIds.Contains(x.Id))
            .OrderBy(x => x.ProjectCode)
            .Select(x => new SelectListItem(x.ProjectCode + " - " + x.Name, x.Id.ToString())).ToListAsync(ct);
        var today = Task12Rules.LocalDate(DateTime.UtcNow);
        ViewBag.DefaultStart = new DateTime(today.Year, today.Month, 1).ToString("yyyy-MM-dd");
        ViewBag.DefaultEnd = today.ToString("yyyy-MM-dd");
        var filtered = visible.Where(entry => (!filterProjectId.HasValue || entry.Projects.Any(x => x.ProjectId == filterProjectId)) &&
            ReportSnapshotUi.Matches(entry.StartUtc, entry.EndUtc, filterStartDate, filterEndDate));
        return View(PagedTableViewModel<ResourceSnapshotRead>.FromVisible(filtered, keyword, page, entry =>
            entry.Projects.SelectMany(x => new[] { x.Report.ProjectCode, names.GetValueOrDefault(x.ProjectId) })
                .Concat([entry.GeneratedBy, entry.PublishedAt.HasValue ? "Đã công bố" : "Chưa công bố"])));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ProgressSnapshotCreate input, CancellationToken ct)
    {
        var userId = users.GetUserId(User);
        if (userId is null) return Challenge();
        if (!ModelState.IsValid) return BadRequest("Dữ liệu chốt báo cáo không hợp lệ.");
        var (id, error) = await snapshots.CreateAsync(input, userId, ct);
        if (id.HasValue) return RedirectToAction(nameof(Details), new { id });
        TempData["ErrorMessage"] = error;
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        var userId = users.GetUserId(User);
        if (userId is null) return Challenge();
        var (snapshot, _) = await snapshots.GetAsync(id, userId, ct);
        return snapshot is null ? NotFound() : await RenderSnapshot(snapshot, ct);
    }

    [HttpGet]
    public async Task<IActionResult> Preview(int id, CancellationToken ct)
    {
        var userId = users.GetUserId(User);
        if (userId is null) return Challenge();
        var (snapshot, _) = await snapshots.GetClientPreviewAsync(id, userId, ct);
        if (snapshot is null) return NotFound();
        ViewBag.Preview = true;
        return await RenderSnapshot(snapshot, ct);
    }

    private async Task<IActionResult> RenderSnapshot(ResourceSnapshotRead snapshot, CancellationToken ct)
    {
        ViewBag.ProjectNames = (await ReportSnapshotUi.ProjectsAsync(db, snapshot.Projects.Select(x => x.ProjectId), ct))
            .ToDictionary(project => project.Id, project => project.Name);
        var names = (IReadOnlyDictionary<int, string>)ViewBag.ProjectNames;
        var totals = snapshot.Projects.SelectMany(project => project.Report.Totals.Select(row =>
            new SnapshotProjectRow<ResourceQuantityTotal>(project.ProjectId, project.Report.ProjectCode, names.GetValueOrDefault(project.ProjectId), row))).ToArray();
        var rows = snapshot.Projects.SelectMany(project => project.Report.Rows.Select(row =>
            new SnapshotProjectRow<ResourceQuantityRow>(project.ProjectId, project.Report.ProjectCode, names.GetValueOrDefault(project.ProjectId), row))).ToArray();
        var equipment = snapshot.Projects.SelectMany(project => project.Report.EquipmentAssignments.Select(row =>
            new SnapshotProjectRow<ResourceEquipmentAssignmentRow>(project.ProjectId, project.Report.ProjectCode, names.GetValueOrDefault(project.ProjectId), row))).ToArray();
        var totalsFilters = new[] {
            ReportSnapshotUi.ProjectFilter(Request.Query, "snapshotTotalsProject", totals),
            LiveReportTableFilters.FromRows(Request.Query, "snapshotTotalsSource", "Nguồn", totals, row => row.Data.Source)
        };
        var rowsFilters = new[] {
            ReportSnapshotUi.ProjectFilter(Request.Query, "snapshotRowsProject", rows),
            LiveReportTableFilters.FromRows(Request.Query, "snapshotRowsSource", "Nguồn", rows, row => row.Data.Source)
        };
        var equipmentFilters = new[] {
            ReportSnapshotUi.ProjectFilter(Request.Query, "snapshotEquipmentProject", equipment),
            LiveReportTableFilters.Fixed(Request.Query, "snapshotEquipmentState", "Tình trạng thu hồi",
                new("open", "Chưa thu hồi"), new("returned", "Đã thu hồi"))
        };
        if (!PagedTableViewModel<SnapshotProjectRow<ResourceQuantityTotal>>.TryFromQuery(
                totals.Where(row => LiveReportTableFilters.Matches(totalsFilters[0], row.ProjectId.ToString()) &&
                    LiveReportTableFilters.Matches(totalsFilters[1], row.Data.Source)),
                Request.Query, "snapshotTotals", "snapshot-totals",
                row => [row.ProjectCode, row.ProjectName, row.Data.Source, row.Data.Name, row.Data.Unit, row.Data.Quantity.ToString()],
                out var totalsPage, totalsFilters) ||
            !PagedTableViewModel<SnapshotProjectRow<ResourceQuantityRow>>.TryFromQuery(
                rows.Where(row => LiveReportTableFilters.Matches(rowsFilters[0], row.ProjectId.ToString()) &&
                    LiveReportTableFilters.Matches(rowsFilters[1], row.Data.Source)),
                Request.Query, "snapshotRows", "snapshot-rows",
                row => [row.ProjectCode, row.ProjectName, row.Data.Date.ToString("dd/MM/yyyy"), row.Data.Source,
                    row.Data.Name, row.Data.Unit, row.Data.Quantity.ToString()], out var rowsPage, rowsFilters) ||
            !PagedTableViewModel<SnapshotProjectRow<ResourceEquipmentAssignmentRow>>.TryFromQuery(
                equipment.Where(row => LiveReportTableFilters.Matches(equipmentFilters[0], row.ProjectId.ToString()) &&
                    LiveReportTableFilters.Matches(equipmentFilters[1], row.Data.ReturnedAtUtc.HasValue ? "returned" : "open")),
                Request.Query, "snapshotEquipment", "snapshot-equipment",
                row => [row.ProjectCode, row.ProjectName, row.Data.Equipment,
                    row.Data.HandedOverAtUtc.AddHours(7).ToString("dd/MM/yyyy HH:mm"),
                    row.Data.ReturnedAtUtc?.AddHours(7).ToString("dd/MM/yyyy HH:mm")],
                out var equipmentPage, equipmentFilters))
            return BadRequest("Trang báo cáo nguồn lực không hợp lệ.");
        ViewBag.TotalsPage = totalsPage;
        ViewBag.RowsPage = rowsPage;
        ViewBag.EquipmentPage = equipmentPage;
        return View("Details", snapshot);
    }

    [HttpGet]
    public async Task<IActionResult> Download(int id, string format, CancellationToken ct)
    {
        var userId = users.GetUserId(User);
        if (userId is null) return Challenge();
        var (snapshot, _) = await snapshots.GetForExportAsync(id, userId, ct);
        if (snapshot is null) return NotFound();
        var (data, error) = exports.ExportSnapshot(snapshot, format);
        if (data is null) return BadRequest(error);
        return File(data, format == "xlsx" ? "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" : "application/pdf",
            $"nguon-luc-{id}.{format}");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Publish(int id, Guid rowVersion, string? reason, CancellationToken ct, string? returnUrl = null)
    {
        var userId = users.GetUserId(User);
        if (userId is null) return Challenge();
        if (!ModelState.IsValid || rowVersion == Guid.Empty) return BadRequest("Dữ liệu công bố không hợp lệ.");
        var result = await snapshots.PublishAsync(id, rowVersion, userId, reason, ct);
        TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] =
            result.Succeeded ? "Đã công bố báo cáo nguồn lực." : result.Error;
        return RedirectToAction(nameof(Preview), new { id, returnUrl });
    }
}
