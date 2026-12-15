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
public sealed class CostController(ApplicationDbContext db, ProjectCostService costs,
    UserManager<ApplicationUser> users) : Controller
{
    private string? UserId => users.GetUserId(User);

    public async Task<IActionResult> Index(CancellationToken ct, string? keyword = null, int page = 1)
    {
        if (UserId is null) return Challenge();
        var access = await costs.AccessAsync(UserId, ct);
        if (access is null || !CanEnter(access)) return Forbid();
        var ids = await db.ProjectExpenses.AsNoTracking().Where(x => access.ProjectIds.Contains(x.ProjectId) && !x.IsDeleted)
            .OrderByDescending(x => x.ExpenseDate).ThenByDescending(x => x.Id).Select(x => x.Id).ToArrayAsync(ct);
        var visible = new List<ExpenseReadViewModel>();
        foreach (var id in ids)
        {
            var (entry, _) = await costs.GetExpenseAsync(id, UserId, ct);
            if (entry is not null) visible.Add(entry);
        }
        ViewBag.CanCreate = CanRecord(access);
        ViewBag.CanSeeBudget = access.IsManager;
        ViewBag.CanSeeMoney = access.CanSeeMoney;
        return View(PagedTableViewModel<ExpenseReadViewModel>.FromVisible(visible, keyword, page, entry =>
            [entry.ExpenseCode ?? "Legacy", entry.ProjectId.ToString(), entry.Description,
                entry.Status?.ToString() ?? "Legacy - chỉ đọc", entry.ExpenseDate.ToString("dd/MM/yyyy")]));
    }

    public async Task<IActionResult> Details(int id, CancellationToken ct, string? historyKeyword = null, int historyPage = 1)
    {
        if (UserId is null) return Challenge();
        var (entry, _) = await costs.GetExpenseAsync(id, UserId, ct);
        if (entry is null) return NotFound();
        ViewBag.History = PagedTableViewModel<ExpenseHistoryReadViewModel>.FromVisible(
            entry.History, historyKeyword, historyPage, row => [row.Action, row.ActorName, row.CreatedAt.ToString(),
                row.Reason, entry.Amount.HasValue ? row.Amount?.ToString("N2") : null],
            "historyKeyword", "historyPage", "expense-history");
        return View(entry);
    }

    public async Task<IActionResult> Create(CancellationToken ct)
    {
        if (UserId is null) return Challenge();
        var access = await costs.AccessAsync(UserId, ct);
        if (access is null || !CanRecord(access)) return Forbid();
        await LoadOptionsAsync(access, ct);
        return View("Form", new ExpenseFormViewModel { ExpenseDate = Task12Rules.LocalDate(DateTime.UtcNow) });
    }

    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        if (UserId is null) return Challenge();
        var access = await costs.AccessAsync(UserId, ct);
        var (entry, _) = await costs.GetExpenseAsync(id, UserId, ct);
        if (access is null || entry is null) return NotFound();
        if (!entry.CanEdit) return Forbid();
        await LoadOptionsAsync(access, ct);
        return View("Form", new ExpenseFormViewModel
        {
            Id = entry.Id, ProjectId = entry.ProjectId, CategoryType = entry.CategoryType!.Value,
            Discipline = entry.Discipline!.Value, Description = entry.Description, Amount = entry.Amount,
            CurrencyCode = entry.CurrencyCode, WorkItemId = entry.WorkItemId, TaskId = entry.TaskId,
            ExpenseDate = entry.ExpenseDate, CorrectionOfExpenseId = entry.CorrectionOfExpenseId,
            CorrectionDirection = entry.CorrectionDirection, RowVersion = entry.RowVersion
        });
    }

    public async Task<IActionResult> Correction(int id, CancellationToken ct)
    {
        if (UserId is null) return Challenge();
        var access = await costs.AccessAsync(UserId, ct);
        var (entry, _) = await costs.GetExpenseAsync(id, UserId, ct);
        if (access is null || entry is null) return NotFound();
        if (!entry.CanCreateCorrection || !entry.CategoryType.HasValue || !entry.Discipline.HasValue) return Forbid();
        await LoadOptionsAsync(access, ct);
        return View("Form", new ExpenseFormViewModel
        {
            ProjectId = entry.ProjectId, CategoryType = entry.CategoryType.Value, Discipline = entry.Discipline.Value,
            CurrencyCode = entry.CurrencyCode, WorkItemId = entry.WorkItemId, TaskId = entry.TaskId,
            ExpenseDate = Task12Rules.LocalDate(DateTime.UtcNow), CorrectionOfExpenseId = id,
            CorrectionDirection = CorrectionDirection.Increase
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(ExpenseFormViewModel model, CancellationToken ct)
    {
        if (UserId is null) return Challenge();
        var access = await costs.AccessAsync(UserId, ct);
        if (access is null || !CanRecord(access)) return Forbid();
        if (ModelState.IsValid)
        {
            var result = await costs.SaveExpenseAsync(model, UserId, ct);
            if (result.Succeeded)
            {
                TempData["SuccessMessage"] = "Đã lưu bản nháp chi phí.";
                return RedirectToAction(nameof(Index));
            }
            ModelState.AddModelError(string.Empty, result.Error!);
        }
        await LoadOptionsAsync(access, ct);
        return View("Form", model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Transition(int id, string operation, Task12ActionViewModel model, CancellationToken ct)
    {
        if (UserId is null) return Challenge();
        var (entry, _) = await costs.GetExpenseAsync(id, UserId, ct);
        if (entry is null) return NotFound();
        if (!ModelState.IsValid)
        {
            TempData["ErrorMessage"] = "Dữ liệu thao tác không hợp lệ.";
            return RedirectToAction(nameof(Details), new { id });
        }
        var result = await costs.TransitionExpenseAsync(id, operation, model, UserId, ct);
        TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] = result.Succeeded ? "Đã cập nhật chi phí." : result.Error!;
        return result.Succeeded && operation == "Delete" ? RedirectToAction(nameof(Index)) : RedirectToAction(nameof(Details), new { id });
    }

    private async Task LoadOptionsAsync(Task12Access access, CancellationToken ct)
    {
        var ids = access.Scope.WritableProjectIds;
        var projects = await db.Projects.AsNoTracking().Where(x => ids.Contains(x.Id)).OrderBy(x => x.ProjectCode)
            .Select(x => new { x.Id, x.ProjectCode, x.Name, x.CurrencyCode }).ToListAsync(ct);
        ViewBag.Projects = projects.Select(x => new SelectListItem($"{x.ProjectCode} - {x.Name} ({x.CurrencyCode})", x.Id.ToString())).ToList();
        ViewBag.WorkItems = await db.WorkItems.AsNoTracking().Where(x => ids.Contains(x.ProjectId) && !x.IsArchived)
            .OrderBy(x => x.WbsCode).Select(x => new SelectListItem(x.Project.ProjectCode + " - " + x.WbsCode + " " + x.Name, x.Id.ToString())).ToListAsync(ct);
        ViewBag.Tasks = await db.Tasks.AsNoTracking().Where(x => ids.Contains(x.ProjectId))
            .OrderBy(x => x.Title).Select(x => new SelectListItem(x.Project.ProjectCode + " - " + x.Title, x.Id.ToString())).ToListAsync(ct);
        ViewBag.CanSeeMoney = access.CanSeeMoney;
    }

    private static bool CanEnter(Task12Access access) => CanRecord(access);
    private static bool CanRecord(Task12Access access) => access.IsManager || access.Has(RoleNames.SiteManager) ||
        access.Has(RoleNames.SupervisingEngineer) || access.Has(RoleNames.MaterialsStaff);
}
