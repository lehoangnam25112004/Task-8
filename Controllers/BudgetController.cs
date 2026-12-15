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
public sealed class BudgetController(ApplicationDbContext db, ProjectCostService costs,
    UserManager<ApplicationUser> users) : Controller
{
    private string? UserId => users.GetUserId(User);

    public async Task<IActionResult> Index(CancellationToken ct, string? keyword = null, int page = 1)
    {
        if (UserId is null) return Challenge();
        var access = await costs.AccessAsync(UserId, ct);
        if (access is null || !access.IsManager) return Forbid();
        var ids = await db.ProjectBudgetVersions.AsNoTracking().Where(x => access.ProjectIds.Contains(x.ProjectId))
            .OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id)
            .Select(x => x.Id).ToArrayAsync(ct);
        var versions = new List<BudgetReadViewModel>();
        foreach (var id in ids)
        {
            var (entry, _) = await costs.GetBudgetAsync(id, UserId, ct);
            if (entry is not null) versions.Add(entry);
        }
        ViewBag.CanPropose = access.CanProposeBudget;
        return View(PagedTableViewModel<BudgetReadViewModel>.FromVisible(versions, keyword, page, entry =>
            [entry.ProjectId.ToString(), entry.VersionNo.ToString(), entry.Status.ToString(),
                entry.EffectiveDate.ToString("dd/MM/yyyy")]));
    }

    public async Task<IActionResult> Details(int id, CancellationToken ct, string? allocationKeyword = null, int allocationPage = 1)
    {
        if (UserId is null) return Challenge();
        var (entry, _) = await costs.GetBudgetAsync(id, UserId, ct);
        if (entry is null) return NotFound();
        ViewBag.Allocations = PagedTableViewModel<BudgetAllocationReadViewModel>.FromVisible(
            entry.Allocations, allocationKeyword, allocationPage,
            row => [row.WorkItemId.ToString(), row.CategoryType.ToString(), row.Notes,
                entry.TotalBudgetAmount.HasValue ? row.AllocatedAmount?.ToString("N2") : null],
            "allocationKeyword", "allocationPage", "budget-allocations");
        return View(entry);
    }

    public async Task<IActionResult> Create(CancellationToken ct)
    {
        if (UserId is null) return Challenge();
        var access = await costs.AccessAsync(UserId, ct);
        if (access is null || !access.CanProposeBudget) return Forbid();
        await LoadOptionsAsync(access, ct);
        return View("Form", new BudgetFormViewModel { EffectiveDate = Task12Rules.LocalDate(DateTime.UtcNow) });
    }

    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        if (UserId is null) return Challenge();
        var access = await costs.AccessAsync(UserId, ct);
        var (entry, _) = await costs.GetBudgetAsync(id, UserId, ct);
        if (access is null || entry is null) return NotFound();
        if (!entry.CanEdit) return Forbid();
        await LoadOptionsAsync(access, ct);
        return View("Form", new BudgetFormViewModel
        {
            Id = entry.Id, ProjectId = entry.ProjectId, TotalBudgetAmount = entry.TotalBudgetAmount,
            CurrencyCode = entry.CurrencyCode, EffectiveDate = entry.EffectiveDate,
            ChangeReason = entry.ChangeReason, RowVersion = entry.RowVersion,
            Allocations = entry.Allocations.Select(x => new BudgetAllocationInput
            {
                WorkItemId = x.WorkItemId, CategoryType = x.CategoryType,
                AllocatedAmount = x.AllocatedAmount, Notes = x.Notes
            }).ToList()
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(BudgetFormViewModel model, CancellationToken ct)
    {
        if (UserId is null) return Challenge();
        var access = await costs.AccessAsync(UserId, ct);
        if (access is null || !access.CanProposeBudget) return Forbid();
        if (ModelState.IsValid)
        {
            var result = await costs.SaveBudgetAsync(model, UserId, ct);
            if (result.Succeeded)
            {
                TempData["SuccessMessage"] = "Đã lưu dự toán nháp.";
                return RedirectToAction(nameof(Index));
            }
            ModelState.AddModelError(string.Empty, result.Error!);
        }
        await LoadOptionsAsync(access, ct);
        return View("Form", model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Approve(int id, Task12ActionViewModel model, CancellationToken ct)
    {
        if (UserId is null) return Challenge();
        var (entry, _) = await costs.GetBudgetAsync(id, UserId, ct);
        if (entry is null) return NotFound();
        if (!ModelState.IsValid) return BadRequest("Dữ liệu phê duyệt không hợp lệ.");
        var result = await costs.ApproveBudgetAsync(id, model, UserId, ct);
        TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] = result.Succeeded
            ? "Đã phê duyệt dự toán." : result.Error!;
        return RedirectToAction(nameof(Details), new { id });
    }

    private async Task LoadOptionsAsync(Task12Access access, CancellationToken ct)
    {
        var ids = access.Scope.WritableProjectIds;
        ViewBag.Projects = await db.Projects.AsNoTracking().Where(x => ids.Contains(x.Id))
            .OrderBy(x => x.ProjectCode)
            .Select(x => new SelectListItem(x.ProjectCode + " - " + x.Name + " (" + x.CurrencyCode + ")", x.Id.ToString()))
            .ToListAsync(ct);
        ViewBag.WorkItems = await db.WorkItems.AsNoTracking().Where(x => ids.Contains(x.ProjectId) && !x.IsArchived && !x.Children.Any())
            .OrderBy(x => x.WbsCode)
            .Select(x => new SelectListItem(x.Project.ProjectCode + " - " + x.WbsCode + " " + x.Name, x.Id.ToString()))
            .ToListAsync(ct);
        ViewBag.CanSeeMoney = access.CanSeeMoney;
    }
}
