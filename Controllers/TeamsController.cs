using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Services.Interfaces;
using ConstructionProjectManagement.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ConstructionProjectManagement.Controllers;

[Authorize(Roles = "Admin,Project Director,Project Manager,Site Manager,Supervising Engineer,Worker")]
public class TeamsController(ITeamService teams, ApplicationDbContext db) : HrController(db)
{
    public async Task<IActionResult> Index(string? keyword, int? projectId, bool? isActive,
        int page = 1, CancellationToken cancellationToken = default)
    {
        var result = await teams.GetTeamsForUserAsync(ActorId, keyword, projectId, isActive, page, cancellationToken);
        return result.Succeeded ? View(result.Value) : Failure(result);
    }

    [Authorize(Roles = "Admin,Project Director,Project Manager")]
    public async Task<IActionResult> Create(CancellationToken cancellationToken) =>
        await Form(null, cancellationToken);

    [Authorize(Roles = "Admin,Project Director,Project Manager")]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken) =>
        await Form(id, cancellationToken);

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Admin,Project Director,Project Manager")]
    public async Task<IActionResult> Create(TeamEditViewModel model, CancellationToken cancellationToken)
    {
        if (model.Id.HasValue) return BadRequest("Mã đội không hợp lệ khi tạo mới.");
        return await Save(model, cancellationToken);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Admin,Project Director,Project Manager")]
    public async Task<IActionResult> Edit(int id, TeamEditViewModel model, CancellationToken cancellationToken)
    {
        if (id != model.Id) return BadRequest("Mã đội không khớp.");
        return await Save(model, cancellationToken);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Admin,Project Director,Project Manager")]
    public async Task<IActionResult> AddMember(TeamMemberAddViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Dữ liệu thành viên không hợp lệ. Vui lòng chọn nhân viên và kiểm tra vai trò trong đội.";
            return RedirectToAction(nameof(Index));
        }
        var result = await teams.AddMemberAsync(model, ActorId, cancellationToken);
        if (result.Forbidden) return Forbid();
        TempData[result.Succeeded ? "SuccessMessage" : "Error"] =
            result.Succeeded ? "Đã thêm thành viên vào đội." : result.Error;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Admin,Project Director,Project Manager")]
    public async Task<IActionResult> RemoveMember(int teamMemberId, CancellationToken cancellationToken)
    {
        var result = await teams.RemoveMemberAsync(teamMemberId, ActorId, cancellationToken);
        if (result.Forbidden) return Forbid();
        TempData[result.Succeeded ? "SuccessMessage" : "Error"] =
            result.Succeeded ? "Đã kết thúc tư cách thành viên. Vui lòng kiểm tra lại đội trưởng nếu cần." : result.Error;
        return RedirectToAction(nameof(Index));
    }

    private async Task<IActionResult> Form(int? id, CancellationToken ct)
    {
        var result = await teams.GetFormAsync(id, ActorId, ct);
        if (!result.Succeeded) return result.Forbidden ? Forbid() : NotFound(result.Error);
        ViewBag.FormData = result.Value;
        return View(id.HasValue ? "Edit" : "Create", result.Value!.Form);
    }

    private async Task<IActionResult> Save(TeamEditViewModel model, CancellationToken ct)
    {
        if (ModelState.IsValid)
        {
            var result = await teams.SaveTeamAsync(model, ActorId, ct);
            if (result.Forbidden) return Forbid();
            if (result.Succeeded)
            {
                TempData["SuccessMessage"] = "Đã lưu đội thi công.";
                return RedirectToAction(nameof(Index));
            }
            ModelState.AddModelError(string.Empty, result.Error!);
        }
        var data = await teams.GetFormAsync(model.Id, ActorId, ct);
        if (!data.Succeeded) return Failure(data);
        ViewBag.FormData = data.Value;
        return View(model.Id.HasValue ? "Edit" : "Create", model);
    }
}
