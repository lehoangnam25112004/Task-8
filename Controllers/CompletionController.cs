using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.Services;
using ConstructionProjectManagement.Services.Interfaces;
using ConstructionProjectManagement.ViewModels;
using ConstructionProjectManagement.Helpers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TaskStatus = ConstructionProjectManagement.Models.TaskStatus;
using Task = System.Threading.Tasks.Task;

namespace ConstructionProjectManagement.Controllers;

[Authorize]
public class CompletionController(
    ApplicationDbContext dbContext,
    ICompletionService completionService,
    UserManager<ApplicationUser> userManager) : Controller
{
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null) return Challenge();
        var access = await Task12Access.LoadAsync(dbContext, user.Id, cancellationToken);
        if (access is null || !access.IsManager) return Forbid();
        var projectIds = access.ProjectIds;
        var openTasks = await completionService.GetOpenTasksAsync(user.Id, access.Scope.Roles, cancellationToken);
        if (openTasks is null) return Forbid();
        var expenses = access.CanSeeMoney
            ? await dbContext.ProjectExpenses.AsNoTracking().Include(e => e.Project)
                .Where(e => projectIds.Contains(e.ProjectId) && !e.IsDeleted)
                .OrderByDescending(e => e.ExpenseDate).Take(100).ToListAsync(cancellationToken)
            : [];
        var totals = access.CanSeeMoney
            ? (await dbContext.ProjectExpenses.AsNoTracking().Where(e => projectIds.Contains(e.ProjectId) &&
                !e.IsDeleted && e.Status != ExpenseStatus.Rejected).ToListAsync(cancellationToken))
                .GroupBy(e => e.CurrencyCode).Select(g => new DashboardCurrencyTotal(g.Key, g.Sum(Task12Rules.SignedAmount))).ToArray()
            : null;
        var handovers = await dbContext.ProjectHandovers.AsNoTracking().Include(h => h.Project)
            .Where(h => projectIds.Contains(h.ProjectId)).OrderByDescending(h => h.HandoverDate).Take(100).ToListAsync(cancellationToken);
        if (!PagedTableViewModel<ProjectExpense>.TryFromQuery(expenses, Request.Query, "expense", "completion-expenses",
                item => [item.Project.ProjectCode, item.ExpenseDate.ToString("dd/MM/yyyy"), item.Category,
                    item.Description, item.Amount.ToString(), item.CurrencyCode], out var expensePage) ||
            !PagedTableViewModel<ProjectHandover>.TryFromQuery(handovers, Request.Query, "handover", "completion-handovers",
                item => [item.Project.ProjectCode, item.Title, item.ReceivedByName, item.Status?.ToString()], out var handoverPage) ||
            !PagedTableViewModel<ConstructionProjectManagement.Models.Task>.TryFromQuery(openTasks, Request.Query, "task", "completion-tasks",
                item => [item.Project.ProjectCode, item.Title, item.PlannedEndDate.ToString("dd/MM/yyyy"),
                    item.Status.DisplayName()], out var taskPage))
            return BadRequest("Trang không hợp lệ.");
        ViewData["ExpensePage"] = expensePage;
        ViewData["HandoverPage"] = handoverPage;
        ViewData["TaskPage"] = taskPage;
        return View(new CompletionIndexViewModel
        {
            Projects = await dbContext.Projects.Where(p => projectIds.Contains(p.Id) && !p.IsArchived).OrderBy(p => p.ProjectCode).ToListAsync(cancellationToken),
            Expenses = expenses,
            Handovers = handovers,
            OpenTasks = openTasks,
            RecordedExpenseByCurrency = totals
        });
    }

    public IActionResult CreateExpense() => RedirectToAction("Create", "Cost");

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult CreateExpense(ExpenseCreateViewModel model) =>
        BadRequest("Biểu mẫu cũ không còn được sử dụng. Hãy mở lại trang lập chi phí TASK-12.");

    public IActionResult CreateHandover() => RedirectToAction("Create", "Handover");

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult CreateHandover(HandoverCreateViewModel model) =>
        BadRequest("Biểu mẫu cũ không còn được sử dụng. Hãy mở lại trang lập bàn giao TASK-12.");

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult ConfirmHandover(int id) =>
        BadRequest("Thao tác cũ không còn được sử dụng. Hãy mở hồ sơ bàn giao để xác nhận theo quy trình TASK-12.");

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Archive(int id, string? reason, CancellationToken cancellationToken)
    {
        var userId = userManager.GetUserId(User);
        if (userId is null) return Challenge();
        var result = await completionService.ArchiveProjectAsync(id, userId, reason, cancellationToken);
        TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] = result.Succeeded ? "Đã đóng và lưu trữ dự án." : result.Error!;
        return RedirectToAction(nameof(Index));
    }

}
