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
    public async Task<IActionResult> Index(CancellationToken ct, string? keyword = null, int page = 1)
    {
        var userId = users.GetUserId(User);
        if (userId is null) return Challenge();
        var access = await Task12Access.LoadAsync(db, userId, ct);
        if (access is null) return Forbid();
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
        ViewBag.Projects = await db.Projects.AsNoTracking().Where(x => access.Scope.WritableProjectIds.Contains(x.Id))
            .OrderBy(x => x.ProjectCode)
            .Select(x => new SelectListItem(x.ProjectCode + " - " + x.Name, x.Id.ToString())).ToListAsync(ct);
        var today = Task12Rules.LocalDate(DateTime.UtcNow);
        ViewBag.DefaultStart = new DateTime(today.Year, today.Month, 1).ToString("yyyy-MM-dd");
        ViewBag.DefaultEnd = today.ToString("yyyy-MM-dd");
        return View(PagedTableViewModel<CostSnapshotRead>.FromVisible(visible, keyword, page, entry =>
            entry.Projects.Select(x => x.ProjectCode)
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

    private IActionResult RenderSnapshot(CostSnapshotRead snapshot)
    {
        var tables = new Dictionary<int, CostSnapshotTables>();
        foreach (var project in snapshot.Projects)
        {
            if (project.Internal is not { } report) continue;
            var prefix = $"project{project.ProjectId}";
            if (!PagedTableViewModel<CostReportCategory>.TryFromQuery(report.Categories, Request.Query,
                    prefix + "Categories", prefix + "-categories",
                    row => [row.Category, row.Recorded.ToString("N2"), row.Confirmed.ToString("N2")], out var categories) ||
                !PagedTableViewModel<CostReportWorkItem>.TryFromQuery(report.WorkItems, Request.Query,
                    prefix + "WorkItems", prefix + "-work-items", row => [row.Code, row.Name,
                        row.DirectRecorded.ToString("N2"), row.SubtreeRecorded.ToString("N2"),
                        row.DirectConfirmed.ToString("N2"), row.SubtreeConfirmed.ToString("N2"), row.SubtreeBudget.ToString("N2")], out var workItems) ||
                !PagedTableViewModel<CostReportRow>.TryFromQuery(report.Expenses, Request.Query,
                    prefix + "Expenses", prefix + "-expenses", row => [row.ExpenseDate.ToString("dd/MM/yyyy"),
                        row.Category, row.Description, row.Status?.ToString() ?? "Legacy", row.Amount.ToString("N2")], out var expenses) ||
                !PagedTableViewModel<CostReportMaintenance>.TryFromQuery(report.Maintenance, Request.Query,
                    prefix + "Maintenance", prefix + "-maintenance", row => [row.EquipmentCode, row.EquipmentName,
                        row.PerformedAt.ToString("dd/MM/yyyy"), row.MaintenanceType, row.Cost.ToString("N2")], out var maintenance))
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
