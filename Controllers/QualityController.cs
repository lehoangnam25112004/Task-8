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
using TaskStatus = ConstructionProjectManagement.Models.TaskStatus;

namespace ConstructionProjectManagement.Controllers;

[Authorize]
public class QualityController(
    ApplicationDbContext dbContext,
    IQualityService qualityService,
    UserManager<ApplicationUser> userManager,
    IProjectDocumentService? documentService = null) : Controller
{
    public async Task<IActionResult> Index(CancellationToken cancellationToken, QualitySearchViewModel? search = null)
    {
        search ??= new QualitySearchViewModel();
        var access = await CurrentAccessAsync(cancellationToken);
        if (access is null || !access.CanViewQuality) return Forbid();
        if (!ModelState.IsValid) return BadRequest("Bộ lọc không hợp lệ.");
        var incidentQuery = access.Incidents(dbContext.Incidents.AsNoTracking());
        var rfiQuery = access.Rfis(dbContext.RfiRequests.AsNoTracking());
        var inspectionQuery = access.Inspections(dbContext.InspectionRequests.AsNoTracking());
        if (search.ProjectId.HasValue)
        {
            incidentQuery = incidentQuery.Where(item => item.ProjectId == search.ProjectId);
            rfiQuery = rfiQuery.Where(item => item.ProjectId == search.ProjectId);
            inspectionQuery = inspectionQuery.Where(item => item.ProjectId == search.ProjectId);
        }
        if (!string.IsNullOrWhiteSpace(search.Keyword))
        {
            var keyword = search.Keyword.Trim();
            incidentQuery = incidentQuery.Where(item => item.Title.Contains(keyword) ||
                item.Description.Contains(keyword) || item.IncidentCode != null && item.IncidentCode.Contains(keyword));
            rfiQuery = rfiQuery.Where(item => item.Subject.Contains(keyword) || item.Question.Contains(keyword) ||
                item.RfiCode != null && item.RfiCode.Contains(keyword));
            inspectionQuery = inspectionQuery.Where(item => item.Task.Title.Contains(keyword) ||
                item.InspectionCode != null && item.InspectionCode.Contains(keyword));
        }
        var incidentCount = await incidentQuery.CountAsync(cancellationToken);
        var rfiCount = await rfiQuery.CountAsync(cancellationToken);
        var inspectionCount = await inspectionQuery.CountAsync(cancellationToken);
        int Page(int value, int count) => Math.Clamp(value, 1, Math.Max(1, (count + QualityIndexViewModel.PageSize - 1) / QualityIndexViewModel.PageSize));
        search.IncidentPage = Page(search.IncidentPage, incidentCount);
        search.RfiPage = Page(search.RfiPage, rfiCount);
        search.InspectionPage = Page(search.InspectionPage, inspectionCount);
        var inspections = await inspectionQuery
            .Include(item => item.Project).Include(item => item.Task)
            .Include(item => item.InspectedBy)
            .OrderByDescending(item => item.RequestedAt).ThenByDescending(item => item.Id)
            .Skip((search.InspectionPage - 1) * QualityIndexViewModel.PageSize)
            .Take(QualityIndexViewModel.PageSize).ToListAsync(cancellationToken);
        var taskIds = inspections.Select(item => item.TaskId).Distinct().ToArray();
        var inspectionOrder = await dbContext.InspectionRequests.AsNoTracking()
            .Where(item => taskIds.Contains(item.TaskId))
            .OrderByDescending(item => item.RequestedAt).ThenByDescending(item => item.Id)
            .Select(item => new { item.TaskId, item.Id }).ToListAsync(cancellationToken);
        return View(new QualityIndexViewModel
        {
            Access = access, Search = search,
            Projects = await dbContext.Projects.AsNoTracking().Where(item => access.ProjectIds.Contains(item.Id))
                .OrderBy(item => item.ProjectCode).ToListAsync(cancellationToken),
            IncidentCount = incidentCount, RfiCount = rfiCount, InspectionCount = inspectionCount,
            CanManageQuality = access.IsManager,
            WritableProjectIds = access.WritableProjectIds.ToHashSet(),
            Incidents = await incidentQuery
                .Include(item => item.Project).Include(item => item.AssignedTo)
                .OrderByDescending(item => item.CreatedAt).ThenByDescending(item => item.Id)
                .Skip((search.IncidentPage - 1) * QualityIndexViewModel.PageSize)
                .Take(QualityIndexViewModel.PageSize).ToListAsync(cancellationToken),
            Rfis = await rfiQuery
                .Include(item => item.Project).Include(item => item.CreatedBy)
                .OrderByDescending(item => item.CreatedAt).ThenByDescending(item => item.Id)
                .Skip((search.RfiPage - 1) * QualityIndexViewModel.PageSize)
                .Take(QualityIndexViewModel.PageSize).ToListAsync(cancellationToken),
            Inspections = inspections,
            LatestInspectionIds = inspectionOrder.GroupBy(item => item.TaskId).Select(group => group.First().Id).ToHashSet()
        });
    }

    public async Task<IActionResult> CreateIncident(CancellationToken cancellationToken)
    {
        var access = await CurrentAccessAsync(cancellationToken);
        if (access is null || !access.CanCreateIncident) return Forbid();
        await LoadOptionsAsync(access, cancellationToken);
        return View(new IncidentCreateViewModel { OccurredAt = DateTime.UtcNow, Category =
            !access.IsManager && access.Roles.Contains("Materials Staff") && !access.Roles.Contains("Worker")
                ? IncidentCategory.Materials : IncidentCategory.Other });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateIncident(
        IncidentCreateViewModel model, CancellationToken cancellationToken)
    {
        var access = await CurrentAccessAsync(cancellationToken);
        if (access is null || !access.CanCreateIncident || (model.ProjectId > 0 && !access.CanWrite(model.ProjectId))) return Forbid();
        if (!ModelState.IsValid)
        {
            await LoadOptionsAsync(access, cancellationToken);
            return View(model);
        }
        var userId = userManager.GetUserId(User);
        if (userId is null) return Challenge();
        var result = await qualityService.CreateIncidentAsync(model, userId, access.Roles, cancellationToken);
        return await HandleResult(result, nameof(CreateIncident), model, access, cancellationToken);
    }

    public async Task<IActionResult> CreateRfi(CancellationToken cancellationToken)
    {
        var access = await CurrentAccessAsync(cancellationToken);
        if (access is null || !access.CanCreateRfi) return Forbid();
        await LoadOptionsAsync(access, cancellationToken);
        return View(new RfiCreateViewModel());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateRfi(
        RfiCreateViewModel model, CancellationToken cancellationToken)
    {
        var access = await CurrentAccessAsync(cancellationToken);
        if (access is null || !access.CanCreateRfi || (model.ProjectId > 0 && !access.CanWrite(model.ProjectId))) return Forbid();
        if (!ModelState.IsValid)
        {
            await LoadOptionsAsync(access, cancellationToken);
            return View(model);
        }
        var userId = userManager.GetUserId(User);
        if (userId is null) return Challenge();
        var result = await qualityService.CreateRfiAsync(model, userId, access.Roles, cancellationToken);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            await LoadOptionsAsync(access, cancellationToken);
            return View(model);
        }
        TempData["SuccessMessage"] = "Đã tạo RFI.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> RespondRfi(int id, CancellationToken cancellationToken)
    {
        var access = await CurrentAccessAsync(cancellationToken);
        if (access is null) return Forbid();
        var rfi = await access.Rfis(dbContext.RfiRequests.AsNoTracking()).SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (rfi is null) return NotFound();
        if (!access.CanRespond(rfi)) return Forbid();
        ViewBag.Rfi = rfi;
        return View(new RfiRespondViewModel { RowVersion = rfi.RowVersion });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RespondRfi(
        int id, RfiRespondViewModel model, CancellationToken cancellationToken)
    {
        var access = await CurrentAccessAsync(cancellationToken);
        if (access is null) return Forbid();
        var rfi = await access.Rfis(dbContext.RfiRequests.AsNoTracking()).SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (rfi is null) return NotFound();
        if (!access.CanRespond(rfi)) return Forbid();
        ViewBag.Rfi = rfi;
        if (!ModelState.IsValid) return View(model);
        var userId = userManager.GetUserId(User);
        if (userId is null) return Challenge();
        var result = await qualityService.RespondRfiAsync(id, model, userId, access.Roles, cancellationToken);
        TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] =
            result.Succeeded ? "Đã ghi nhận phản hồi RFI." : result.Error!;
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> CreateInspection(CancellationToken cancellationToken)
    {
        var access = await CurrentAccessAsync(cancellationToken);
        if (access is null || !access.CanCreateInspection) return Forbid();
        await LoadOptionsAsync(access, cancellationToken);
        await LoadInspectionTasksAsync(access, cancellationToken);
        return View(new InspectionCreateViewModel());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateInspection(
        InspectionCreateViewModel model, CancellationToken cancellationToken)
    {
        var access = await CurrentAccessAsync(cancellationToken);
        if (access is null || !access.CanCreateInspection) return Forbid();
        if (model.TaskId > 0)
        {
            var task = await dbContext.Tasks.AsNoTracking().SingleOrDefaultAsync(item => item.Id == model.TaskId, cancellationToken);
            if (task is null || !access.CanManage(task.ProjectId)) return NotFound();
        }
        if (!ModelState.IsValid)
        {
            await LoadOptionsAsync(access, cancellationToken);
            await LoadInspectionTasksAsync(access, cancellationToken);
            return View(model);
        }
        var userId = userManager.GetUserId(User);
        if (userId is null) return Challenge();
        var result = await qualityService.CreateInspectionAsync(model, userId, access.Roles, cancellationToken);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            await LoadOptionsAsync(access, cancellationToken);
            await LoadInspectionTasksAsync(access, cancellationToken);
            return View(model);
        }
        TempData["SuccessMessage"] = "Đã tạo yêu cầu nghiệm thu.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RecordInspection(
        int id, InspectionResultViewModel model, CancellationToken cancellationToken)
    {
        var access = await CurrentAccessAsync(cancellationToken);
        if (access is null || !access.IsManager) return Forbid();
        var inspection = await dbContext.InspectionRequests.AsNoTracking().Include(item => item.Task)
            .SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (inspection is null || inspection.ProjectId != inspection.Task.ProjectId ||
            !access.CanManage(inspection.Task.ProjectId)) return NotFound();
        if (!access.CanRecord(inspection)) return Forbid();
        if (!ModelState.IsValid)
        {
            TempData["ErrorMessage"] = "Dữ liệu nghiệm thu không hợp lệ.";
            return RedirectToAction(nameof(Index));
        }
        var userId = userManager.GetUserId(User);
        if (userId is null) return Challenge();
        var result = await qualityService.RecordInspectionAsync(id, model, userId, access.Roles, cancellationToken);
        TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] =
            result.Succeeded ? "Đã ghi nhận kết quả nghiệm thu." : result.Error!;
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Details(QualityRecordKind kind, int id, CancellationToken cancellationToken)
    {
        if (!Enum.IsDefined(kind)) return BadRequest("Loại hồ sơ không hợp lệ.");
        var model = await DetailsModelAsync(kind, id, cancellationToken);
        return model is null ? NotFound() : View(model);
    }

    public async Task<IActionResult> Print(int id, CancellationToken cancellationToken)
    {
        var model = await DetailsModelAsync(QualityRecordKind.Inspection, id, cancellationToken);
        if (model?.Inspection is not InspectionRequest inspection) return NotFound();
        if (!model.Access.CanPrint(inspection) || inspection.Result != InspectionResult.Passed ||
            !inspection.AcceptedAt.HasValue || !model.IsLatest)
            return Forbid();
        if (documentService is null || !inspection.AcceptanceDocumentVersionId.HasValue ||
            !model.Documents.Any(item => item.DocumentVersionId == inspection.AcceptanceDocumentVersionId))
            return Forbid();
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateIncident(int id, IncidentActionViewModel model, CancellationToken cancellationToken) =>
        await ApplyAsync(QualityRecordKind.Incident, id, (userId, roles) =>
            qualityService.UpdateIncidentAsync(id, model, userId, roles, cancellationToken), cancellationToken);

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateRfi(int id, RfiActionViewModel model, CancellationToken cancellationToken) =>
        await ApplyAsync(QualityRecordKind.Rfi, id, (userId, roles) =>
            qualityService.UpdateRfiAsync(id, model, userId, roles, cancellationToken), cancellationToken);

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> LinkDocument(QualityDocumentLinkViewModel model, CancellationToken cancellationToken) =>
        await ApplyAsync(model.Kind, model.RecordId, (userId, roles) =>
            qualityService.LinkDocumentAsync(model, userId, roles, cancellationToken), cancellationToken);

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AcceptInspection(int id, AcceptanceViewModel model, CancellationToken cancellationToken) =>
        await ApplyAsync(QualityRecordKind.Inspection, id, (userId, roles) =>
            qualityService.AcceptInspectionAsync(id, model, userId, roles, cancellationToken), cancellationToken);

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AssignAcceptance(int id, InspectionAssignmentViewModel model, CancellationToken cancellationToken) =>
        await ApplyAsync(QualityRecordKind.Inspection, id, (userId, roles) =>
            qualityService.AssignAcceptanceAsync(id, model, userId, roles, cancellationToken), cancellationToken);

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SavePunchItem(PunchListViewModel model, CancellationToken cancellationToken) =>
        await ApplyAsync(model.Kind, model.RecordId, (userId, roles) =>
            qualityService.SavePunchItemAsync(model, userId, roles, cancellationToken), cancellationToken);

    private async Task<IActionResult> ApplyAsync(QualityRecordKind kind, int id,
        Func<string, IReadOnlyCollection<string>, Task<(bool Succeeded, string? Error)>> apply,
        CancellationToken cancellationToken)
    {
        if (!Enum.IsDefined(kind)) return BadRequest("Loại hồ sơ không hợp lệ.");
        var access = await CurrentAccessAsync(cancellationToken);
        if (access is null) return Forbid();
        var exists = kind switch
        {
            QualityRecordKind.Incident => await access.Incidents(dbContext.Incidents).AnyAsync(item => item.Id == id, cancellationToken),
            QualityRecordKind.Rfi => await access.Rfis(dbContext.RfiRequests).AnyAsync(item => item.Id == id, cancellationToken),
            _ => await access.Inspections(dbContext.InspectionRequests).AnyAsync(item => item.Id == id, cancellationToken)
        };
        if (!exists) return NotFound();
        if (!access.CanWrite(await ProjectIdAsync(kind, id, cancellationToken))) return Forbid();
        if (!ModelState.IsValid)
        {
            TempData["ErrorMessage"] = "Dữ liệu thao tác không hợp lệ hoặc vượt quá độ dài cho phép.";
            return RedirectToAction(nameof(Details), new { kind, id });
        }
        var result = await apply(access.UserId, access.Roles);
        TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] = result.Succeeded ? "Đã cập nhật hồ sơ." : result.Error;
        return RedirectToAction(nameof(Details), new { kind, id });
    }

    private async Task<int> ProjectIdAsync(QualityRecordKind kind, int id, CancellationToken cancellationToken) =>
        kind switch
        {
            QualityRecordKind.Incident => await dbContext.Incidents.Where(item => item.Id == id).Select(item => item.ProjectId).SingleAsync(cancellationToken),
            QualityRecordKind.Rfi => await dbContext.RfiRequests.Where(item => item.Id == id).Select(item => item.ProjectId).SingleAsync(cancellationToken),
            _ => await dbContext.InspectionRequests.Where(item => item.Id == id).Select(item => item.ProjectId).SingleAsync(cancellationToken)
        };

    private async Task<QualityDetailsViewModel?> DetailsModelAsync(QualityRecordKind kind, int id, CancellationToken cancellationToken)
    {
        var access = await CurrentAccessAsync(cancellationToken);
        if (access is null) return null;
        Incident? incident = null;
        RfiRequest? rfi = null;
        InspectionRequest? inspection = null;
        if (kind == QualityRecordKind.Incident)
            incident = await access.Incidents(dbContext.Incidents.AsNoTracking()).Include(item => item.Project)
                .Include(item => item.Task).Include(item => item.AssignedTo).Include(item => item.ReportedBy)
                .Include(item => item.History).ThenInclude(item => item.ChangedBy)
                .SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        else if (kind == QualityRecordKind.Rfi)
            rfi = await access.Rfis(dbContext.RfiRequests.AsNoTracking()).Include(item => item.Project)
                .Include(item => item.AssignedTo).Include(item => item.Responses).ThenInclude(item => item.RespondedBy)
                .Include(item => item.History).ThenInclude(item => item.ChangedBy)
                .Include(item => item.TaskLinks).ThenInclude(item => item.Task)
                .SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        else if (kind == QualityRecordKind.Inspection)
            inspection = await access.Inspections(dbContext.InspectionRequests.AsNoTracking()).Include(item => item.Project)
                .Include(item => item.Task).ThenInclude(item => item.WorkItem)
                .Include(item => item.History).ThenInclude(item => item.InspectedBy)
                .Include(item => item.RequestedBy).Include(item => item.InspectedBy).Include(item => item.AcceptedBy)
                .Include(item => item.AssignedAcceptanceTo)
                .SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (incident is null && rfi is null && inspection is null) return null;
        if (incident?.Task is not null && incident.Task.ProjectId != incident.ProjectId) incident.Task = null;
        if (rfi is not null) rfi.TaskLinks = rfi.TaskLinks.Where(link => link.Task.ProjectId == rfi.ProjectId).ToList();
        var projectId = incident?.ProjectId ?? rfi?.ProjectId ?? inspection!.ProjectId;
        var documents = new List<QualityDocumentLink>();
        var available = new List<DocumentVersion>();
        if (documentService is not null)
        {
            var visible = await documentService.GetVisibleAsync(access.UserId, false, cancellationToken);
            var documentIds = visible.Where(item => item.ProjectId == projectId && !item.IsArchived)
                .Select(item => item.Id).ToArray();
            documents = await dbContext.QualityDocumentLinks.AsNoTracking()
                .Include(item => item.ProjectDocument).Include(item => item.DocumentVersion)
                .Where(item => documentIds.Contains(item.ProjectDocumentId) &&
                    item.ProjectDocument.ProjectId == projectId && item.DocumentVersion.DocumentId == item.ProjectDocumentId &&
                    (kind == QualityRecordKind.Incident ? item.IncidentId == id :
                        kind == QualityRecordKind.Rfi ? item.RfiRequestId == id : item.InspectionRequestId == id))
                .ToListAsync(cancellationToken);
            available = await dbContext.DocumentVersions.AsNoTracking().Include(item => item.Document)
                .Where(item => documentIds.Contains(item.DocumentId)).OrderBy(item => item.Document.DocumentCode)
                .ThenByDescending(item => item.VersionNumber).ToListAsync(cancellationToken);
        }
        var users = await dbContext.Users.AsNoTracking().Where(user => user.IsActive &&
            (dbContext.ProjectMembers.Any(member => member.ProjectId == projectId && member.UserId == user.Id && member.IsActive) ||
             dbContext.Projects.Any(project => project.Id == projectId && project.ProjectManagerId == user.Id)))
            .OrderBy(user => user.FullName).ToListAsync(cancellationToken);
        var latest = inspection is not null && await dbContext.InspectionRequests.Where(item => item.TaskId == inspection.TaskId)
            .OrderByDescending(item => item.RequestedAt).ThenByDescending(item => item.Id).Select(item => item.Id)
            .FirstAsync(cancellationToken) == id;
        return new QualityDetailsViewModel
        {
            Incident = incident, Rfi = rfi, Inspection = inspection, Access = access, IsLatest = latest,
            Documents = documents, AvailableVersions = available, Users = users,
            PunchItems = await dbContext.PunchListItems.AsNoTracking().Include(item => item.AssignedTo)
                .Include(item => item.VerifiedBy).Include(item => item.History)
                .Where(item => kind == QualityRecordKind.Incident ? item.IncidentId == id :
                    kind == QualityRecordKind.Inspection && item.InspectionRequestId == id)
                .OrderBy(item => item.Id).ToListAsync(cancellationToken)
        };
    }

    private async Task<IActionResult> HandleResult(
        (bool Succeeded, string? Error) result, string action,
        IncidentCreateViewModel model, QualityAccess access, CancellationToken cancellationToken)
    {
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            await LoadOptionsAsync(access, cancellationToken);
            return View(action, model);
        }
        TempData["SuccessMessage"] = "Đã tạo sự cố.";
        return RedirectToAction(nameof(Index));
    }

    private async Task LoadOptionsAsync(QualityAccess access, CancellationToken cancellationToken)
    {
        var projectIds = access.WritableProjectIds;
        ViewBag.Projects = await dbContext.Projects.Where(project => projectIds.Contains(project.Id))
            .OrderBy(project => project.ProjectCode).ToListAsync(cancellationToken);
        ViewBag.Tasks = await dbContext.Tasks.Include(task => task.Project)
            .Where(task => projectIds.Contains(task.ProjectId) && task.Status != TaskStatus.Cancelled)
            .OrderBy(task => task.Title).ToListAsync(cancellationToken);
        ViewBag.Users = await dbContext.Users.Where(user => user.IsActive &&
            (dbContext.ProjectMembers.Any(member => projectIds.Contains(member.ProjectId) && member.UserId == user.Id && member.IsActive) ||
             dbContext.Projects.Any(project => projectIds.Contains(project.Id) && project.ProjectManagerId == user.Id)))
            .OrderBy(user => user.FullName).ToListAsync(cancellationToken);
    }

    private async Task LoadInspectionTasksAsync(QualityAccess access, CancellationToken cancellationToken)
    {
        var projectIds = access.WritableProjectIds;
        ViewBag.Tasks = await dbContext.Tasks.Include(task => task.Project)
            .Where(task => projectIds.Contains(task.ProjectId) && task.RequiresInspection &&
                task.Status != TaskStatus.Cancelled && task.Status != TaskStatus.Completed && task.PercentComplete < 100)
            .OrderBy(task => task.Title).ToListAsync(cancellationToken);
    }

    private async Task<QualityAccess?> CurrentAccessAsync(CancellationToken cancellationToken)
    {
        var user = await userManager.GetUserAsync(User);
        return user is null ? null : await QualityAccess.LoadAsync(dbContext, user.Id, (await userManager.GetRolesAsync(user)).ToArray(), cancellationToken);
    }
}
