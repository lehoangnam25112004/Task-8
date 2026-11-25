using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.Services.Interfaces;
using ConstructionProjectManagement.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ConstructionProjectManagement.Controllers;

[Authorize(Roles = "Admin,Project Director,Project Manager")]
public class EmployeesController(
    IEmployeeService employeeService,
    ApplicationDbContext dbContext) : HrController(dbContext)
{
    public async Task<IActionResult> Index(string? keyword, int? departmentId, bool? isActive,
        int page = 1, CancellationToken cancellationToken = default)
    {
        var result = await employeeService.SearchAsync(ActorId, keyword, departmentId, isActive,
            page, cancellationToken: cancellationToken);
        return result.Succeeded ? View(result.Value) : Failure(result);
    }

    [Authorize(Roles = "Admin,Project Director")]
    public async Task<IActionResult> Create(CancellationToken cancellationToken)
    {
        if (await LoadOptionsAsync(cancellationToken) is { } denied) return denied;
        return View(new EmployeeEditViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Admin,Project Director")]
    public async Task<IActionResult> Create(
        EmployeeEditViewModel model,
        CancellationToken cancellationToken)
    {
        if (model.Id.HasValue) return BadRequest("Mã nhân viên không hợp lệ khi tạo mới.");
        if (!ModelState.IsValid)
        {
            if (await LoadOptionsAsync(cancellationToken) is { } denied) return denied;
            return View(model);
        }

        var result = await employeeService.SaveAsync(ToEntity(model), ActorId, cancellationToken);
        if (!result.Succeeded)
        {
            if (result.Forbidden) return Forbid();
            ModelState.AddModelError(string.Empty, result.Error!);
            if (await LoadOptionsAsync(cancellationToken) is { } denied) return denied;
            return View(model);
        }

        TempData["SuccessMessage"] = "Đã tạo hồ sơ nhân viên.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = "Admin,Project Director")]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var result = await employeeService.GetEditAsync(id, ActorId, cancellationToken);
        if (!result.Succeeded) return result.Forbidden ? Forbid() : NotFound(result.Error);
        if (await LoadOptionsAsync(cancellationToken, id) is { } denied) return denied;
        return View(result.Value);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Admin,Project Director")]
    public async Task<IActionResult> Edit(
        int id,
        EmployeeEditViewModel model,
        CancellationToken cancellationToken)
    {
        if (id != model.Id)
        {
            return BadRequest();
        }

        if (!ModelState.IsValid)
        {
            if (await LoadOptionsAsync(cancellationToken, id) is { } denied) return denied;
            return View(model);
        }

        var result = await employeeService.SaveAsync(ToEntity(model, id), ActorId, cancellationToken);
        if (!result.Succeeded)
        {
            if (result.Forbidden) return Forbid();
            ModelState.AddModelError(string.Empty, result.Error!);
            if (await LoadOptionsAsync(cancellationToken, id) is { } denied) return denied;
            return View(model);
        }

        TempData["SuccessMessage"] = "Đã cập nhật hồ sơ nhân viên.";
        if (result.Value!.HasWarnings) TempData["Warning"] = result.Value.ToString();
        return RedirectToAction(nameof(Index));
    }

    private async Task<IActionResult?> LoadOptionsAsync(CancellationToken cancellationToken, int? id = null)
    {
        var result = await employeeService.GetOptionsAsync(id, ActorId, cancellationToken);
        if (!result.Succeeded) return Failure(result);
        ViewBag.Options = result.Value;
        return null;
    }

    private static Employee ToEntity(EmployeeEditViewModel model, int? id = null)
    {
        return new Employee
        {
            Id = id ?? 0,
            EmployeeCode = model.EmployeeCode,
            UserId = model.UserId,
            DepartmentId = model.DepartmentId,
            Position = model.Position,
            Phone = model.Phone,
            HireDate = model.HireDate,
            IsActive = model.IsActive
        };
    }

}
