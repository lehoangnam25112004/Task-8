using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.Services;
using ConstructionProjectManagement.Services.Interfaces;
using ConstructionProjectManagement.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Task = System.Threading.Tasks.Task;

namespace ConstructionProjectManagement.Controllers;

[Authorize]
public class ProjectsController(
    IProjectService projectService,
    IWbsService wbsService,
    UserManager<ApplicationUser> userManager,
    ApplicationDbContext dbContext,
    ProjectResourceService resources) : Controller
{
    public async Task<IActionResult> Index(CancellationToken cancellationToken, string? keyword = null, int page = 1,
        ProjectStatus? status = null, string? manager = null)
    {
        if (!ModelState.IsValid || (status.HasValue && !Enum.IsDefined(status.Value)) ||
            (!string.IsNullOrEmpty(manager) && manager != "unassigned" &&
             (!manager.StartsWith("id:", StringComparison.Ordinal) || manager.Length == 3)))
            return BadRequest();

        var currentUser = await userManager.GetUserAsync(User);
        if (currentUser is null)
        {
            return Challenge();
        }

        const int pageSize = 20;
        var canViewAll = User.IsInRole("Admin") || User.IsInRole("Project Director");
        var managerId = string.IsNullOrEmpty(manager) ? null : manager == "unassigned" ? "" : manager[3..];
        var (projects, total, currentPage) = await projectService.GetVisiblePageAsync(
            currentUser.Id, canViewAll, keyword, page, pageSize, cancellationToken, status, managerId);
        var managers = await projectService.GetVisibleManagersAsync(currentUser.Id, canViewAll, cancellationToken);
        var statusOptions = new List<TableFilterOption> { new("", "Tất cả trạng thái") };
        statusOptions.AddRange(Enum.GetValues<ProjectStatus>().Select(value =>
            new TableFilterOption(value.ToString(), value.DisplayName())));
        var managerOptions = new List<TableFilterOption> { new("", "Tất cả Project Manager") };
        managerOptions.AddRange(managers.Select(option => option.Id is null
            ? new TableFilterOption("unassigned", "Chưa bổ nhiệm")
            : new TableFilterOption("id:" + option.Id, option.Name ?? option.Id)));

        return View(new ProjectListViewModel { Projects = projects,
            Pagination = new() { Page = currentPage, PageSize = pageSize, TotalCount = total, Keyword = keyword,
                SearchPlaceholder = "Tìm theo mã dự án, tên dự án, Project Manager...",
                Filters = [new("status", "Trạng thái", status?.ToString(), statusOptions),
                    new("manager", "Project Manager", manager, managerOptions)] } });
    }

    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
    {
        var currentUser = await userManager.GetUserAsync(User);
        if (currentUser is null)
        {
            return Challenge();
        }

        var project = await projectService.GetByIdAsync(
            id,
            currentUser.Id,
            User.IsInRole("Admin") || User.IsInRole("Project Director"),
            cancellationToken);

        if (project is null)
        {
            return NotFound();
        }

        ViewBag.CanManageMembers = await projectService.CanManageMembersAsync(
            id,
            currentUser.Id,
            User.IsInRole("Admin") || User.IsInRole("Project Director"),
            cancellationToken);
        var wbsAccess = await wbsService.AuthorizeProjectViewAsync(
            id, currentUser.Id, RoleNames.All.Where(User.IsInRole).ToArray(), cancellationToken);
        if (!wbsAccess.Succeeded && wbsAccess.Failure is not (WbsFailureKind.Forbidden or WbsFailureKind.NotFound))
        {
            return StatusCode(StatusCodes.Status500InternalServerError);
        }
        ViewBag.CanViewWbs = wbsAccess.Succeeded;
        var summary = await resources.GetAsync(id, User, cancellationToken);
        if (summary.HasValue)
        {
            if (!ProjectResourcePages.TryCreate(summary.Value.Materials, summary.Value.Equipment,
                    summary.Value.CanSeeQuantities, Request.Query, out var pages))
                return BadRequest("Bộ lọc vật tư hoặc thiết bị không hợp lệ.");
            ViewBag.ProjectResources = pages;
        }
        return View(project);
    }

    [Authorize(Roles = "Admin,Project Director")]
    public async Task<IActionResult> Create(CancellationToken cancellationToken)
    {
        await LoadEmployeesAsync(cancellationToken);
        return View(new ProjectEditViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Admin,Project Director")]
    public async Task<IActionResult> Create(ProjectEditViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            await LoadEmployeesAsync(cancellationToken);
            return View(model);
        }

        var currentUser = await userManager.GetUserAsync(User);
        if (currentUser is null)
        {
            return Challenge();
        }

        var result = await projectService.CreateAsync(
            ToEntity(model),
            model.ProjectManagerId,
            model.ProjectManagerChangeReason,
            cancellationToken);

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            await LoadEmployeesAsync(cancellationToken, model.ProjectManagerId);
            return View(model);
        }

        TempData["SuccessMessage"] = "Đã tạo dự án.";
        return RedirectToAction(nameof(Details), new { id = result.Project!.Id });
    }

    [Authorize(Roles = "Admin,Project Director")]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var project = await dbContext.Projects
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == id && !item.IsArchived, cancellationToken);
        if (project is null)
        {
            return NotFound();
        }

        await LoadEmployeesAsync(cancellationToken, project.ProjectManagerId);
        return View(ToViewModel(project));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Admin,Project Director")]
    public async Task<IActionResult> Edit(
        [FromRoute] int id,
        ProjectEditViewModel model,
        CancellationToken cancellationToken)
    {
        if (id != model.Id)
        {
            return BadRequest();
        }

        var projectExists = await dbContext.Projects
            .AnyAsync(project => project.Id == id && !project.IsArchived, cancellationToken);
        if (!projectExists)
        {
            return NotFound();
        }

        if (!ModelState.IsValid)
        {
            await LoadEmployeesAsync(cancellationToken, model.ProjectManagerId);
            return View(model);
        }

        var currentUser = await userManager.GetUserAsync(User);
        if (currentUser is null)
        {
            return Challenge();
        }

        var result = await projectService.UpdateAsync(
            ToEntity(model, id),
            model.ProjectManagerId,
            model.ProjectManagerChangeReason,
            cancellationToken);

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            await LoadEmployeesAsync(cancellationToken, model.ProjectManagerId);
            return View(model);
        }

        TempData["SuccessMessage"] = "Đã cập nhật dự án.";
        return RedirectToAction(nameof(Details), new { id });
    }

    private async Task LoadEmployeesAsync(
        CancellationToken cancellationToken,
        string? includeUserId = null)
    {
        ViewBag.Employees = await projectService.GetActiveEmployeesAsync(
            includeUserId,
            cancellationToken);
    }

    private static Project ToEntity(ProjectEditViewModel model, int? id = null)
    {
        return new Project
        {
            Id = id ?? 0,
            ProjectCode = model.ProjectCode,
            Name = model.Name,
            Location = model.Location,
            ClientName = model.ClientName,
            StartDate = model.StartDate,
            ExpectedEndDate = model.ExpectedEndDate,
            Budget = model.Budget,
            Status = model.Status
        };
    }

    private static ProjectEditViewModel ToViewModel(Project project)
    {
        return new ProjectEditViewModel
        {
            Id = project.Id,
            ProjectCode = project.ProjectCode,
            Name = project.Name,
            Location = project.Location,
            ClientName = project.ClientName,
            StartDate = project.StartDate,
            ExpectedEndDate = project.ExpectedEndDate,
            Budget = project.Budget,
            Status = project.Status,
            ProjectManagerId = project.ProjectManagerId,
        };
    }
}
