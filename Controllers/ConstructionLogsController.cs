using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.Services.Interfaces;
using ConstructionProjectManagement.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Task = System.Threading.Tasks.Task;

namespace ConstructionProjectManagement.Controllers;

[Authorize(Roles = "Admin,Project Director,Project Manager,Site Manager,Supervising Engineer,Worker,Materials Staff,Client Representative")]
public class ConstructionLogsController(
    ApplicationDbContext dbContext,
    IConstructionLogService logService,
    IConstructionLogAccessService accessService) : Controller
{
    public async Task<IActionResult> Index(
        ConstructionLogFilterViewModel filter, CancellationToken cancellationToken)
    {
        if (!await accessService.IsActiveUserAsync(User, cancellationToken))
            return Forbid();
        var model = await logService.GetPagedLogsAsync(User, filter, cancellationToken);
        return View(model);
    }

    public async Task<IActionResult> Create(CancellationToken cancellationToken)
    {
        if (!await CanCreateAnyAsync(cancellationToken))
            return Forbid();
        var projectIds = await accessService.GetAccessibleProjectIdsAsync(User, cancellationToken);
        var writableProjects = await dbContext.Projects.AsNoTracking()
            .Where(project => projectIds.Contains(project.Id) && !project.IsArchived &&
                project.Status != ProjectStatus.Completed && project.Status != ProjectStatus.Cancelled)
            .OrderBy(project => project.ProjectCode)
            .ToListAsync(cancellationToken);
        var firstProjectId = -1;
        foreach (var project in writableProjects)
            if (await accessService.CanCreateLogAsync(User, project.Id, cancellationToken))
            {
                firstProjectId = project.Id;
                break;
            }
        var model = new ConstructionLogEditViewModel
        {
            LogDate = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).Date,
            ProjectId = firstProjectId
        };
        await LoadFormOptionsAsync(model.ProjectId, cancellationToken);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        ConstructionLogEditViewModel model, CancellationToken cancellationToken)
    {
        if (!await accessService.IsActiveUserAsync(User, cancellationToken))
            return Forbid();
        if (!ModelState.IsValid)
        {
            await LoadFormOptionsAsync(model.ProjectId, cancellationToken);
            return View(model);
        }
        var result = await logService.SaveDraftAsync(User, model, cancellationToken);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            await LoadFormOptionsAsync(model.ProjectId, cancellationToken);
            return View(model);
        }
        if (result.Warning is not null)
            TempData["WarningMessage"] = result.Warning;
        TempData["SuccessMessage"] = "Đã lưu bản nháp nhật ký thi công.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var log = await logService.GetLogDetailsAsync(User, id, cancellationToken);
        if (log is null)
            return NotFound();
        if (!await accessService.CanEditLogAsync(User, log, cancellationToken))
            return Forbid();

        var model = ToEditViewModel(log);
        await LoadFormOptionsAsync(log.ProjectId, cancellationToken);
        ViewBag.ExistingAttachments = log.Attachments;
        ViewBag.ExistingLegacyAttachment = string.IsNullOrWhiteSpace(log.AttachmentStorageName)
            ? null : log.AttachmentFileName ?? "Minh chứng cũ";
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(
        int id, ConstructionLogEditViewModel model, CancellationToken cancellationToken)
    {
        if (id != model.Id)
            return BadRequest();
        if (!await accessService.IsActiveUserAsync(User, cancellationToken))
            return Forbid();
        var roles = await accessService.GetRolesAsync(User, cancellationToken);
        if (roles.Contains(RoleNames.MaterialsStaff) &&
            !roles.Overlaps([RoleNames.ProjectManager, RoleNames.SiteManager, RoleNames.SupervisingEngineer]))
        {
            ModelState.Remove(nameof(model.Weather));
            ModelState.Remove(nameof(model.WorkPerformed));
        }
        else if (model.Id > 0 && roles.Contains(RoleNames.Worker) &&
            !roles.Overlaps([RoleNames.ProjectManager, RoleNames.SiteManager,
                RoleNames.SupervisingEngineer, RoleNames.MaterialsStaff]))
        {
            ModelState.Remove(nameof(model.Weather));
        }
        if (!ModelState.IsValid)
        {
            await LoadFormOptionsAsync(model.ProjectId, cancellationToken);
            await LoadExistingAttachmentsAsync(id, cancellationToken);
            return View(model);
        }
        var result = await logService.SaveDraftAsync(User, model, cancellationToken);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            await LoadFormOptionsAsync(model.ProjectId, cancellationToken);
            await LoadExistingAttachmentsAsync(id, cancellationToken);
            return View(model);
        }
        if (result.Warning is not null)
            TempData["WarningMessage"] = result.Warning;
        TempData["SuccessMessage"] = "Đã cập nhật nhật ký thi công.";
        return RedirectToAction(nameof(Details), new { id });
    }

    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
    {
        var log = await logService.GetLogDetailsAsync(User, id, cancellationToken);
        if (log is null)
            return NotFound();

        var roles = await accessService.GetRolesAsync(User, cancellationToken);
        var client = roles.Contains(RoleNames.ClientRepresentative);
        var canReview = await accessService.CanReviewOrConfirmAsync(User, log, cancellationToken);
        var canConfirm = !client && canReview &&
            roles.Overlaps([RoleNames.ProjectDirector, RoleNames.ProjectManager, RoleNames.SupervisingEngineer]) &&
            log.CreatedById != GetUserId();
        var canPrint = client
            ? log.Status == ConstructionLogStatus.Locked
            : roles.Overlaps([RoleNames.Admin, RoleNames.ProjectDirector, RoleNames.ProjectManager,
                RoleNames.SiteManager, RoleNames.SupervisingEngineer]);
        if (!ConstructionLogDetailsTables.TryCreate(log, Request.Query, out var tables))
            return BadRequest("Tham số tìm kiếm hoặc trang không hợp lệ.");
        return View(new ConstructionLogDetailsViewModel
        {
            Log = log,
            Tables = tables,
            CanEdit = await accessService.CanEditLogAsync(User, log, cancellationToken),
            CanSubmit = await accessService.CanSubmitLogAsync(User, log, cancellationToken),
            CanRequestRevision = canReview && (client ||
                roles.Overlaps([RoleNames.ProjectDirector, RoleNames.ProjectManager, RoleNames.SupervisingEngineer])),
            CanConfirm = canConfirm,
            CanApproveLock = await accessService.CanApproveAndLockAsync(User, log, cancellationToken) &&
                log.CreatedById != GetUserId(),
            CanReopen = await accessService.CanReopenAsync(User, log, cancellationToken),
            CanPrint = canPrint,
            IsClientRepresentative = client
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Workflow(
        int id, LogWorkflowAction action, string? reason, CancellationToken cancellationToken)
    {
        if (!await accessService.IsActiveUserAsync(User, cancellationToken))
            return Forbid();
        var result = await logService.TransitionStatusAsync(User, id, action, reason, cancellationToken);
        if (!result.Succeeded)
        {
            TempData["ErrorMessage"] = result.Error;
            return RedirectToAction(nameof(Details), new { id });
        }
        TempData["SuccessMessage"] = "Đã cập nhật trạng thái nhật ký.";
        return RedirectToAction(nameof(Details), new { id });
    }

    public async Task<IActionResult> Attachment(
        int id, int? attachmentId, bool download = false, CancellationToken cancellationToken = default)
    {
        var file = await logService.GetAttachmentFileAsync(
            User, id, attachmentId, download, cancellationToken);
        if (file is null)
            return NotFound();
        return download
            ? PhysicalFile(file.Path, file.ContentType, file.FileName, enableRangeProcessing: true)
            : PhysicalFile(file.Path, file.ContentType, enableRangeProcessing: true);
    }

    private async Task<bool> CanCreateAnyAsync(CancellationToken cancellationToken)
    {
        if (!await accessService.IsActiveUserAsync(User, cancellationToken))
            return false;
        var projectIds = await accessService.GetAccessibleProjectIdsAsync(User, cancellationToken);
        foreach (var projectId in projectIds)
            if (await accessService.CanCreateLogAsync(User, projectId, cancellationToken))
                return true;
        return false;
    }

    private async Task LoadFormOptionsAsync(int? projectId, CancellationToken cancellationToken)
    {
        var accessibleProjectIds = await accessService.GetAccessibleProjectIdsAsync(User, cancellationToken);
        var writableProjectIds = await dbContext.Projects.AsNoTracking()
            .Where(project => accessibleProjectIds.Contains(project.Id) && !project.IsArchived &&
                project.Status != ProjectStatus.Completed && project.Status != ProjectStatus.Cancelled)
            .Select(project => project.Id)
            .ToListAsync(cancellationToken);
        ViewBag.Projects = await dbContext.Projects.AsNoTracking()
            .Where(project => writableProjectIds.Contains(project.Id))
            .OrderBy(project => project.ProjectCode)
            .ToListAsync(cancellationToken);
        ViewBag.TaskOptions = await dbContext.Tasks.AsNoTracking()
            .Where(item => writableProjectIds.Contains(item.ProjectId))
            .OrderBy(item => item.Title)
            .Select(item => new ConstructionLogSelectOption(item.Id, item.Title, null, item.ProjectId))
            .ToListAsync(cancellationToken);
        ViewBag.WorkItemOptions = await dbContext.WorkItems.AsNoTracking()
            .Where(item => writableProjectIds.Contains(item.ProjectId) && !item.IsArchived)
            .OrderBy(item => item.WbsCode)
            .Select(item => new ConstructionLogSelectOption(
                item.Id, item.WbsCode + " - " + item.Name, null, item.ProjectId))
            .ToListAsync(cancellationToken);
        ViewBag.TeamOptions = await dbContext.ConstructionTeams.AsNoTracking()
            .Where(item => item.ProjectId.HasValue && writableProjectIds.Contains(item.ProjectId.Value) && item.IsActive)
            .OrderBy(item => item.Name)
            .Select(item => new ConstructionLogSelectOption(item.Id, item.Name, null, item.ProjectId!.Value))
            .ToListAsync(cancellationToken);
        var memberEmployees = await dbContext.ProjectMembers.AsNoTracking()
            .Where(member => writableProjectIds.Contains(member.ProjectId) && member.IsActive &&
                member.EmployeeId.HasValue && member.Employee!.IsActive)
            .Select(member => new ConstructionLogSelectOption(
                member.EmployeeId!.Value,
                member.Employee!.User.FullName ?? member.Employee.EmployeeCode,
                null,
                member.ProjectId))
            .ToListAsync(cancellationToken);
        var teamEmployees = await dbContext.TeamMembers.AsNoTracking()
            .Where(member => member.IsActive && !member.LeftAt.HasValue && member.Employee.IsActive &&
                member.Team.ProjectId.HasValue && writableProjectIds.Contains(member.Team.ProjectId.Value))
            .Select(member => new ConstructionLogSelectOption(
                member.EmployeeId,
                member.Employee.User.FullName ?? member.Employee.EmployeeCode,
                null,
                member.Team.ProjectId!.Value))
            .ToListAsync(cancellationToken);
        ViewBag.EmployeeOptions = memberEmployees.Concat(teamEmployees).Distinct().ToList();
        ViewBag.EquipmentOptions = await dbContext.EquipmentAssignments.AsNoTracking()
            .Where(item => writableProjectIds.Contains(item.ProjectId))
            .OrderBy(item => item.Equipment.EquipmentCode)
            .Select(item => new ConstructionLogEquipmentOption(
                item.EquipmentId, item.ProjectId, item.Equipment.EquipmentCode, item.Equipment.Name, item.Id))
            .Distinct()
            .ToListAsync(cancellationToken);
        ViewBag.MaterialOptions = await dbContext.MaterialTransactions.AsNoTracking()
            .Where(transaction => writableProjectIds.Contains(transaction.ProjectId) && transaction.Material.IsActive)
            .Select(transaction => new ConstructionLogSelectOption(
                transaction.MaterialId,
                transaction.Material.MaterialCode + " - " + transaction.Material.Name,
                transaction.Material.Unit,
                transaction.ProjectId))
            .Distinct()
            .ToListAsync(cancellationToken);
        ViewBag.DocumentOptions = await logService.GetAvailableProjectDocumentsAsync(User, cancellationToken);

        var roles = await accessService.GetRolesAsync(User, cancellationToken);
        ViewBag.MaterialsOnly = roles.Contains(RoleNames.MaterialsStaff) &&
            !roles.Overlaps([RoleNames.ProjectManager, RoleNames.SiteManager, RoleNames.SupervisingEngineer]);
        ViewBag.WorkerOnly = roles.Contains(RoleNames.Worker) &&
            !roles.Overlaps([RoleNames.ProjectManager, RoleNames.SiteManager,
                RoleNames.SupervisingEngineer, RoleNames.MaterialsStaff]);
    }

    private async Task LoadExistingAttachmentsAsync(int id, CancellationToken cancellationToken)
    {
        var log = await logService.GetLogDetailsAsync(User, id, cancellationToken);
        if (log is not null && await accessService.CanEditLogAsync(User, log, cancellationToken))
        {
            ViewBag.ExistingAttachments = log.Attachments;
            ViewBag.ExistingLegacyAttachment = string.IsNullOrWhiteSpace(log.AttachmentStorageName)
                ? null : log.AttachmentFileName ?? "Minh chứng cũ";
        }
    }

    private static ConstructionLogEditViewModel ToEditViewModel(ConstructionLog log) => new()
    {
        Id = log.Id,
        ProjectId = log.ProjectId,
        LogDate = log.LogDate,
        Weather = log.Weather ?? string.Empty,
        WeatherCondition = log.WeatherCondition,
        ShiftName = string.IsNullOrWhiteSpace(log.ShiftName) ? "Ca ngày" : log.ShiftName,
        SiteArea = log.SiteArea,
        Workforce = log.Workforce,
        WorkPerformed = log.WorkPerformed ?? string.Empty,
        MaterialsUsed = log.MaterialsUsed,
        EquipmentUsed = log.EquipmentUsed,
        EquipmentId = log.EquipmentId,
        Issues = log.Issues,
        LateReason = log.LateReason,
        RowVersion = log.RowVersion,
        Activities = log.Activities.Select(item => new ConstructionLogActivityInputViewModel
        {
            TaskId = item.TaskId, WorkItemId = item.WorkItemId,
            ActivityDescription = item.ActivityDescription, LocationDetail = item.LocationDetail,
            StartTime = item.StartTime, EndTime = item.EndTime, PlannedQuantity = item.PlannedQuantity,
            ActualQuantity = item.ActualQuantity, Unit = item.Unit, ExecutionStatus = item.ExecutionStatus,
            Notes = item.Notes
        }).ToList(),
        Workforces = log.Workforces.Select(item => new ConstructionLogWorkforceInputViewModel
        {
            ConstructionTeamId = item.ConstructionTeamId, EmployeeId = item.EmployeeId,
            EmployeeNameSnapshot = item.EmployeeNameSnapshot, RoleOrTrade = item.RoleOrTrade,
            Headcount = item.Headcount, AbsentCount = item.AbsentCount, Notes = item.Notes
        }).ToList(),
        Equipments = log.Equipments.Select(item => new ConstructionLogEquipmentInputViewModel
        {
            EquipmentId = item.EquipmentId, EquipmentAssignmentId = item.EquipmentAssignmentId,
            EquipmentNameSnapshot = item.EquipmentNameSnapshot, OperatingHours = item.OperatingHours,
            DowntimeHours = item.DowntimeHours, ConditionStatus = item.ConditionStatus, StopReason = item.StopReason
        }).ToList(),
        Materials = log.Materials.Select(item => new ConstructionLogMaterialInputViewModel
        {
            Id = item.Id, MaterialId = item.MaterialId, MaterialTransactionId = item.MaterialTransactionId,
            MaterialNameSnapshot = item.MaterialNameSnapshot, QuantityUsed = item.QuantityUsed,
            Unit = item.Unit, UsageType = item.UsageType, Notes = item.Notes
        }).ToList()
    };

    private string? GetUserId() =>
        User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
}
