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
public sealed class ProgressSnapshotController(ApplicationDbContext db, ProgressSnapshotService snapshots,
    ProgressSnapshotExportService exports,
    UserManager<ApplicationUser> users) : Controller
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
        var ids = await db.ReportSnapshots.AsNoTracking().Where(x => x.ReportType == ProjectReportType.Progress.ToString())
            .OrderByDescending(x => x.GeneratedAt).ThenByDescending(x => x.Id).Select(x => x.Id).ToArrayAsync(ct);
        var visible = new List<ProgressSnapshotRead>();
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
        var filtered = visible.Where(entry => (!filterProjectId.HasValue || entry.Payload.Projects.Any(x => x.ProjectId == filterProjectId)) &&
            ReportSnapshotUi.Matches(entry.StartUtc, entry.EndUtc, filterStartDate, filterEndDate));
        return View(PagedTableViewModel<ProgressSnapshotRead>.FromVisible(filtered, keyword, page, entry =>
            entry.Payload.Projects.SelectMany(x => new[] { x.Report.ProjectCode, names.GetValueOrDefault(x.ProjectId) })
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
        if (snapshot is null) return NotFound();
        ViewBag.ProjectNames = (await ReportSnapshotUi.ProjectsAsync(db, snapshot.Payload.Projects.Select(x => x.ProjectId), ct))
            .ToDictionary(project => project.Id, project => project.Name);
        var names = (IReadOnlyDictionary<int, string>)ViewBag.ProjectNames;
        var pages = new Dictionary<bool, PagedTableViewModel<ProgressSnapshotTableRow>>();
        foreach (var cancelled in new[] { false, true })
        {
            var prefix = cancelled ? "snapshotCancelled" : "snapshotActive";
            var rows = snapshot.Payload.Projects.SelectMany(project => project.Report.Tasks
                .Where(row => (row.Status == Models.TaskStatus.Cancelled) == cancelled)
                .Select(row => new ProgressSnapshotTableRow(project.ProjectId, project.Report.ProjectCode,
                    names.GetValueOrDefault(project.ProjectId), row))).ToArray();
            var filters = new[] {
                LiveReportTableFilters.FromRows(Request.Query, prefix + "Project", "Dự án", rows,
                    row => row.ProjectId.ToString(), row => $"{row.ProjectCode} - {row.ProjectName}"),
                LiveReportTableFilters.Wbs(Request.Query, prefix + "Wbs", rows.Select(row => row.Task.WbsCode)),
                LiveReportTableFilters.FromRows(Request.Query, prefix + "Status", "Trạng thái", rows,
                    row => row.Task.Status.ToString(), row => row.Task.Status.DisplayName())
            };
            if (!int.TryParse(Request.Query[prefix + "Page"].FirstOrDefault() ?? "1", out var page) || page < 1)
                return BadRequest("Trang báo cáo tiến độ không hợp lệ.");
            pages[cancelled] = PagedTableViewModel<ProgressSnapshotTableRow>.FromVisible(
                rows.Where(row => LiveReportTableFilters.Matches(filters[0], row.ProjectId.ToString()) &&
                    LiveReportTableFilters.MatchesWbs(filters[1], row.Task.WbsCode) &&
                    LiveReportTableFilters.Matches(filters[2], row.Task.Status.ToString())),
                Request.Query[prefix + "Keyword"].ToString(), page,
                row => row.Task.SearchFields().Concat([row.ProjectCode, row.ProjectName]),
                prefix + "Keyword", prefix + "Page", cancelled ? "snapshot-cancelled" : "snapshot-active", filters);
        }
        ViewBag.TaskPages = pages;
        return View(snapshot);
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
            $"tien-do-{id}.{format}");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Publish(int id, Guid rowVersion, string? reason, CancellationToken ct, string? returnUrl = null)
    {
        var userId = users.GetUserId(User);
        if (userId is null) return Challenge();
        if (!ModelState.IsValid || rowVersion == Guid.Empty) return BadRequest("Dữ liệu công bố không hợp lệ.");
        var result = await snapshots.PublishAsync(id, rowVersion, userId, reason, ct);
        TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] =
            result.Succeeded ? "Đã công bố báo cáo tiến độ." : result.Error;
        return RedirectToAction(nameof(Details), new { id, returnUrl });
    }
}
