using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.Services.Interfaces;
using ConstructionProjectManagement.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ConstructionProjectManagement.Controllers;

[Authorize(Roles = "Admin,Project Director")]
public class DepartmentsController(IDepartmentService departments, ApplicationDbContext db) : HrController(db)
{
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var result = await departments.GetAllAsync(ActorId, true, cancellationToken);
        if (!result.Succeeded) return Failure(result);
        if (!PagedTableViewModel<Department>.TryFromQuery(result.Value!, Request.Query, "department", "departments",
                department => [department.Id.ToString(), department.Name, department.Description,
                    department.IsActive ? "Đang hoạt động" : "Ngừng hoạt động"], out var page))
            return BadRequest("Trang không hợp lệ.");
        return View(page);
    }

    public IActionResult Create() => View(new DepartmentFormViewModel());

    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var result = await departments.GetByIdAsync(id, ActorId, cancellationToken);
        return result.Succeeded ? View(result.Value) : result.Forbidden ? Forbid() : NotFound(result.Error);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(DepartmentFormViewModel model, CancellationToken cancellationToken)
    {
        if (model.Id.HasValue) return BadRequest("Mã phòng ban không hợp lệ khi tạo mới.");
        return await Save(model, cancellationToken);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, DepartmentFormViewModel model, CancellationToken cancellationToken)
    {
        if (id != model.Id) return BadRequest("Mã phòng ban không khớp.");
        return await Save(model, cancellationToken);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleStatus(int id, CancellationToken cancellationToken)
    {
        var result = await departments.ToggleStatusAsync(id, ActorId, cancellationToken);
        if (result.Forbidden) return Forbid();
        TempData[result.Succeeded ? "SuccessMessage" : "Error"] =
            result.Succeeded ? "Đã thay đổi trạng thái phòng ban." : result.Error;
        return RedirectToAction(nameof(Index));
    }

    private async Task<IActionResult> Save(DepartmentFormViewModel model, CancellationToken ct)
    {
        if (ModelState.IsValid)
        {
            var result = await departments.SaveAsync(model, ActorId, ct);
            if (result.Forbidden) return Forbid();
            if (result.Succeeded)
            {
                TempData["SuccessMessage"] = "Đã lưu phòng ban.";
                return RedirectToAction(nameof(Index));
            }
            ModelState.AddModelError(string.Empty, result.Error!);
        }
        return View(model.Id.HasValue ? "Edit" : "Create", model);
    }
}
