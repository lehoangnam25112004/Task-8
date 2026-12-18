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
        var projects = await dbContext.Projects.AsNoTracking().Where(p => projectIds.Contains(p.Id))
            .OrderBy(p => p.ProjectCode).Select(p => new { p.Id, p.ProjectCode, p.Name }).ToListAsync(cancellationToken);
        var options = new[] { new TableFilterOption("", "Tất cả dự án") }
            .Concat(projects.Select(p => new TableFilterOption(p.Id.ToString(), p.ProjectCode + " - " + p.Name))).ToArray();
        var projectFilters = new Dictionary<string, int?>();
        foreach (var prefix in new[] { "expense", "handover", "task" })
        {
            var value = Request.Query[prefix + "ProjectId"].ToString();
            if (!string.IsNullOrEmpty(value) && (!int.TryParse(value, out var id) || id < 1))
                return BadRequest("Bộ lọc dự án không hợp lệ.");
            projectFilters[prefix] = string.IsNullOrEmpty(value) ? null : int.Parse(value);
        }
        TableFilter Filter(string prefix) => new(prefix + "ProjectId", "Dự án",
            projectFilters[prefix]?.ToString(), options);
        if (!PagedTableViewModel<ProjectExpense>.TryFromQuery(expenses.Where(x => !projectFilters["expense"].HasValue || x.ProjectId == projectFilters["expense"]), Request.Query, "expense", "completion-costs",
                item => [item.Project.ProjectCode, item.Project.Name, item.ExpenseDate.ToString("dd/MM/yyyy"), item.Category,
                    item.Description, item.Amount.ToString(), item.CurrencyCode], out var expensePage, [Filter("expense")]) ||
            !PagedTableViewModel<ProjectHandover>.TryFromQuery(handovers.Where(x => !projectFilters["handover"].HasValue || x.ProjectId == projectFilters["handover"]), Request.Query, "handover", "completion-handovers",
                item => [item.Project.ProjectCode, item.Project.Name, item.Title, item.HandoverCode, HandoverReadViewModel.FormatHandoverCode(item.Id), item.ReceivedByName, item.Status?.ToString()], out var handoverPage, [Filter("handover")]) ||
            !PagedTableViewModel<ConstructionProjectManagement.Models.Task>.TryFromQuery(openTasks.Where(x => !projectFilters["task"].HasValue || x.ProjectId == projectFilters["task"]), Request.Query, "task", "completion-tasks",
                item => [item.Project.ProjectCode, item.Project.Name, item.Title, item.PlannedEndDate.ToString("dd/MM/yyyy"),
                    item.Status.DisplayName()], out var taskPage, [Filter("task")]))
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
        if (result.Succeeded)
        {
            var project = await dbContext.Projects.AsNoTracking().Where(p => p.Id == id)
                .Select(p => new { p.ProjectCode, p.Name }).SingleAsync(cancellationToken);
            TempData["SuccessMessage"] = $"Dự án {project.ProjectCode} - {project.Name} đã chuyển sang Hoàn thành & Lưu trữ (Chỉ đọc) và được ghi vào nhật ký kiểm toán.";
        }
        else TempData["ErrorMessage"] = result.Error!;
        return RedirectToAction(nameof(Index), null, null, "completion-handovers");
    }

}
