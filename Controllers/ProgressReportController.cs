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
    UserManager<ApplicationUser> users) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] ProgressReportFilter filter, CancellationToken ct,
        string? activeKeyword = null, int activePage = 1, string? cancelledKeyword = null, int cancelledPage = 1)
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
                ViewBag.Report = report;
                ViewBag.ActiveTasks = PagedTableViewModel<ProgressReportRow>.FromVisible(
                    report.Tasks.Where(row => row.Status != Models.TaskStatus.Cancelled), activeKeyword, activePage, row => row.SearchFields(),
                    "activeKeyword", "activePage", "active-tasks");
                ViewBag.CancelledTasks = PagedTableViewModel<ProgressReportRow>.FromVisible(
                    report.Tasks.Where(row => row.Status == Models.TaskStatus.Cancelled), cancelledKeyword, cancelledPage, row => row.SearchFields(),
                    "cancelledKeyword", "cancelledPage", "cancelled-tasks");
            }
            else ModelState.AddModelError(string.Empty, error!);
        }
        return View(filter);
    }
}
