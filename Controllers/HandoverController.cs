using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Helpers;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.Services;
using ConstructionProjectManagement.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Task = System.Threading.Tasks.Task;

namespace ConstructionProjectManagement.Controllers;

[Authorize]
public sealed class HandoverController(ApplicationDbContext db, ProjectHandoverService service,
    UserManager<ApplicationUser> users) : Controller
{
    private string? UserId => users.GetUserId(User);

    public async Task<IActionResult> Index(CancellationToken ct, string? keyword = null, int page = 1,
        int? projectId = null, HandoverType? handoverType = null, string? handoverStatus = null)
    {
        if (UserId is null) return Challenge();
        var access = await Task12Access.LoadAsync(db, UserId, ct);
        if (access is null) return Forbid();
        var ids = await db.ProjectHandovers.AsNoTracking().Where(x => access.ProjectIds.Contains(x.ProjectId))
            .OrderByDescending(x => x.HandoverDate).ThenByDescending(x => x.Id).Select(x => x.Id).ToArrayAsync(ct);
        var entries = new List<HandoverReadViewModel>();
        foreach (var id in ids)
        {
            var (entry, _) = await service.GetAsync(id, UserId, ct);
            if (entry is not null) entries.Add(entry);
        }
        if (!ModelState.IsValid || (handoverType.HasValue && !Enum.IsDefined(handoverType.Value)) ||
            (!string.IsNullOrEmpty(handoverStatus) && handoverStatus != "Legacy" &&
             !Enum.GetNames<HandoverStatus>().Contains(handoverStatus, StringComparer.Ordinal)))
            return BadRequest("Bộ lọc bàn giao không hợp lệ.");
        var projects = await db.Projects.AsNoTracking().Where(x => access.ProjectIds.Contains(x.Id))
            .OrderBy(x => x.ProjectCode).Select(x => new { x.Id, x.ProjectCode, x.Name }).ToListAsync(ct);
        var projectNames = projects.ToDictionary(x => x.Id, x => x.ProjectCode + " - " + x.Name);
        ViewBag.ProjectNames = projectNames;
        var filters = new TableFilter[]
        {
            new("projectId", "Dự án", projectId?.ToString(),
                new[] { new TableFilterOption("", "Tất cả dự án") }.Concat(projects.Select(x => new TableFilterOption(x.Id.ToString(), projectNames[x.Id]))).ToArray()),
            new("handoverType", "Loại bàn giao", handoverType?.ToString(),
                new[] { new TableFilterOption("", "Tất cả loại bàn giao"),
                    new TableFilterOption(nameof(HandoverType.InternalHandover), "Bàn giao nội bộ"),
                    new TableFilterOption(nameof(HandoverType.ClientHandover), "Bàn giao khách hàng") }),
            new("handoverStatus", "Trạng thái", handoverStatus,
                new[] { new TableFilterOption("", "Tất cả trạng thái"), new TableFilterOption("Legacy", "Dữ liệu cũ - chỉ đọc") }
                    .Concat(Enum.GetValues<HandoverStatus>().Select(x => new TableFilterOption(x.ToString(), x.DisplayName()))).ToArray())
        };
        ViewBag.CanCreate = access.CanCreateHandover(HandoverType.InternalHandover) ||
            access.CanCreateHandover(HandoverType.ClientHandover);
        ViewBag.CanManageTemplates = access.IsAdmin || access.Has(RoleNames.ProjectDirector);
        var visible = entries.Where(entry => (!projectId.HasValue || entry.ProjectId == projectId) &&
            (!handoverType.HasValue || entry.HandoverType == handoverType) &&
            (string.IsNullOrEmpty(handoverStatus) || (entry.Status?.ToString() ?? "Legacy") == handoverStatus));
        return View(PagedTableViewModel<HandoverReadViewModel>.FromVisible(visible, keyword, page, entry =>
            [entry.HandoverCode, entry.DisplayHandoverCode, projectNames[entry.ProjectId], entry.Title,
                entry.HandoverType.ToString(), entry.HandoverType.DisplayName(),
                entry.Status?.ToString() ?? "Legacy - chỉ đọc", entry.Status?.DisplayName(),
                entry.IsLegacy ? "Dữ liệu cũ - chỉ đọc" : null], filters: filters));
    }

    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        if (UserId is null) return Challenge();
        var (entry, _) = await service.GetDetailsAsync(id, UserId, ct);
        return entry is null ? NotFound() : View(entry);
    }

    public async Task<IActionResult> Create(CancellationToken ct)
    {
        if (UserId is null) return Challenge();
        var access = await Task12Access.LoadAsync(db, UserId, ct);
        if (access is null || !access.CanCreateHandover(HandoverType.InternalHandover)) return Forbid();
        await LoadOptionsAsync(access, ct);
        return View("Form", new HandoverFormViewModel
        {
            HandoverDate = Task12Rules.LocalDate(DateTime.UtcNow), Items = [new HandoverItemInput()]
        });
    }

    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        if (UserId is null) return Challenge();
        var access = await Task12Access.LoadAsync(db, UserId, ct);
        var (entry, _) = await service.GetAsync(id, UserId, ct);
        if (access is null || entry is null) return NotFound();
        if (!entry.CanEdit) return Forbid();
        await LoadOptionsAsync(access, ct);
        return View("Form", FormFor(entry));
    }

    public async Task<IActionResult> Supplement(int id, CancellationToken ct)
    {
        if (UserId is null) return Challenge();
        var access = await Task12Access.LoadAsync(db, UserId, ct);
        var (entry, _) = await service.GetAsync(id, UserId, ct);
        if (access is null || entry is null) return NotFound();
        if (!entry.CanSupplement) return Forbid();
        await LoadOptionsAsync(access, ct);
        var form = FormFor(entry);
        form.Id = null;
        form.SupplementOfHandoverId = entry.Id;
        form.HandoverDate = Task12Rules.LocalDate(DateTime.UtcNow);
        return View("Form", form);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(HandoverFormViewModel model, CancellationToken ct)
    {
        if (UserId is null) return Challenge();
        var access = await Task12Access.LoadAsync(db, UserId, ct);
        if (access is null || !access.CanCreateHandover(model.HandoverType)) return Forbid();
        if (ModelState.IsValid)
        {
            var result = await service.SaveAsync(model, UserId, ct);
            if (result.Succeeded)
            {
                TempData["SuccessMessage"] = "Đã lưu bản nháp bàn giao.";
                var sourceId = model.Id ?? model.SupplementOfHandoverId;
                var target = HandoverReturnUrl.Resolve(Url, Request, sourceId);
                if (target is not null) return LocalRedirect(target);
                return RedirectToAction(nameof(Index));
            }
            ModelState.AddModelError(string.Empty, result.Error!);
        }
        if (model.Items.Count == 0) model.Items.Add(new HandoverItemInput());
        await LoadOptionsAsync(access, ct);
        return View("Form", model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Transition(int id, string operation, Task12ActionViewModel model, CancellationToken ct)
    {
        if (UserId is null) return Challenge();
        var (entry, _) = await service.GetAsync(id, UserId, ct);
        if (entry is null) return NotFound();
        if (!ModelState.IsValid) return BadRequest("Dữ liệu thao tác không hợp lệ.");
        var result = await service.TransitionAsync(id, operation, model, UserId, ct);
        SetMessage(result, "Đã cập nhật bàn giao.");
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Check(int id, List<ChecklistInput> items, Task12ActionViewModel model, CancellationToken ct)
    {
        if (UserId is null) return Challenge();
        var (entry, _) = await service.GetAsync(id, UserId, ct);
        if (entry is null) return NotFound();
        if (!ModelState.IsValid) return BadRequest("Dữ liệu danh sách kiểm tra không hợp lệ.");
        SetMessage(await service.CheckAsync(id, items, model, UserId, ct), "Đã kiểm tra danh sách kiểm tra.");
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> LinkDocument(int id, int versionId, string role, Task12ActionViewModel model, CancellationToken ct)
    {
        if (UserId is null) return Challenge();
        var (entry, _) = await service.GetAsync(id, UserId, ct);
        if (entry is null) return NotFound();
        if (!ModelState.IsValid) return BadRequest("Dữ liệu hồ sơ không hợp lệ.");
        SetMessage(await service.LinkDocumentAsync(id, versionId, role, model, UserId, ct), "Đã liên kết hồ sơ.");
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> LinkInspection(int id, int inspectionId, Task12ActionViewModel model, CancellationToken ct)
    {
        if (UserId is null) return Challenge();
        var (entry, _) = await service.GetAsync(id, UserId, ct);
        if (entry is null) return NotFound();
        if (!ModelState.IsValid) return BadRequest("Dữ liệu nghiệm thu không hợp lệ.");
        SetMessage(await service.LinkInspectionAsync(id, inspectionId, model, UserId, ct), "Đã liên kết nghiệm thu.");
        return RedirectToAction(nameof(Details), new { id });
    }

    public async Task<IActionResult> Template(CancellationToken ct)
    {
        if (UserId is null) return Challenge();
        var access = await Task12Access.LoadAsync(db, UserId, ct);
        if (access is null || !(access.IsAdmin || access.Has(RoleNames.ProjectDirector))) return Forbid();
        await LoadOptionsAsync(access, ct);
        return View(new TemplateFormViewModel());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> PublishTemplate(TemplateFormViewModel model, CancellationToken ct)
    {
        if (UserId is null) return Challenge();
        var access = await Task12Access.LoadAsync(db, UserId, ct);
        if (access is null || !(access.IsAdmin || access.Has(RoleNames.ProjectDirector))) return Forbid();
        if (Enum.IsDefined(model.HandoverType))
            model.Items = ProjectHandoverService.DefaultChecklist(model.HandoverType);
        if (ModelState.IsValid)
        {
            var result = await service.PublishTemplateAsync(model, UserId, ct);
            if (result.Succeeded)
            {
                TempData["SuccessMessage"] = "Đã phát hành phiên bản danh sách kiểm tra chuẩn.";
                var target = HandoverReturnUrl.Resolve(Url, Request, null);
                if (target is not null) return LocalRedirect(target);
                return RedirectToAction(nameof(Index));
            }
            ModelState.AddModelError(string.Empty, result.Error!);
        }
        await LoadOptionsAsync(access, ct);
        return View("Template", model);
    }

    private async Task LoadOptionsAsync(Task12Access access, CancellationToken ct)
    {
        var ids = access.Scope.WritableProjectIds;
        ViewBag.Projects = await db.Projects.AsNoTracking().Where(x => ids.Contains(x.Id)).OrderBy(x => x.ProjectCode)
            .Select(x => new SelectListItem(x.ProjectCode + " - " + x.Name, x.Id.ToString())).ToListAsync(ct);
        ViewBag.WorkItems = await db.WorkItems.AsNoTracking().Where(x => ids.Contains(x.ProjectId) && !x.IsArchived)
            .OrderBy(x => x.WbsCode).Select(x => new SelectListItem(x.Project.ProjectCode + " - " + x.WbsCode + " " + x.Name, x.Id.ToString())).ToListAsync(ct);
        ViewBag.Tasks = await db.Tasks.AsNoTracking().Where(x => ids.Contains(x.ProjectId))
            .OrderBy(x => x.Title).Select(x => new SelectListItem(x.Project.ProjectCode + " - " + x.Title, x.Id.ToString())).ToListAsync(ct);
        ViewBag.Receivers = await db.Users.AsNoTracking().Where(x => x.IsActive &&
            (db.ProjectMembers.Any(m => ids.Contains(m.ProjectId) && m.UserId == x.Id && m.IsActive) ||
             db.Projects.Any(p => ids.Contains(p.Id) && p.ProjectManagerId == x.Id)))
            .OrderBy(x => x.UserName).Select(x => new SelectListItem(x.FullName ?? x.UserName ?? x.Id, x.Id)).ToListAsync(ct);
    }

    private static HandoverFormViewModel FormFor(HandoverReadViewModel entry) => new()
    {
        Id = entry.Id, ProjectId = entry.ProjectId, HandoverType = entry.HandoverType, WorkItemId = entry.WorkItemId,
        Title = entry.Title, Notes = entry.Notes, ReceivedByName = entry.ReceivedByName,
        AssignedReceiverId = entry.AssignedReceiverId, HandoverDate = entry.HandoverDate,
        SupplementOfHandoverId = entry.SupplementOfHandoverId, RowVersion = entry.RowVersion,
        Items = entry.Items.Count == 0 ? [new HandoverItemInput()] : entry.Items
    };

    private void SetMessage((bool Succeeded, string? Error) result, string success) =>
        TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] = result.Succeeded ? success : result.Error!;

}
