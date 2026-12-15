using System.Security.Claims;
using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Services;
using ConstructionProjectManagement.Services.Interfaces;
using ConstructionProjectManagement.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace ConstructionProjectManagement.Controllers;

[Authorize]
public class EquipmentController(ApplicationDbContext db, IEquipmentService equipment, EquipmentCategoryService categories) : Controller
{
    private string ActorId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
    private async Task<EquipmentActorContext> Actor(CancellationToken ct) =>
        await EquipmentActorContext.LoadAsync(db, ActorId, ct)
        ?? throw new UnauthorizedAccessException("Bạn không có quyền truy cập thiết bị.");

    public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var returnUrl = context.HttpContext.Request.Query["returnUrl"].ToString();
        if (!string.IsNullOrEmpty(returnUrl) && !Url.IsLocalUrl(returnUrl))
        {
            context.Result = BadRequest("Đường dẫn quay lại không hợp lệ.");
            return;
        }
        var executed = await next();
        if (executed.Exception is UnauthorizedAccessException)
        {
            executed.ExceptionHandled = true;
            executed.Result = Forbid();
        }
    }

    public async Task<IActionResult> Index(CancellationToken ct, string? category = null, bool ungrouped = false, string? group = null,
        string? equipmentKeyword = null, int equipmentPage = 1, string? assignmentKeyword = null, int assignmentPage = 1)
    {
        var model = await equipment.GetIndexAsync(await Actor(ct), ct);
        var selectedCategory = group ?? category;
        if (Request.Query.TryGetValue("equipmentGroup", out var selected))
        {
            var value = selected.ToString();
            if (value == "") { selectedCategory = null; ungrouped = false; }
            else if (value == "u:") { selectedCategory = null; ungrouped = true; }
            else if (value.StartsWith("n:", StringComparison.Ordinal) && value.Length > 2)
            {
                selectedCategory = value[2..];
                ungrouped = false;
            }
            else return BadRequest("Nhóm thiết bị không hợp lệ.");
        }
        model.CategoryFilter = string.IsNullOrEmpty(selectedCategory) ? null : selectedCategory;
        model.ShowUngrouped = ungrouped;
        model.CategoryOptions = (await VisibleCategories(model, ct)).Where(item => item.IsActive)
            .Select(item => item.Name).ToArray();
        if (!EquipmentIndexPageViewModel.TryCreate(model, Request.Query, equipmentPage, assignmentPage, out var page))
            return BadRequest("Bộ lọc thiết bị không hợp lệ.");
        return View(page);
    }

    public async Task<IActionResult> Groups(CancellationToken ct)
    {
        var index = await equipment.GetIndexAsync(await Actor(ct), ct);
        var catalog = await VisibleCategories(index, ct);
        ViewBag.Access = index;
        ViewBag.Categories = catalog.ToDictionary(item => item.NormalizedName);
        var catalogNames = catalog.Select(item => item.NormalizedName).ToHashSet();
        var groups = EquipmentCategoryCatalog.Groups(index.Equipment).Where(group =>
            group.Name is null || !EquipmentCategoryCatalog.IsStandard(group.Name) ||
            catalogNames.Contains(MaterialCategoryService.Normalize(group.Name)) ||
            index.Equipment.Any(item => item.Category == group.Name)).ToList();
        foreach (var category in catalog)
            if (!groups.Any(group => string.Equals(group.Name, category.Name, StringComparison.Ordinal)))
                groups.Add(new EquipmentCategoryGroup(category.Name, 0));
        if (!PagedTableViewModel<EquipmentCategoryGroup>.TryFromQuery(
                groups, Request.Query, "group", "equipment-groups",
                group => [group.Name ?? "Chưa phân nhóm", group.Count.ToString()], out var page))
            return BadRequest("Trang không hợp lệ.");
        return View(page);
    }

    private async Task<List<Models.EquipmentCategory>> VisibleCategories(EquipmentIndexViewModel index, CancellationToken ct)
    {
        var catalog = await db.EquipmentCategories.AsNoTracking().ToListAsync(ct);
        if (!index.CanManageCatalog)
        {
            var visible = index.Equipment.Where(item => !string.IsNullOrWhiteSpace(item.Category))
                .Select(item => MaterialCategoryService.Normalize(item.Category!)).ToHashSet();
            catalog = catalog.Where(item => EquipmentCategoryCatalog.IsStandard(item.Name) ||
                visible.Contains(item.NormalizedName)).ToList();
        }
        return catalog;
    }

    public async Task<IActionResult> Create(CancellationToken ct)
    {
        var actor = await Actor(ct);
        var index = await equipment.GetIndexAsync(actor, ct);
        if (!index.CanCreate) return Forbid();
        ViewBag.Categories = await CategoryOptions(index.Equipment, ct);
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
            ViewBag.Categories = await CategoryOptions((await equipment.GetIndexAsync(actor, ct)).Equipment, ct, model.Category);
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
                return ReturnToIndex();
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
            ViewBag.Categories = await CategoryOptions(
                (await equipment.GetIndexAsync(actor, ct)).Equipment, ct, currentCategory, model.Category);
        return View(model.Id == 0 ? "Create" : "Edit", model);
    }

    private async Task<IReadOnlyList<string>> CategoryOptions(IEnumerable<Models.Equipment> items, CancellationToken ct,
        params string?[] currentValues)
    {
        var catalog = await db.EquipmentCategories.AsNoTracking().ToListAsync(ct);
        var inactive = catalog.Where(item => !item.IsActive).Select(item => item.NormalizedName).ToHashSet();
        return items.Select(item => item.Category).Where(name => !string.IsNullOrWhiteSpace(name))
            .Select(name => name!).Where(name => !inactive.Contains(MaterialCategoryService.Normalize(name)))
            .Concat(catalog.Where(item => item.IsActive).Select(item => item.Name))
            .Concat(currentValues.Where(value => !string.IsNullOrWhiteSpace(value)).Select(value => value!))
            .Distinct(StringComparer.Ordinal).ToList();
    }

    [HttpGet]
    public async Task<IActionResult> CreateCategory(CancellationToken ct)
    {
        if (!(await equipment.GetIndexAsync(await Actor(ct), ct)).CanManageCatalog) return Forbid();
        return PartialView("_CreateCategoryModal", new EquipmentCategoryEditViewModel());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateCategory(EquipmentCategoryEditViewModel model, CancellationToken ct)
    {
        if (model.Id != 0) return BadRequest("Mã nhóm không hợp lệ.");
        return await SaveCategory(model, "_CreateCategoryModal", ct);
    }

    [HttpGet]
    public async Task<IActionResult> EditCategory(int id, CancellationToken ct)
    {
        var model = await categories.GetAsync(id, ActorId, ct);
        return model is null ? NotFound() : PartialView("_EditCategoryModal", model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> EditCategory(int id, EquipmentCategoryEditViewModel model, CancellationToken ct)
    {
        if (id != model.Id || id <= 0) return BadRequest("Mã nhóm không hợp lệ.");
        return await SaveCategory(model, "_EditCategoryModal", ct);
    }

    private async Task<IActionResult> SaveCategory(EquipmentCategoryEditViewModel model, string view, CancellationToken ct)
    {
        if (!(await equipment.GetIndexAsync(await Actor(ct), ct)).CanManageCatalog) return Forbid();
        if (ModelState.IsValid)
        {
            var result = await categories.SaveAsync(model, ActorId, ct);
            if (result.Succeeded) return Ok(new { name = model.Name });
            ModelState.AddModelError(string.Empty, result.Error!);
        }
        Response.StatusCode = StatusCodes.Status400BadRequest;
        return PartialView(view, model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleCategory(int id, string concurrencyStamp, CancellationToken ct)
    {
        var result = await categories.ToggleAsync(id, concurrencyStamp, ActorId, ct);
        return result.Succeeded ? Ok() : BadRequest(result.Error);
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
                return ReturnToIndex();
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
                return ReturnToIndex();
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
                return ReturnToIndex();
            }
            ModelState.AddModelError(string.Empty, result.Error!);
        }
        await LoadMaintenanceProjects(id, actor, ct);
        return View(model);
    }

    public async Task<IActionResult> History(int id, CancellationToken ct)
    {
        var model = await equipment.GetHistoryAsync(id, await Actor(ct), ct);
        if (model is null) return NotFound();
        if (!EquipmentHistoryPageViewModel.TryCreate(model, Request.Query, out var page))
            return BadRequest("Bộ lọc hoặc trang lịch sử thiết bị không hợp lệ.");
        return View(page);
    }

    private IActionResult ReturnToIndex()
    {
        var returnUrl = Request.Query["returnUrl"].ToString();
        return string.IsNullOrEmpty(returnUrl) ? RedirectToAction(nameof(Index)) : LocalRedirect(returnUrl);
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
