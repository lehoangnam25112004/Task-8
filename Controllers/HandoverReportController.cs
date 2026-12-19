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
public sealed class HandoverReportController(ApplicationDbContext db, HandoverReportService reports,
    HandoverReportExportService exports, UserManager<ApplicationUser> users) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] HandoverReportFilter filter, CancellationToken ct,
        string? keyword = null, int page = 1)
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
        var today = Task12Rules.LocalDate(DateTime.UtcNow);
        if (!Request.Query.ContainsKey(nameof(filter.StartDate))) filter.StartDate = new DateTime(today.Year, today.Month, 1);
        if (!Request.Query.ContainsKey(nameof(filter.EndDate))) filter.EndDate = today;
        var projectQuery = Request.Query[nameof(filter.ProjectId)].ToString();
        if (filter.ProjectId == 0 && (string.IsNullOrEmpty(projectQuery) || projectQuery == "0"))
            ModelState.Remove(nameof(filter.ProjectId));
        if (filter.ProjectId != 0 && !access.CanViewProject(filter.ProjectId)) return NotFound();
        if (ModelState.IsValid)
        {
            var (report, error) = filter.ProjectId == 0
                ? await reports.GetAllAsync(filter.StartDate, filter.EndDate, userId, ct)
                : await reports.GetAsync(filter, userId, ct);
            if (report is not null)
            {
                ViewBag.Report = report;
                ViewBag.Handovers = PagedTableViewModel<HandoverReadViewModel>.FromVisible(
                    report.Handovers, keyword, page, entry =>
                        [entry.Title, entry.HandoverCode, entry.DisplayHandoverCode, entry.ProjectCode, entry.ProjectName, entry.HandoverDate.ToString("dd/MM/yyyy"), entry.HandoverType.ToString(),
                            entry.Status?.ToString() ?? (entry.IsConfirmed ? "Legacy (đã xác nhận)" : "Legacy (chưa xác nhận)"),
                            entry.HandoverType.DisplayName(), entry.Status?.DisplayName(),
                            entry.IsLegacy ? entry.IsConfirmed ? "Dữ liệu cũ (đã xác nhận)" : "Dữ liệu cũ (chưa xác nhận)" : null]);
            }
            else ModelState.AddModelError(string.Empty, error!);
        }
        return View(filter);
    }

    [HttpGet]
    public async Task<IActionResult> Download([FromQuery] HandoverReportFilter filter, string format, CancellationToken ct)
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
            $"ban-giao-{filter.ProjectId}.{format}");
    }
}
