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

    public async Task<IActionResult> Index(CancellationToken ct, string? keyword = null, int page = 1,
        int? projectId = null, string? status = null)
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
        if (!ModelState.IsValid || projectId is <= 0 || !string.IsNullOrEmpty(status) &&
            !Enum.GetNames<BudgetVersionStatus>().Contains(status, StringComparer.Ordinal))
            return BadRequest("Bộ lọc dự toán không hợp lệ.");
        var projects = versions.GroupBy(entry => entry.ProjectId).OrderBy(group => group.First().DisplayProject)
            .Select(group => new TableFilterOption(group.Key.ToString(), group.First().DisplayProject)).ToList();
        if (projectId.HasValue && !projects.Any(option => option.Value == projectId.Value.ToString()))
            projects.Add(new TableFilterOption(projectId.Value.ToString(), $"Dự án #{projectId}"));
        var filters = new[]
        {
            new TableFilter("projectId", "Dự án", projectId?.ToString(),
                new[] { new TableFilterOption("", "Tất cả dự án") }.Concat(projects).ToArray()),
            new TableFilter("status", "Trạng thái", status,
                new[] { new TableFilterOption("", "Tất cả trạng thái") }
                    .Concat(Enum.GetValues<BudgetVersionStatus>().Select(value => new TableFilterOption(value.ToString(), value.DisplayName()))).ToArray())
        };
        var filtered = versions.Where(entry => (!projectId.HasValue || entry.ProjectId == projectId) &&
            (string.IsNullOrEmpty(status) || entry.Status.ToString() == status));
        return View(PagedTableViewModel<BudgetReadViewModel>.FromVisible(filtered, keyword, page, entry =>
            [entry.ProjectId.ToString(), entry.ProjectCode, entry.ProjectName, entry.VersionNo.ToString(), entry.Status.ToString(),
                entry.Status.DisplayName(), entry.EffectiveDate.ToString("dd/MM/yyyy")], filters: filters));
    }

    public async Task<IActionResult> Details(int id, CancellationToken ct, string? allocationKeyword = null, int allocationPage = 1,
        string? historyKeyword = null, int historyPage = 1, string? historyAction = null)
    {
        if (UserId is null) return Challenge();
        var (entry, _) = await costs.GetBudgetAsync(id, UserId, ct);
        if (entry is null) return NotFound();
        ViewBag.Allocations = PagedTableViewModel<BudgetAllocationReadViewModel>.FromVisible(
            entry.Allocations, allocationKeyword, allocationPage,
            row => [row.WorkItemId.ToString(), row.CategoryType.ToString(), row.Notes,
                entry.TotalBudgetAmount.HasValue ? row.AllocatedAmount?.ToString("N2") : null],
            "allocationKeyword", "allocationPage", "budget-allocations");
        var audit = await db.Set<Task12AuditLog>().AsNoTracking()
            .Where(row => row.BudgetVersionId == id && row.ProjectId == entry.ProjectId)
            .OrderByDescending(row => row.CreatedAt).ThenByDescending(row => row.Id)
            .Select(row => new BudgetHistoryReadViewModel(row.Action, row.ActorNameSnapshot, row.CreatedAt, row.Reason))
            .ToListAsync(ct);
        var actions = audit.Select(row => row.Action).Distinct(StringComparer.Ordinal).OrderBy(value => value, StringComparer.Ordinal).ToArray();
        if (!string.IsNullOrEmpty(historyAction) && !actions.Contains(historyAction, StringComparer.Ordinal))
            return BadRequest("Thao tác lịch sử không hợp lệ.");
        var filters = new[]
        {
            new TableFilter("historyAction", "Thao tác", historyAction,
                new[] { new TableFilterOption("", "Tất cả thao tác") }
                    .Concat(actions.Select(action => new TableFilterOption(action, Helpers.UiDisplay.Action(action)))).ToArray())
        };
        ViewBag.History = PagedTableViewModel<BudgetHistoryReadViewModel>.FromVisible(
            audit.Where(row => string.IsNullOrEmpty(historyAction) || row.Action == historyAction),
            historyKeyword, historyPage, row => [row.Action, Helpers.UiDisplay.Action(row.Action), row.ActorName, row.CreatedAt.ToString(), row.Reason],
            "historyKeyword", "historyPage", "budget-history", filters);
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
                var target = model.Id.HasValue ? ReturnUrl(nameof(Details), model.Id.Value) : ReturnUrl(nameof(Index));
                if (target is not null) return LocalRedirect(target);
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
        var target = ReturnUrl(nameof(Details), id);
        return target is not null ? LocalRedirect(target) : RedirectToAction(nameof(Details), new { id });
    }

    private string? ReturnUrl(string action, int? id = null)
    {
        var target = Request.Query["returnUrl"].ToString();
        var baseUri = new Uri($"{Request.Scheme}://{Request.Host}");
        var path = Url.Action(action, id.HasValue ? new { id } : null)!;
        if (!Url.IsLocalUrl(target) || !Uri.TryCreate(baseUri, target, out var uri)) return null;
        var requested = uri.AbsolutePath.TrimEnd('/');
        var expected = path.TrimEnd('/');
        return string.Equals(requested, expected, StringComparison.OrdinalIgnoreCase) ||
            action == nameof(Index) && string.Equals(requested, expected + "/Index", StringComparison.OrdinalIgnoreCase)
            ? target : null;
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
