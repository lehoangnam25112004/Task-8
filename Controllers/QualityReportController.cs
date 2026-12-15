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
    UserManager<ApplicationUser> users) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] QualityReportFilter filter, CancellationToken ct,
        string? incidentKeyword = null, int incidentPage = 1, string? rfiKeyword = null, int rfiPage = 1)
    {
        var userId = users.GetUserId(User);
        if (userId is null) return Challenge();
        var access = await Task12Access.LoadAsync(db, userId, ct);
        if (access is null || !ProgressReportService.CanViewLive(access)) return Forbid();
        ViewBag.Projects = await db.Projects.AsNoTracking().Where(x => access.ProjectIds.Contains(x.Id))
            .OrderBy(x => x.ProjectCode)
            .Select(x => new SelectListItem(x.ProjectCode + " - " + x.Name, x.Id.ToString())).ToListAsync(ct);
        if (filter.ProjectId == 0 && filter.StartDate == default && filter.EndDate == default)
        {
            var today = Task12Rules.LocalDate(DateTime.UtcNow);
            filter.StartDate = new DateTime(today.Year, today.Month, 1);
            filter.EndDate = today;
            ModelState.Clear();
            return View(filter);
        }
        if (!access.CanViewProject(filter.ProjectId)) return NotFound();
        if (ModelState.IsValid)
        {
            var (report, error) = await reports.GetAsync(filter, userId, ct);
            if (report is not null)
            {
                var histories = new Dictionary<int, PagedTableViewModel<QualityInspectionRow>>();
                foreach (var group in report.Inspections)
                {
                    if (!PagedTableViewModel<QualityInspectionRow>.TryFromQuery(group.History, Request.Query,
                        $"inspection{group.TaskId}", $"inspection-{group.TaskId}",
                        row => [row.RequestedAtUtc.AddHours(7).ToString("dd/MM/yyyy HH:mm"), row.Result.ToString()], out var history))
                        return BadRequest("Trang lịch sử nghiệm thu không hợp lệ.");
                    histories[group.TaskId] = history;
                }
                ViewBag.Report = report;
                ViewBag.Histories = histories;
                ViewBag.IncidentsPage = PagedTableViewModel<QualityIncidentRow>.FromVisible(
                    report.Incidents, incidentKeyword, incidentPage,
                    row => [row.OccurredAtUtc.AddHours(7).ToString("dd/MM/yyyy HH:mm"), row.Title, row.Status.ToString()],
                    "incidentKeyword", "incidentPage", "report-incidents");
                ViewBag.RfisPage = PagedTableViewModel<QualityRfiRow>.FromVisible(
                    report.Rfis, rfiKeyword, rfiPage,
                    row => [row.CreatedAtUtc.AddHours(7).ToString("dd/MM/yyyy HH:mm"), row.Subject, row.Status.ToString()],
                    "rfiKeyword", "rfiPage", "report-rfis");
            }
            else ModelState.AddModelError(string.Empty, error!);
        }
        return View(filter);
    }
}
