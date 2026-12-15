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
    public async Task<IActionResult> Index(CancellationToken ct, string? keyword = null, int page = 1)
    {
        var userId = users.GetUserId(User);
        if (userId is null) return Challenge();
        var access = await Task12Access.LoadAsync(db, userId, ct);
        if (access is null) return Forbid();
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
        ViewBag.Projects = await db.Projects.AsNoTracking().Where(x => access.Scope.WritableProjectIds.Contains(x.Id))
            .OrderBy(x => x.ProjectCode)
            .Select(x => new SelectListItem(x.ProjectCode + " - " + x.Name, x.Id.ToString())).ToListAsync(ct);
        var today = Task12Rules.LocalDate(DateTime.UtcNow);
        ViewBag.DefaultStart = new DateTime(today.Year, today.Month, 1).ToString("yyyy-MM-dd");
        ViewBag.DefaultEnd = today.ToString("yyyy-MM-dd");
        return View(PagedTableViewModel<ResourceSnapshotRead>.FromVisible(visible, keyword, page, entry =>
            entry.Projects.Select(x => x.Report.ProjectCode)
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

    private IActionResult RenderSnapshot(ResourceSnapshotRead snapshot)
    {
        var tables = new Dictionary<int, ResourceSnapshotTables>();
        foreach (var project in snapshot.Projects)
        {
            var prefix = $"project{project.ProjectId}";
            if (!PagedTableViewModel<ResourceQuantityTotal>.TryFromQuery(project.Report.Totals, Request.Query,
                    prefix + "Totals", prefix + "-totals",
                    row => [row.Source, row.Name, row.Unit, row.Quantity.ToString()], out var totals) ||
                !PagedTableViewModel<ResourceQuantityRow>.TryFromQuery(project.Report.Rows, Request.Query,
                    prefix + "Rows", prefix + "-rows",
                    row => [row.Date.ToString("dd/MM/yyyy"), row.Source, row.Name, row.Unit, row.Quantity.ToString()], out var rows) ||
                !PagedTableViewModel<ResourceEquipmentAssignmentRow>.TryFromQuery(project.Report.EquipmentAssignments, Request.Query,
                    prefix + "Equipment", prefix + "-equipment",
                    row => [row.Equipment, row.HandedOverAtUtc.AddHours(7).ToString("dd/MM/yyyy HH:mm"),
                        row.ReturnedAtUtc?.AddHours(7).ToString("dd/MM/yyyy HH:mm")], out var equipment))
                return BadRequest("Trang báo cáo nguồn lực không hợp lệ.");
            tables.Add(project.ProjectId, new ResourceSnapshotTables(totals, rows, equipment));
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
        var (data, error) = exports.ExportSnapshot(snapshot, format);
        if (data is null) return BadRequest(error);
        return File(data, format == "xlsx" ? "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" : "application/pdf",
            $"nguon-luc-{id}.{format}");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Publish(int id, Guid rowVersion, string? reason, CancellationToken ct)
    {
        var userId = users.GetUserId(User);
        if (userId is null) return Challenge();
        if (!ModelState.IsValid || rowVersion == Guid.Empty) return BadRequest("Dữ liệu công bố không hợp lệ.");
        var result = await snapshots.PublishAsync(id, rowVersion, userId, reason, ct);
        TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] =
            result.Succeeded ? "Đã công bố báo cáo nguồn lực." : result.Error;
        return RedirectToAction(nameof(Preview), new { id });
    }
}
