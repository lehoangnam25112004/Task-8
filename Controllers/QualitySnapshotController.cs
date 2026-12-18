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
public sealed class QualitySnapshotController(ApplicationDbContext db, QualitySnapshotService snapshots,
    QualitySnapshotExportService exports, UserManager<ApplicationUser> users) : Controller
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
        var ids = await db.ReportSnapshots.AsNoTracking().Where(x => x.ReportType == ProjectReportType.Quality.ToString())
            .OrderByDescending(x => x.GeneratedAt).ThenByDescending(x => x.Id).Select(x => x.Id).ToArrayAsync(ct);
        var visible = new List<QualitySnapshotRead>();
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
        return View(PagedTableViewModel<QualitySnapshotRead>.FromVisible(filtered, keyword, page, entry =>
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

    private async Task<IActionResult> RenderSnapshot(QualitySnapshotRead snapshot, CancellationToken ct)
    {
        ViewBag.ProjectNames = (await ReportSnapshotUi.ProjectsAsync(db, snapshot.Projects.Select(x => x.ProjectId), ct))
            .ToDictionary(project => project.Id, project => project.Name);
        var names = (IReadOnlyDictionary<int, string>)ViewBag.ProjectNames;
        var incidents = snapshot.Projects.SelectMany(project => project.Report.Incidents.Select(row =>
            new SnapshotProjectRow<QualityIncidentRow>(project.ProjectId, project.Report.ProjectCode, names.GetValueOrDefault(project.ProjectId), row))).ToArray();
        var rfis = snapshot.Projects.SelectMany(project => project.Report.Rfis.Select(row =>
            new SnapshotProjectRow<QualityRfiRow>(project.ProjectId, project.Report.ProjectCode, names.GetValueOrDefault(project.ProjectId), row))).ToArray();
        var inspections = snapshot.Projects.SelectMany(project => project.Report.Inspections.SelectMany(group =>
            group.History.Select(row => new QualitySnapshotInspectionRow(group, row))
                .DefaultIfEmpty(new QualitySnapshotInspectionRow(group, null))
                .Select(row => new SnapshotProjectRow<QualitySnapshotInspectionRow>(project.ProjectId, project.Report.ProjectCode,
                    names.GetValueOrDefault(project.ProjectId), row)))).ToArray();
        var incidentFilters = new[] {
            ReportSnapshotUi.ProjectFilter(Request.Query, "snapshotIncidentsProject", incidents),
            LiveReportTableFilters.FromRows(Request.Query, "snapshotIncidentsStatus", "Trạng thái", incidents,
                row => row.Data.Status.ToString(), row => row.Data.Status.DisplayName())
        };
        var rfiFilters = new[] {
            ReportSnapshotUi.ProjectFilter(Request.Query, "snapshotRfisProject", rfis),
            LiveReportTableFilters.FromRows(Request.Query, "snapshotRfisStatus", "Trạng thái", rfis,
                row => row.Data.Status.ToString(), row => row.Data.Status.DisplayName())
        };
        var inspectionFilters = new[] {
            ReportSnapshotUi.ProjectFilter(Request.Query, "snapshotInspectionsProject", inspections),
            LiveReportTableFilters.FromRows(Request.Query, "snapshotInspectionsResult", "Kết quả", inspections,
                row => row.Data.History?.Result.ToString(), row => row.Data.History?.Result.DisplayName() ?? "")
        };
        if (!PagedTableViewModel<SnapshotProjectRow<QualityIncidentRow>>.TryFromQuery(
                incidents.Where(row => LiveReportTableFilters.Matches(incidentFilters[0], row.ProjectId.ToString()) &&
                    LiveReportTableFilters.Matches(incidentFilters[1], row.Data.Status.ToString())),
                Request.Query, "snapshotIncidents", "snapshot-incidents",
                row => [row.ProjectCode, row.ProjectName, row.Data.Title, row.Data.Status.ToString(),
                    row.Data.Status.DisplayName(), row.Data.OccurredAtUtc.AddHours(7).ToString("dd/MM/yyyy HH:mm")],
                out var incidentPage, incidentFilters) ||
            !PagedTableViewModel<SnapshotProjectRow<QualityRfiRow>>.TryFromQuery(
                rfis.Where(row => LiveReportTableFilters.Matches(rfiFilters[0], row.ProjectId.ToString()) &&
                    LiveReportTableFilters.Matches(rfiFilters[1], row.Data.Status.ToString())),
                Request.Query, "snapshotRfis", "snapshot-rfis",
                row => [row.ProjectCode, row.ProjectName, row.Data.Subject, row.Data.Status.ToString(),
                    row.Data.Status.DisplayName(), row.Data.CreatedAtUtc.AddHours(7).ToString("dd/MM/yyyy HH:mm")],
                out var rfiPage, rfiFilters) ||
            !PagedTableViewModel<SnapshotProjectRow<QualitySnapshotInspectionRow>>.TryFromQuery(
                inspections.Where(row => LiveReportTableFilters.Matches(inspectionFilters[0], row.ProjectId.ToString()) &&
                    LiveReportTableFilters.Matches(inspectionFilters[1], row.Data.History?.Result.ToString())),
                Request.Query, "snapshotInspections", "snapshot-inspections",
                row => [row.ProjectCode, row.ProjectName, row.Data.Group.TaskTitle,
                    row.Data.History?.Result.ToString(), row.Data.History?.Result.DisplayName(),
                    row.Data.History?.RequestedAtUtc.AddHours(7).ToString("dd/MM/yyyy HH:mm")],
                out var inspectionPage, inspectionFilters))
            return BadRequest("Trang báo cáo chất lượng không hợp lệ.");
        ViewBag.IncidentsPage = incidentPage;
        ViewBag.RfisPage = rfiPage;
        ViewBag.InspectionsPage = inspectionPage;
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
            $"chat-luong-{id}.{format}");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Publish(int id, Guid rowVersion, string? reason, CancellationToken ct, string? returnUrl = null)
    {
        var userId = users.GetUserId(User);
        if (userId is null) return Challenge();
        if (!ModelState.IsValid || rowVersion == Guid.Empty) return BadRequest("Dữ liệu công bố không hợp lệ.");
        var result = await snapshots.PublishAsync(id, rowVersion, userId, reason, ct);
        TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] =
            result.Succeeded ? "Đã công bố báo cáo chất lượng." : result.Error;
        return RedirectToAction(nameof(Preview), new { id, returnUrl });
    }
}
