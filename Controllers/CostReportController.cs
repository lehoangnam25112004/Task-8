using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Helpers;
using ConstructionProjectManagement.Services;
using ConstructionProjectManagement.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using ConstructionProjectManagement.Models;
using Task = System.Threading.Tasks.Task;

namespace ConstructionProjectManagement.Controllers;

[Authorize]
public sealed class CostReportController(ApplicationDbContext db, CostReportService reports,
    MaintenanceReportExportService exports, UserManager<ApplicationUser> users) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] CostReportFilter filter, CancellationToken ct)
    {
        var userId = users.GetUserId(User);
        if (userId is null) return Challenge();
        var access = await Task12Access.LoadAsync(db, userId, ct);
        if (access is null || !access.CanSeeMoney) return Forbid();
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
            if (report is not null) ViewBag.Report = report;
            else ModelState.AddModelError(string.Empty, error!);
        }
        return View(filter);
    }

    [HttpGet]
    public async Task<IActionResult> DownloadMaintenance([FromQuery] CostReportFilter filter, string format,
        CancellationToken ct)
    {
        var userId = users.GetUserId(User);
        if (userId is null) return Challenge();
        if (!ModelState.IsValid) return BadRequest("Dữ liệu xuất báo cáo không hợp lệ.");
        var (report, error) = await reports.GetAsync(filter, userId, ct);
        if (report is null)
        {
            var access = await Task12Access.LoadAsync(db, userId, ct);
            return access is null || !access.CanSeeMoney || !access.CanViewProject(filter.ProjectId)
                ? NotFound() : BadRequest(error);
        }
        var (data, exportError) = exports.Export(report, format);
        if (data is null) return BadRequest(exportError);
        return File(data, format == "xlsx" ? "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" : "application/pdf",
            $"bao-tri-{filter.ProjectId}.{format}");
    }
}
