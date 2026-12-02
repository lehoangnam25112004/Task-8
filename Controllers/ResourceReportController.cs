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
    public async Task<IActionResult> Index([FromQuery] ResourceReportFilter filter, CancellationToken ct)
    {
        var userId = users.GetUserId(User);
        if (userId is null) return Challenge();
        var access = await Task12Access.LoadAsync(db, userId, ct);
        if (access is null || !ProgressReportService.CanViewLive(access)) return Forbid();
        ViewBag.CanExport = access.IsManager || access.Has(RoleNames.SiteManager) ||
            access.Has(RoleNames.SupervisingEngineer) || access.Has(RoleNames.MaterialsStaff);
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
