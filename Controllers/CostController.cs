using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Helpers;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.Services;
using ConstructionProjectManagement.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Task = System.Threading.Tasks.Task;

namespace ConstructionProjectManagement.Controllers;

[Authorize]
public sealed class CostController(ApplicationDbContext db, ProjectCostService costs,
    UserManager<ApplicationUser> users) : Controller
{
    private string? UserId => users.GetUserId(User);

    public async Task<IActionResult> Index(CancellationToken ct, string? keyword = null, int page = 1,
        int? projectId = null, string? status = null, string? category = null)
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
        if (!ModelState.IsValid || projectId is <= 0 || !string.IsNullOrEmpty(status) && status != "Legacy" &&
            !Enum.GetNames<ExpenseStatus>().Contains(status, StringComparer.Ordinal))
            return BadRequest("Bộ lọc chi phí không hợp lệ.");
        var projects = visible.GroupBy(entry => entry.ProjectId).OrderBy(group => group.First().DisplayProject)
            .Select(group => new TableFilterOption(group.Key.ToString(), group.First().DisplayProject)).ToList();
        if (projectId.HasValue && !projects.Any(option => option.Value == projectId.Value.ToString()))
            projects.Add(new TableFilterOption(projectId.Value.ToString(), $"Dự án #{projectId}"));
        var categories = visible.Select(entry => entry.Category).Where(value => !string.IsNullOrWhiteSpace(value))
            .Distinct(StringComparer.Ordinal).OrderBy(value => value, StringComparer.Ordinal).ToList();
        if (!string.IsNullOrEmpty(category) && !categories.Contains(category, StringComparer.Ordinal)) categories.Add(category);
        var filters = new[]
        {
            new TableFilter("projectId", "Dự án", projectId?.ToString(),
                new[] { new TableFilterOption("", "Tất cả dự án") }.Concat(projects).ToArray()),
            new TableFilter("status", "Trạng thái", status,
                new[] { new TableFilterOption("", "Tất cả trạng thái"), new TableFilterOption("Legacy", "Dữ liệu cũ - chỉ đọc") }
                    .Concat(Enum.GetValues<ExpenseStatus>().Select(value => new TableFilterOption(value.ToString(), value.DisplayName()))).ToArray()),
            new TableFilter("category", "Danh mục", category,
                new[] { new TableFilterOption("", "Tất cả danh mục") }
                    .Concat(categories.Select(value => new TableFilterOption(value, value))).ToArray())
        };
        var filtered = visible.Where(entry =>
            (!projectId.HasValue || entry.ProjectId == projectId) &&
            (string.IsNullOrEmpty(status) || (entry.Status?.ToString() ?? "Legacy") == status) &&
            (string.IsNullOrEmpty(category) || entry.Category == category));
        return View(PagedTableViewModel<ExpenseReadViewModel>.FromVisible(filtered, keyword, page, entry =>
            [entry.ExpenseCode, entry.DisplayExpenseCode, entry.ProjectId.ToString(), entry.ProjectCode, entry.ProjectName, entry.Description,
                entry.Category, entry.Status?.ToString() ?? "Legacy - chỉ đọc", entry.Status?.DisplayName(),
                entry.ExpenseDate.ToString("dd/MM/yyyy")], filters: filters));
    }

    public async Task<IActionResult> Details(int id, CancellationToken ct, string? historyKeyword = null, int historyPage = 1,
        string? historyAction = null)
    {
        if (UserId is null) return Challenge();
        var (entry, _) = await costs.GetExpenseAsync(id, UserId, ct);
        if (entry is null) return NotFound();
        var actions = entry.History.Select(row => row.Action).Distinct(StringComparer.Ordinal)
            .OrderBy(action => action, StringComparer.Ordinal).ToArray();
        if (!string.IsNullOrEmpty(historyAction) && !actions.Contains(historyAction, StringComparer.Ordinal))
            return BadRequest("Thao tác lịch sử không hợp lệ.");
        var filters = new[]
        {
            new TableFilter("historyAction", "Thao tác", historyAction,
                new[] { new TableFilterOption("", "Tất cả thao tác") }
                    .Concat(actions.Select(action => new TableFilterOption(action, Helpers.UiDisplay.Action(action)))).ToArray())
        };
        var history = string.IsNullOrEmpty(historyAction)
            ? entry.History
            : entry.History.Where(row => row.Action == historyAction);
        ViewBag.History = PagedTableViewModel<ExpenseHistoryReadViewModel>.FromVisible(
            history, historyKeyword, historyPage, row => [row.Action, Helpers.UiDisplay.Action(row.Action), row.ActorName, row.CreatedAt.ToString(),
                row.Reason, entry.Amount.HasValue ? row.Amount?.ToString("N2") : null],
            "historyKeyword", "historyPage", "expense-history", filters);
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
                var target = model.Id.HasValue ? DetailReturnUrl(model.Id.Value) : null;
                if (target is not null) return LocalRedirect(target);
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
            return ReturnAfterTransition(id, false);
        }
        var result = await costs.TransitionExpenseAsync(id, operation, model, UserId, ct);
        TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] = result.Succeeded ? "Đã cập nhật chi phí." : result.Error!;
        return ReturnAfterTransition(id, result.Succeeded && operation == "Delete");
    }

    private IActionResult ReturnAfterTransition(int id, bool deleted)
    {
        var target = DetailReturnUrl(id);
        if (target is not null)
        {
            if (!deleted) return LocalRedirect(target);
            var baseUri = new Uri($"{Request.Scheme}://{Request.Host}");
            var detail = new Uri(baseUri, target);
            var listTarget = QueryHelpers.ParseQuery(detail.Query)["returnUrl"].ToString();
            var listPath = Url.Action(nameof(Index))!;
            if (Url.IsLocalUrl(listTarget) && Uri.TryCreate(baseUri, listTarget, out var list) &&
                (string.Equals(list.AbsolutePath.TrimEnd('/'), listPath.TrimEnd('/'), StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(list.AbsolutePath.TrimEnd('/'), listPath.TrimEnd('/') + "/Index", StringComparison.OrdinalIgnoreCase)))
                return LocalRedirect(listTarget);
        }
        return deleted ? RedirectToAction(nameof(Index)) : RedirectToAction(nameof(Details), new { id });
    }

    private string? DetailReturnUrl(int id)
    {
        var target = Request.Query["returnUrl"].ToString();
        var baseUri = new Uri($"{Request.Scheme}://{Request.Host}");
        var detailPath = Url.Action(nameof(Details), new { id })!;
        return Url.IsLocalUrl(target) && Uri.TryCreate(baseUri, target, out var detail) &&
            string.Equals(detail.AbsolutePath, detailPath, StringComparison.OrdinalIgnoreCase) ? target : null;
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
