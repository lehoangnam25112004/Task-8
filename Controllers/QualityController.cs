using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Helpers;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.Services;
using ConstructionProjectManagement.Services.Interfaces;
using ConstructionProjectManagement.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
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
        if (search.IncidentStatus.HasValue)
            incidentQuery = incidentQuery.Where(item => item.Status == search.IncidentStatus);
        if (search.IncidentSeverity.HasValue)
            incidentQuery = incidentQuery.Where(item => item.Severity == search.IncidentSeverity);
        if (search.RfiStatus.HasValue)
            rfiQuery = rfiQuery.Where(item => item.Status == search.RfiStatus);
        if (search.InspectionResult.HasValue)
            inspectionQuery = inspectionQuery.Where(item => item.Result == search.InspectionResult);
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
        var inlineUrl = "";
        var inline = Request.Headers["X-Requested-With"] == "XMLHttpRequest" &&
            TryDetailReturnUrl(QualityRecordKind.Rfi, id, Request.Query["returnUrl"].ToString(), out inlineUrl);
        if (!ModelState.IsValid)
        {
            if (inline)
            {
                var errors = ModelState.Values.SelectMany(entry => entry.Errors)
                    .Select(error => string.IsNullOrWhiteSpace(error.ErrorMessage)
                        ? "Dữ liệu phản hồi không hợp lệ." : error.ErrorMessage).ToArray();
                return BadRequest(new { errors });
            }
            return View(model);
        }
        var userId = userManager.GetUserId(User);
        if (userId is null) return Challenge();
        var result = await qualityService.RespondRfiAsync(id, model, userId, access.Roles, cancellationToken);
        TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] =
            result.Succeeded ? "Đã ghi nhận phản hồi RFI." : result.Error!;
        if (inline) return Json(new { redirectUrl = inlineUrl });
        if (TryDetailReturnUrl(QualityRecordKind.Rfi, id, Request.Query["returnUrl"].ToString(), out var detailUrl))
            return LocalRedirect(detailUrl);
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
            return ReturnToDetailOrIndex(QualityRecordKind.Inspection, id);
        }
        var userId = userManager.GetUserId(User);
        if (userId is null) return Challenge();
        var result = await qualityService.RecordInspectionAsync(id, model, userId, access.Roles, cancellationToken);
        TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] =
            result.Succeeded ? "Đã ghi nhận kết quả nghiệm thu." : result.Error!;
        return ReturnToDetailOrIndex(QualityRecordKind.Inspection, id);
    }

    public async Task<IActionResult> Details(QualityRecordKind kind, int id, CancellationToken cancellationToken)
    {
        if (!Enum.IsDefined(kind)) return BadRequest("Loại hồ sơ không hợp lệ.");
        var model = await DetailsModelAsync(kind, id, cancellationToken);
        if (model is null) return NotFound();
        TableFilter Filter(string name, string label, IEnumerable<TableFilterOption> values) =>
            new(name, label, Request.Query[name].ToString(),
                [new("", "Tất cả " + label.ToLowerInvariant()), .. values]);
        var evidenceFilter = Filter("evidenceStatus", "trạng thái", model.Documents
            .Select(item => item.DocumentVersion.ApprovalStatus).Distinct()
            .Select(status => new TableFilterOption(status.ToString(), status.DisplayName())));
        var punchFilter = Filter("punchStatus", "trạng thái", Enum.GetValues<PunchListStatus>()
            .Select(status => new TableFilterOption(status.ToString(), status.DisplayName())));
        if (!PagedTableViewModel<QualityDocumentLink>.TryFromQuery(
                model.Documents.Where(item => string.IsNullOrEmpty(evidenceFilter.Value) ||
                    item.DocumentVersion.ApprovalStatus.ToString() == evidenceFilter.Value),
                Request.Query, "evidence", "quality-detail-evidence",
                item => [item.ProjectDocument.DocumentCode, item.ProjectDocument.Title,
                    item.DocumentVersion.VersionNumber.ToString(), item.Note], out var evidence, [evidenceFilter]) ||
            !PagedTableViewModel<PunchListItem>.TryFromQuery(
                model.PunchItems.Where(item => string.IsNullOrEmpty(punchFilter.Value) || item.Status.ToString() == punchFilter.Value),
                Request.Query, "punch", "quality-detail-punch",
                item => [item.Description, item.Resolution, item.AssignedTo?.FullName, item.AssignedTo?.UserName,
                    item.Status.DisplayName(), item.DueDate?.ToString("dd/MM/yyyy")], out var punch, [punchFilter]))
            return BadRequest("Trang không hợp lệ.");
        ViewData["EvidencePage"] = evidence;
        ViewData["PunchPage"] = punch;
        if (model.Incident is not null)
        {
            var filter = Filter("incidentHistoryStatus", "trạng thái", Enum.GetValues<IncidentStatus>()
                .Select(status => new TableFilterOption(status.ToString(), status.DisplayName())));
            if (!PagedTableViewModel<IncidentHistory>.TryFromQuery(model.Incident.History
                    .Where(item => string.IsNullOrEmpty(filter.Value) || item.ToStatus.ToString() == filter.Value)
                    .OrderByDescending(item => item.ChangedAt).ThenByDescending(item => item.Id),
                    Request.Query, "incidentHistory", "quality-detail-history",
                    item => [item.ActorDisplayName, item.Note, item.FromStatus.DisplayName(), item.ToStatus.DisplayName(),
                        item.ChangedAt.ToString("dd/MM/yyyy")], out var history, [filter]))
                return BadRequest("Trang không hợp lệ.");
            ViewData["IncidentHistoryPage"] = history;
        }
        if (model.Inspection is not null)
        {
            var filter = Filter("inspectionHistoryResult", "kết quả", Enum.GetValues<InspectionResult>()
                .Select(status => new TableFilterOption(status.ToString(), status.DisplayName())));
            if (!PagedTableViewModel<InspectionHistory>.TryFromQuery(model.Inspection.History
                    .Where(item => string.IsNullOrEmpty(filter.Value) || (item.ToResult ?? item.Result).ToString() == filter.Value)
                    .OrderByDescending(item => item.InspectedAt).ThenByDescending(item => item.Id),
                    Request.Query, "inspectionHistory", "quality-detail-history",
                    item => [item.ActorDisplayName, item.InspectedBy.FullName, item.InspectedBy.UserName,
                        item.SummaryVietnamese, item.Notes, item.CorrectiveActionSnapshot,
                        item.Result.DisplayName(), item.InspectedAt.ToString("dd/MM/yyyy")], out var history, [filter]))
                return BadRequest("Trang không hợp lệ.");
            ViewData["InspectionHistoryPage"] = history;
        }
        if (model.Rfi is not null)
        {
            var responseFilter = Filter("responseAccepted", "trạng thái",
                [new("yes", "Đã chấp nhận"), new("no", "Chưa chấp nhận")]);
            var responseActor = TableFilter.FromValues("responseActor", "người phản hồi",
                Request.Query["responseActor"].ToString(), model.Rfi.Responses.Select(item => item.ActorDisplayName));
            var responseSort = new TableFilter("responseSort", "sắp xếp", Request.Query["responseSort"].ToString(),
                [new("", "Mới nhất"), new("oldest", "Cũ nhất")]);
            if (responseSort.Value is not ("" or "oldest"))
                return BadRequest("Thứ tự phản hồi không hợp lệ.");
            var historyFilter = Filter("rfiHistoryStatus", "trạng thái", Enum.GetValues<RfiStatus>()
                .Select(status => new TableFilterOption(status.ToString(), status.DisplayName())));
            var historyActor = TableFilter.FromValues("rfiHistoryActor", "người thực hiện",
                Request.Query["rfiHistoryActor"].ToString(), model.Rfi.History.Select(item => item.ActorDisplayName));
            static string RfiEventLabel(string value) => value switch
            {
                "Created" => "Gửi yêu cầu",
                "Responded" => "Phát hành phản hồi",
                "DocumentLinked" => "Liên kết minh chứng",
                _ => UiDisplay.Actions.ContainsKey(value) ? UiDisplay.Action(value) : value
            };
            var historyEvent = TableFilter.FromValues("rfiHistoryEvent", "loại sự kiện",
                Request.Query["rfiHistoryEvent"].ToString(), model.Rfi.History.Select(item => item.ActionType), RfiEventLabel);
            var filteredResponses = model.Rfi.Responses.Where(item =>
                (string.IsNullOrEmpty(responseFilter.Value) || (item.IsAccepted ? "yes" : "no") == responseFilter.Value) &&
                (string.IsNullOrEmpty(responseActor.Value) || item.ActorDisplayName == responseActor.Value));
            var sortedResponses = responseSort.Value == "oldest"
                ? filteredResponses.OrderBy(item => item.RevisionNo)
                : filteredResponses.OrderByDescending(item => item.RevisionNo);
            if (!PagedTableViewModel<RfiResponse>.TryFromQuery(sortedResponses,
                    Request.Query, "response", "quality-detail-history",
                    item => [item.RevisionNo.ToString(), item.ActorDisplayName, item.ResponseText,
                        item.RespondedAt?.ToString("dd/MM/yyyy")], out var responses, [responseFilter, responseActor, responseSort]) ||
                !PagedTableViewModel<RfiHistory>.TryFromQuery(model.Rfi.History
                    .Where(item => (string.IsNullOrEmpty(historyFilter.Value) || item.ToStatus.ToString() == historyFilter.Value) &&
                        (string.IsNullOrEmpty(historyActor.Value) || item.ActorDisplayName == historyActor.Value) &&
                        (string.IsNullOrEmpty(historyEvent.Value) || item.ActionType == historyEvent.Value))
                    .OrderByDescending(item => item.ChangedAt).ThenByDescending(item => item.Id),
                    Request.Query, "rfiHistory", "quality-detail-history",
                    item => [item.ActorDisplayName, item.Note, item.FromStatus.DisplayName(), item.ToStatus.DisplayName()], out var history,
                    [historyFilter, historyActor, historyEvent]))
                return BadRequest("Trang không hợp lệ.");
            ViewData["RfiResponsesPage"] = responses;
            ViewData["RfiHistoryPage"] = history;
        }
        return View(model);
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
        if (!PagedTableViewModel<PunchListItem>.TryFromQuery(model.PunchItems, Request.Query, "printPunch", "print-punches",
                item => [item.Description, item.Resolution, item.VerificationNote], out var punches))
            return BadRequest("Trang không hợp lệ.");
        ViewData["PrintPunchPage"] = punches;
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
            return ReturnToDetail(kind, id);
        }
        var result = await apply(access.UserId, access.Roles);
        TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] = result.Succeeded ? "Đã cập nhật hồ sơ." : result.Error;
        return ReturnToDetail(kind, id);
    }

    private bool TryDetailReturnUrl(QualityRecordKind kind, int id, string url, out string safeUrl)
    {
        safeUrl = "";
        var expected = Url.Action(nameof(Details), new { id });
        if (!Url.IsLocalUrl(url) || expected is null ||
            !Uri.TryCreate(new Uri("http://localhost"), url, out var parsed) ||
            !string.Equals(parsed.AbsolutePath, expected, StringComparison.OrdinalIgnoreCase) ||
            !Enum.TryParse<QualityRecordKind>(QueryHelpers.ParseQuery(parsed.Query)["kind"].ToString(), true, out var requestedKind) ||
            requestedKind != kind)
            return false;
        safeUrl = url;
        return true;
    }

    private bool TryPostedDetailUrl(QualityRecordKind kind, int id, out string url)
    {
        var value = Request.HasFormContentType ? Request.Form["detailReturnUrl"].ToString() : "";
        return TryDetailReturnUrl(kind, id, value, out url);
    }

    private IActionResult ReturnToDetail(QualityRecordKind kind, int id) =>
        TryPostedDetailUrl(kind, id, out var url)
            ? LocalRedirect(url) : RedirectToAction(nameof(Details), new { kind, id });

    private IActionResult ReturnToDetailOrIndex(QualityRecordKind kind, int id) =>
        TryPostedDetailUrl(kind, id, out var url) ? LocalRedirect(url) : RedirectToAction(nameof(Index));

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
                .Include(item => item.CreatedBy).Include(item => item.Task)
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
        if (rfi is not null)
        {
            if (rfi.Task is not null && rfi.Task.ProjectId != rfi.ProjectId) rfi.Task = null;
            rfi.TaskLinks = rfi.TaskLinks.Where(link => link.Task.ProjectId == rfi.ProjectId).ToList();
        }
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
