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
        var result = await teams.GetProjectsForUserAsync(ActorId, keyword, projectId, isActive, page, cancellationToken);
        return result.Succeeded ? View(result.Value) : Failure(result);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int? projectId, bool mobile = false, string? keyword = null,
        bool? isActive = null, int page = 1, string? returnUrl = null, CancellationToken cancellationToken = default)
    {
        if (projectId is <= 0 || mobile == projectId.HasValue || page < 1)
            return BadRequest("Phạm vi hoặc trang đội thi công không hợp lệ.");
        var result = await teams.GetProjectTeamsForUserAsync(ActorId, projectId, keyword, isActive, page, cancellationToken);
        if (!result.Succeeded) return result.Forbidden ? Forbid() : NotFound(result.Error);
        ViewBag.BackUrl = SafeReturnUrl(returnUrl);
        return View(result.Value);
    }

    [Authorize(Roles = "Admin,Project Director,Project Manager")]
    public async Task<IActionResult> Create(CancellationToken cancellationToken, int? projectId = null, string? returnUrl = null) =>
        await Form(null, projectId, returnUrl, cancellationToken);

    [Authorize(Roles = "Admin,Project Director,Project Manager")]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken, string? returnUrl = null) =>
        await Form(id, null, returnUrl, cancellationToken);

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Admin,Project Director,Project Manager")]
    public async Task<IActionResult> Create(TeamEditViewModel model, CancellationToken cancellationToken, string? returnUrl = null)
    {
        if (model.Id.HasValue) return BadRequest("Mã đội không hợp lệ khi tạo mới.");
        return await Save(model, returnUrl, cancellationToken);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Admin,Project Director,Project Manager")]
    public async Task<IActionResult> Edit(int id, TeamEditViewModel model, CancellationToken cancellationToken, string? returnUrl = null)
    {
        if (id != model.Id) return BadRequest("Mã đội không khớp.");
        return await Save(model, returnUrl, cancellationToken);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Admin,Project Director,Project Manager")]
    public async Task<IActionResult> AddMember(TeamMemberAddViewModel model, CancellationToken cancellationToken, string? returnUrl = null)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Dữ liệu thành viên không hợp lệ. Vui lòng chọn nhân viên và kiểm tra vai trò trong đội.";
            return LocalRedirect(SafeReturnUrl(returnUrl));
        }
        var result = await teams.AddMemberAsync(model, ActorId, cancellationToken);
        if (result.Forbidden) return Forbid();
        TempData[result.Succeeded ? "SuccessMessage" : "Error"] =
            result.Succeeded ? "Đã thêm thành viên vào đội." : result.Error;
        return LocalRedirect(SafeReturnUrl(returnUrl));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Admin,Project Director,Project Manager")]
    public async Task<IActionResult> RemoveMember(int teamMemberId, CancellationToken cancellationToken, string? returnUrl = null)
    {
        var result = await teams.RemoveMemberAsync(teamMemberId, ActorId, cancellationToken);
        if (result.Forbidden) return Forbid();
        TempData[result.Succeeded ? "SuccessMessage" : "Error"] =
            result.Succeeded ? "Đã kết thúc tư cách thành viên. Vui lòng kiểm tra lại đội trưởng nếu cần." : result.Error;
        return LocalRedirect(SafeReturnUrl(returnUrl));
    }

    private async Task<IActionResult> Form(int? id, int? projectId, string? returnUrl, CancellationToken ct)
    {
        var result = await teams.GetFormAsync(id, ActorId, ct);
        if (!result.Succeeded) return result.Forbidden ? Forbid() : NotFound(result.Error);
        if (!id.HasValue && projectId.HasValue)
        {
            if (!result.Value!.Projects.Any(project => project.Id == projectId)) return Forbid();
            result.Value.Form.ProjectId = projectId;
        }
        ViewBag.FormData = result.Value;
        ViewBag.BackUrl = SafeReturnUrl(returnUrl);
        return View(id.HasValue ? "Edit" : "Create", result.Value!.Form);
    }

    private async Task<IActionResult> Save(TeamEditViewModel model, string? returnUrl, CancellationToken ct)
    {
        if (ModelState.IsValid)
        {
            var result = await teams.SaveTeamAsync(model, ActorId, ct);
            if (result.Forbidden) return Forbid();
            if (result.Succeeded)
            {
                TempData["SuccessMessage"] = "Đã lưu đội thi công.";
                return LocalRedirect(SafeReturnUrl(returnUrl));
            }
            ModelState.AddModelError(string.Empty, result.Error!);
        }
        var data = await teams.GetFormAsync(model.Id, ActorId, ct);
        if (!data.Succeeded) return Failure(data);
        ViewBag.FormData = data.Value;
        ViewBag.BackUrl = SafeReturnUrl(returnUrl);
        return View(model.Id.HasValue ? "Edit" : "Create", model);
    }

    private string SafeReturnUrl(string? returnUrl) =>
        Url.IsLocalUrl(returnUrl) ? returnUrl! : Url.Action(nameof(Index))!;
}
