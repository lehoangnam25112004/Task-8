using System.Security.Claims;
using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Services;
using ConstructionProjectManagement.Services.Interfaces;
using ConstructionProjectManagement.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace ConstructionProjectManagement.Controllers;

[Authorize]
public class EquipmentController(ApplicationDbContext db, IEquipmentService equipment) : Controller
{
    private async Task<EquipmentActorContext> Actor(CancellationToken ct) =>
        await EquipmentActorContext.LoadAsync(db, User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty, ct)
        ?? throw new UnauthorizedAccessException("Bạn không có quyền truy cập thiết bị.");

    public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var executed = await next();
        if (executed.Exception is UnauthorizedAccessException)
        {
            executed.ExceptionHandled = true;
            executed.Result = Forbid();
        }
    }

    public async Task<IActionResult> Index(CancellationToken ct, string? category = null, bool ungrouped = false, string? group = null)
    {
        var model = await equipment.GetIndexAsync(await Actor(ct), ct);
        var selectedCategory = group ?? category;
        model.CategoryFilter = string.IsNullOrEmpty(selectedCategory) ? null : selectedCategory;
        model.ShowUngrouped = ungrouped;
        return View(model);
    }

    public async Task<IActionResult> Groups(CancellationToken ct)
    {
        var index = await equipment.GetIndexAsync(await Actor(ct), ct);
        return View(new EquipmentGroupsViewModel { Groups = EquipmentCategoryCatalog.Groups(index.Equipment) });
    }

    public async Task<IActionResult> Create(CancellationToken ct)
    {
        var actor = await Actor(ct);
        var index = await equipment.GetIndexAsync(actor, ct);
        if (!index.CanCreate) return Forbid();
        ViewBag.Categories = EquipmentCategoryCatalog.Options(index.Equipment);
        return View(new EquipmentEditViewModel());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(EquipmentEditViewModel model, CancellationToken ct)
    {
        if (model.Id != 0) return BadRequest();
        var actor = await Actor(ct);
        if (!(await equipment.GetIndexAsync(actor, ct)).CanCreate) return Forbid();
        return await Save(model, actor, ct);
    }

    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var actor = await Actor(ct);
        var model = await equipment.GetEditAsync(id, actor, ct);
        if (model is not null && !model.NotesOnly)
            ViewBag.Categories = EquipmentCategoryCatalog.Options(
                (await equipment.GetIndexAsync(actor, ct)).Equipment, model.Category);
        return model is null ? NotFound() : View(model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, EquipmentEditViewModel model, CancellationToken ct)
    {
        if (id != model.Id || id <= 0) return BadRequest();
        return await Save(model, await Actor(ct), ct);
    }

    private async Task<IActionResult> Save(EquipmentEditViewModel model, EquipmentActorContext actor, CancellationToken ct)
    {
        if (ModelState.IsValid)
        {
            var result = await equipment.SaveAsync(model, actor, ct);
            if (result.Forbidden) return Forbid();
            if (result.Succeeded)
            {
                TempData["SuccessMessage"] = "Đã lưu thiết bị và lịch sử thay đổi.";
                return RedirectToAction(nameof(Index));
            }
            ModelState.AddModelError(string.Empty, result.Error!);
        }
        string? currentCategory = null;
        if (model.Id != 0)
        {
            var current = await equipment.GetEditAsync(model.Id, actor, ct);
            if (current is null) return NotFound();
            model.NotesOnly = current.NotesOnly;
            currentCategory = current.Category;
        }
        if (!model.NotesOnly)
            ViewBag.Categories = EquipmentCategoryCatalog.Options(
                (await equipment.GetIndexAsync(actor, ct)).Equipment, currentCategory, model.Category);
        return View(model.Id == 0 ? "Create" : "Edit", model);
    }

    public async Task<IActionResult> Assign(CancellationToken ct)
    {
        await LoadOptions(await Actor(ct), ct);
        return View(new EquipmentAssignmentViewModel());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Assign(EquipmentAssignmentViewModel model, CancellationToken ct)
    {
        var actor = await Actor(ct);
        if (ModelState.IsValid)
        {
            var result = await equipment.AssignAsync(model, actor, ct);
            if (result.Forbidden) return Forbid();
            if (result.Succeeded)
            {
                TempData["SuccessMessage"] = "Đã bàn giao thiết bị.";
                return RedirectToAction(nameof(Index));
            }
            ModelState.AddModelError(string.Empty, result.Error!);
        }
        await LoadOptions(actor, ct);
        return View(model);
    }

    public async Task<IActionResult> Return(int id, CancellationToken ct)
    {
        var index = await equipment.GetIndexAsync(await Actor(ct), ct);
        if (!index.ReturnAssignmentIds.Contains(id)) return Forbid();
        return View(new EquipmentReturnViewModel { AssignmentId = id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Return(int id, EquipmentReturnViewModel model, CancellationToken ct)
    {
        if (id != model.AssignmentId) return BadRequest();
        var actor = await Actor(ct);
        if (!(await equipment.GetIndexAsync(actor, ct)).ReturnAssignmentIds.Contains(id)) return Forbid();
        if (ModelState.IsValid)
        {
            var result = await equipment.ReturnAsync(model, actor, ct);
            if (result.Forbidden) return Forbid();
            if (result.Succeeded)
            {
                TempData["SuccessMessage"] = "Đã thu hồi thiết bị.";
                return RedirectToAction(nameof(Index));
            }
            ModelState.AddModelError(string.Empty, result.Error!);
        }
        return View(model);
    }

    public async Task<IActionResult> Maintenance(int id, CancellationToken ct)
    {
        var actor = await Actor(ct);
        if (!(await equipment.GetIndexAsync(actor, ct)).MaintenanceEquipmentIds.Contains(id)) return Forbid();
        await LoadMaintenanceProjects(id, actor, ct);
        return View(new EquipmentMaintenanceViewModel { EquipmentId = id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Maintenance(int id, EquipmentMaintenanceViewModel model, CancellationToken ct)
    {
        if (id != model.EquipmentId) return BadRequest();
        var actor = await Actor(ct);
        if (!(await equipment.GetIndexAsync(actor, ct)).MaintenanceEquipmentIds.Contains(id)) return Forbid();
        if (ModelState.IsValid)
        {
            var result = await equipment.LogMaintenanceAsync(model, actor, ct);
            if (result.Forbidden) return Forbid();
            if (result.Succeeded)
            {
                TempData["SuccessMessage"] = "Đã ghi nhận bảo trì thiết bị.";
                return RedirectToAction(nameof(Index));
            }
            ModelState.AddModelError(string.Empty, result.Error!);
        }
        await LoadMaintenanceProjects(id, actor, ct);
        return View(model);
    }

    public async Task<IActionResult> History(int id, CancellationToken ct)
    {
        var model = await equipment.GetHistoryAsync(id, await Actor(ct), ct);
        return model is null ? NotFound() : View(model);
    }

    private async Task LoadOptions(EquipmentActorContext actor, CancellationToken ct)
    {
        var options = await equipment.GetOptionsAsync(actor, ct);
        ViewBag.Equipment = options.Equipment;
        ViewBag.Projects = options.Projects;
        ViewBag.Tasks = options.Tasks;
        ViewBag.Users = options.Users;
    }

    private async Task LoadMaintenanceProjects(int id, EquipmentActorContext actor, CancellationToken ct)
    {
        var history = await equipment.GetHistoryAsync(id, actor, ct);
        ViewBag.Projects = history?.Assignments.Select(a => a.Project).DistinctBy(p => p.Id).ToList()
            ?? [];
    }
}
