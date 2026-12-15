using System.Security.Claims;
using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.Services;
using ConstructionProjectManagement.Services.Interfaces;
using ConstructionProjectManagement.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using Task = System.Threading.Tasks.Task;

namespace ConstructionProjectManagement.Controllers;

[Authorize]
public class MaterialsController(ApplicationDbContext db, IMaterialService materials, MaterialCategoryService categories) : Controller
{
    private string ActorId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;

    public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        try
        {
            var access = await MaterialAccess.LoadAsync(db, ActorId, context.HttpContext.RequestAborted);
            var action = context.ActionDescriptor.RouteValues["action"];
            MaterialAccess.Require(action switch
            {
                nameof(Create) or nameof(Edit) or nameof(AdjustStock) or nameof(CreateCategory) or
                    nameof(EditCategory) or nameof(ToggleCategory) => access.CanManageCatalog,
                nameof(CreateRequest) => access.CanCreateRequests,
                nameof(History) => access.CanReadHistory,
                nameof(Index) => access.CanReadCatalog,
                nameof(Approve) or nameof(Reject) => access.CanReviewAnyProject && access.CanReadRequests,
                nameof(Issue) => access.HasIssueRole && access.CanReadRequests,
                _ => access.CanReadRequests
            });
        }
        catch (UnauthorizedAccessException)
        {
            context.Result = Forbid();
            return;
        }
        var executed = await next();
        if (executed.Exception is UnauthorizedAccessException)
        {
            executed.ExceptionHandled = true;
            executed.Result = Forbid();
        }
    }

    public async Task<IActionResult> Index(CancellationToken cancellationToken,
        string? catalogKeyword = null, int catalogPage = 1, string? requestKeyword = null, int requestPage = 1)
    {
        var index = await materials.GetIndexAsync(ActorId, cancellationToken);
        if (!MaterialIndexPageViewModel.TryCreate(index, Request.Query, catalogPage, requestPage, out var model))
            return BadRequest("Bộ lọc không hợp lệ.");
        if (index.CanReadHistory)
        {
            var history = await materials.GetHistoryAsync(ActorId, cancellationToken);
            if (!MaterialHistoryPageViewModel.TryCreate(history, Request.Query, out var historyPage))
                return BadRequest("Bộ lọc hoặc trang lịch sử vật tư không hợp lệ.");
            model.History = historyPage;
        }
        return View(model);
    }

    public async Task<IActionResult> Create(CancellationToken cancellationToken)
    {
        await Options(cancellationToken);
        await Categories(cancellationToken);
        return View(new MaterialEditViewModel());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(MaterialEditViewModel model, CancellationToken cancellationToken)
    {
        if (model.Id != 0) return BadRequest("Mã vật tư không hợp lệ khi tạo mới.");
        return await SaveMaterial(model, cancellationToken);
    }

    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var model = await materials.GetMaterialAsync(id, ActorId, cancellationToken);
        if (model is not null) await Categories(cancellationToken);
        return model is null ? NotFound() : View(model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, MaterialEditViewModel model, CancellationToken cancellationToken)
    {
        if (id != model.Id) return BadRequest("Mã vật tư không khớp.");
        return await SaveMaterial(model, cancellationToken);
    }

    private async Task<IActionResult> SaveMaterial(MaterialEditViewModel model, CancellationToken ct)
    {
        if (ModelState.IsValid)
        {
            var result = await materials.SaveMaterialAsync(model, ActorId, ct);
            if (result.Succeeded)
            {
                TempData["SuccessMessage"] = "Đã lưu vật tư và lịch sử thay đổi.";
                return RedirectToAction(nameof(Index));
            }
            ModelState.AddModelError(string.Empty, result.Error!);
        }
        if (model.Id == 0) await Options(ct);
        await Categories(ct);
        return View(model.Id == 0 ? "Create" : "Edit", model);
    }

    public async Task<IActionResult> AdjustStock(int id, CancellationToken cancellationToken)
    {
        var material = await materials.GetMaterialAsync(id, ActorId, cancellationToken);
        if (material is null) return NotFound();
        await Options(cancellationToken);
        ViewBag.Material = material;
        return View(new MaterialAdjustmentViewModel { MaterialId = id, ConcurrencyStamp = material.ConcurrencyStamp! });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AdjustStock(int id, MaterialAdjustmentViewModel model, CancellationToken cancellationToken)
    {
        if (id != model.MaterialId || id <= 0) return BadRequest();
        if (ModelState.IsValid)
        {
            var result = await materials.AdjustStockAsync(model, ActorId, cancellationToken);
            if (result.Succeeded)
            {
                TempData["SuccessMessage"] = "Đã ghi giao dịch kho và lịch sử kiểm toán.";
                return RedirectToAction(nameof(Index));
            }
            ModelState.AddModelError(string.Empty, result.Error!);
        }
        var material = await materials.GetMaterialAsync(id, ActorId, cancellationToken);
        if (material is null) return NotFound();
        await Options(cancellationToken);
        ViewBag.Material = material;
        return View(model);
    }

    public async Task<IActionResult> CreateRequest(CancellationToken cancellationToken)
    {
        await Options(cancellationToken);
        return View("Request", new MaterialRequestCreateViewModel { Items = [new()] });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateRequest(MaterialRequestCreateViewModel model, CancellationToken cancellationToken) =>
        await SaveRequest(model, false, cancellationToken);

    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
    {
        var model = await materials.GetRequestAsync(id, ActorId, cancellationToken);
        if (model is null) return NotFound();
        if (!PagedTableViewModel<MaterialRequestItem>.TryFromQuery(model.Row.Request.Items, Request.Query, "item", "material-items",
                item => [item.Material.MaterialCode, item.Material.Name, item.Material.Unit,
                    item.QuantityRequested.ToString(), item.QuantityIssued.ToString()], out var items))
            return BadRequest("Trang không hợp lệ.");
        ViewData["ItemsPage"] = items;
        return View(model);
    }

    public async Task<IActionResult> EditRequest(int id, CancellationToken cancellationToken)
    {
        var details = await materials.GetRequestAsync(id, ActorId, cancellationToken);
        if (details is null) return NotFound();
        if (!details.Row.CanEdit) return Forbid();
        var request = details.Row.Request;
        await Options(cancellationToken);
        return View("Request", new MaterialRequestCreateViewModel
        {
            Id = request.Id, ProjectId = request.ProjectId, TaskId = request.TaskId,
            Notes = request.Notes, ConcurrencyStamp = request.ConcurrencyStamp,
            Items = request.Items.Select(item => new MaterialRequestLineViewModel
                { MaterialId = item.MaterialId, QuantityRequested = item.QuantityRequested }).ToList()
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> EditRequest(int id, MaterialRequestCreateViewModel model, CancellationToken cancellationToken)
    {
        if (id != model.Id) return BadRequest("Mã phiếu không khớp.");
        var details = await materials.GetRequestAsync(id, ActorId, cancellationToken);
        if (details is null) return NotFound();
        if (!details.Row.CanEdit) return Forbid();
        return await SaveRequest(model, true, cancellationToken);
    }

    private async Task<IActionResult> SaveRequest(MaterialRequestCreateViewModel model, bool editing, CancellationToken ct)
    {
        if (ModelState.IsValid)
        {
            var result = editing ? await materials.UpdateRequestAsync(model, ActorId, ct)
                : await materials.CreateRequestAsync(model, ActorId, ct);
            if (result.Succeeded)
            {
                TempData["SuccessMessage"] = editing ? "Đã cập nhật phiếu yêu cầu vật tư." : "Đã tạo phiếu yêu cầu vật tư.";
                return RedirectToAction(nameof(Index));
            }
            ModelState.AddModelError(string.Empty, result.Error!);
        }
        await Options(ct);
        return View("Request", model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Approve(int id, string concurrencyStamp, CancellationToken cancellationToken) =>
        StatusResult(await materials.SetRequestStatusAsync(id, MaterialRequestStatus.Approved,
            ActorId, concurrencyStamp, cancellationToken: cancellationToken));

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Reject(int id, string concurrencyStamp, string? rejectionReason, CancellationToken cancellationToken) =>
        StatusResult(await materials.SetRequestStatusAsync(id, MaterialRequestStatus.Rejected,
            ActorId, concurrencyStamp, rejectionReason, cancellationToken));

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Issue(int id, MaterialIssueViewModel model, CancellationToken cancellationToken)
    {
        if (await materials.GetRequestAsync(id, ActorId, cancellationToken) is null) return NotFound();
        if (!ModelState.IsValid)
        {
            TempData["ErrorMessage"] = "Thông tin bàn giao không hợp lệ. Tên người nhận tối đa 200 ký tự; ghi chú và chứng từ tối đa 500 ký tự.";
            return RedirectToAction(nameof(Details), new { id });
        }
        return StatusResult(await materials.IssueRequestAsync(id, ActorId, model, cancellationToken));
    }

    public async Task<IActionResult> History(CancellationToken cancellationToken)
    {
        var history = await materials.GetHistoryAsync(ActorId, cancellationToken);
        if (!MaterialHistoryPageViewModel.TryCreate(history, Request.Query, out var model))
            return BadRequest("Bộ lọc hoặc trang lịch sử vật tư không hợp lệ.");
        return View(model);
    }

    private IActionResult StatusResult((bool Succeeded, string? Error) result)
    {
        TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] =
            result.Succeeded ? "Đã xử lý phiếu vật tư và ghi lịch sử." : result.Error;
        return RedirectToAction(nameof(Index));
    }

    private async Task Options(CancellationToken ct) =>
        ViewBag.Options = await materials.GetOptionsAsync(ActorId, ct);

    private async Task Categories(CancellationToken ct) =>
        ViewBag.MaterialCategories = await db.MaterialCategories.AsNoTracking().Where(item => item.IsActive)
            .OrderBy(item => item.Name).Select(item => item.Name).ToListAsync(ct);

    [HttpGet]
    public IActionResult CreateCategory() => PartialView("_CreateCategoryModal", new MaterialCategoryEditViewModel());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateCategory(MaterialCategoryEditViewModel model, CancellationToken ct)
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
    public async Task<IActionResult> EditCategory(int id, MaterialCategoryEditViewModel model, CancellationToken ct)
    {
        if (id != model.Id || id <= 0) return BadRequest("Mã nhóm không hợp lệ.");
        return await SaveCategory(model, "_EditCategoryModal", ct);
    }

    private async Task<IActionResult> SaveCategory(MaterialCategoryEditViewModel model, string view, CancellationToken ct)
    {
        if (ModelState.IsValid)
        {
            var result = await categories.SaveAsync(model, ActorId, ct);
            if (result.Succeeded) return Ok();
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
}
