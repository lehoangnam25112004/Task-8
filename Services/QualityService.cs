using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.Services.Interfaces;
using ConstructionProjectManagement.ViewModels;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using ConstructionProjectManagement.Helpers;
using TaskStatusModel = ConstructionProjectManagement.Models.TaskStatus;
using Task = System.Threading.Tasks.Task;

namespace ConstructionProjectManagement.Services;

public sealed class QualityService(ApplicationDbContext dbContext,
    IProjectDocumentService? documentService = null, TimeProvider? clock = null) : IQualityService
{
    private const string Conflict = "Hồ sơ vừa được người khác cập nhật. Vui lòng tải lại dữ liệu mới nhất trước khi lưu.";
    private DateTime Now => (clock ?? TimeProvider.System).GetUtcNow().UtcDateTime;

    public async Task<(bool Succeeded, string? Error)> CreateIncidentAsync(
        IncidentCreateViewModel model, string userId, IReadOnlyCollection<string> roles, CancellationToken cancellationToken = default)
    {
        var access = await QualityAccess.LoadAsync(dbContext, userId, roles, cancellationToken);
        if (access is null || !access.CanCreateIncident || !access.CanWrite(model.ProjectId) ||
            !access.IsManager && roles.Contains("Materials Staff") && !roles.Contains("Worker") &&
                model.Category != IncidentCategory.Materials)
            return (false, "Bạn không có quyền ghi trên dự án này.");
        if (!Valid(model) || !Enum.IsDefined(model.Priority) || !Enum.IsDefined(model.Category) ||
            !Enum.IsDefined(model.Severity))
            return (false, "Dữ liệu sự cố không hợp lệ hoặc vượt quá độ dài cho phép.");
        var error = await ValidateProjectTaskAsync(model.ProjectId, model.TaskId, cancellationToken);
        if (error is not null) return (false, error);
        var occurredAt = QualityTime.ToUtc(model.OccurredAt!.Value);
        var dueAt = model.DueAt.HasValue ? QualityTime.ToUtc(model.DueAt.Value) : (DateTime?)null;
        if (occurredAt > Now) return (false, "Thời điểm xảy ra không được ở tương lai.");
        if (!string.IsNullOrWhiteSpace(model.AssignedToId))
        {
            if (!access.IsManager || !await ValidWorkAssigneeAsync(model.ProjectId, model.AssignedToId,
                model.Category == IncidentCategory.Materials, null, cancellationToken))
                return (false, "Người xử lý phải hoạt động và thuộc đúng dự án; chỉ quản lý được phân công.");
            if (!dueAt.HasValue || dueAt <= Now) return (false, "Phân công phải có hạn xử lý trong tương lai.");
        }
        var incident = new Incident
        {
            ProjectId = model.ProjectId, TaskId = model.TaskId, Title = model.Title.Trim(),
            Description = model.Description.Trim(), Priority = model.Priority,
            AssignedToId = NullIfEmpty(model.AssignedToId), ReportedById = userId, CreatedAt = Now,
            IncidentCode = $"INC-{Guid.NewGuid():N}", LocationArea = model.LocationArea?.Trim(),
            Category = model.Category, Severity = model.Severity, OccurredAt = occurredAt,
            DueAt = dueAt, IsInternal = model.IsInternal
        };
        dbContext.Incidents.Add(incident);
        await AddIncidentHistoryAsync(incident, IncidentStatus.Open, "Created", "Ghi nhận sự cố.", userId, cancellationToken);
        return await SaveAsync(cancellationToken);
    }

    public async Task<(bool Succeeded, string? Error)> CreateRfiAsync(
        RfiCreateViewModel model, string userId, IReadOnlyCollection<string> roles, CancellationToken cancellationToken = default)
    {
        var access = await QualityAccess.LoadAsync(dbContext, userId, roles, cancellationToken);
        if (access is null || !access.CanCreateRfi || !access.CanWrite(model.ProjectId))
            return (false, "Bạn không có quyền ghi trên dự án này.");
        if (!Valid(model)) return (false, "Dữ liệu RFI không hợp lệ hoặc vượt quá độ dài cho phép.");
        var error = await ValidateProjectTaskAsync(model.ProjectId, model.TaskId, cancellationToken);
        if (error is not null) return (false, error);
        var dueAt = QualityTime.ToUtc(model.DueAt!.Value);
        if (dueAt <= Now) return (false, "Hạn phản hồi phải sau thời điểm tạo RFI.");
        if (!string.IsNullOrWhiteSpace(model.AssignedToId) &&
            !await ValidResponderAsync(model.ProjectId, model.AssignedToId, model.IsMaterialsRelated, cancellationToken))
            return (false, "Người trả lời không hoạt động, ngoài phạm vi hoặc không có quyền phản hồi.");
        var taskIds = model.TaskIds.Distinct().ToArray();
        if (await dbContext.Tasks.CountAsync(task => taskIds.Contains(task.Id) && task.ProjectId == model.ProjectId &&
                task.Status != TaskStatusModel.Cancelled, cancellationToken) != taskIds.Length)
            return (false, "Công việc liên kết không thuộc dự án hoặc đã hủy.");
        var rfi = new RfiRequest
        {
            ProjectId = model.ProjectId, TaskId = model.TaskId, Subject = model.Subject.Trim(),
            Question = model.Question.Trim(), CreatedById = userId, CreatedAt = Now,
            RfiCode = $"RFI-{Guid.NewGuid():N}", AssignedToId = NullIfEmpty(model.AssignedToId),
            DueAt = dueAt, IsMaterialsRelated = model.IsMaterialsRelated,
            TaskLinks = taskIds.Select(id => new RfiTaskLink { TaskId = id }).ToList()
        };
        dbContext.RfiRequests.Add(rfi);
        await AddRfiHistoryAsync(rfi, RfiStatus.Open, "Created", "Gửi yêu cầu làm rõ.", userId, cancellationToken);
        return await SaveAsync(cancellationToken);
    }

    public async Task<(bool Succeeded, string? Error)> RespondRfiAsync(
        int id, RfiRespondViewModel model, string userId, IReadOnlyCollection<string> roles, CancellationToken cancellationToken = default)
    {
        var rfi = await dbContext.RfiRequests.Include(item => item.Responses).SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (rfi is null || rfi.Status == RfiStatus.Closed) return (false, "RFI không tồn tại hoặc đã đóng.");
        var access = await QualityAccess.LoadAsync(dbContext, userId, roles, cancellationToken);
        if (access is null || !access.CanRespond(rfi)) return (false, "Bạn không có quyền phản hồi trên dự án này.");
        if (!Valid(model)) return (false, "Phản hồi không hợp lệ hoặc vượt quá độ dài cho phép.");
        if (model.RowVersion != rfi.RowVersion) return (false, Conflict);
        var before = rfi.Status;
        rfi.Response = model.Response.Trim();
        rfi.Status = RfiStatus.Answered;
        rfi.RespondedById = userId;
        rfi.RespondedAt = Now;
        rfi.Responses.Add(new RfiResponse
        {
            RevisionNo = rfi.Responses.Select(item => item.RevisionNo).DefaultIfEmpty(0).Max() + 1,
            ResponseText = rfi.Response, RespondedById = userId, RespondedAt = Now,
            ActorDisplayName = await ActorNameAsync(userId, cancellationToken)
        });
        await AddRfiHistoryAsync(rfi, before, "Responded", $"Phát hành phản hồi phiên bản {rfi.Responses.Max(item => item.RevisionNo)}.", userId, cancellationToken);
        return await SaveAsync(cancellationToken);
    }

    public async Task<(bool Succeeded, string? Error)> CreateInspectionAsync(
        InspectionCreateViewModel model, string userId, IReadOnlyCollection<string> roles, CancellationToken cancellationToken = default)
    {
        var task = await dbContext.Tasks.Include(item => item.Assignments)
            .SingleOrDefaultAsync(item => item.Id == model.TaskId, cancellationToken);
        if (task is null || !task.RequiresInspection || task.Status == TaskStatusModel.Cancelled)
            return (false, "Công việc không hợp lệ hoặc không yêu cầu nghiệm thu.");
        var access = await QualityAccess.LoadAsync(dbContext, userId, roles, cancellationToken);
        if (access is null || !access.CanManage(task.ProjectId))
            return (false, "Bạn không có quyền ghi trên dự án này.");
        if (!Valid(model)) return (false, "Dữ liệu yêu cầu kiểm tra không hợp lệ.");
        if (task.PercentComplete == 100 || task.Status == TaskStatusModel.Completed)
            return (false, "Hãy hạ phần trăm công việc xuống dưới 100 trước khi yêu cầu nghiệm thu mới.");
        var requestError = await InspectionWorkflow.ValidateNewAsync(dbContext, task, task.RequiresInspection, cancellationToken);
        if (requestError is not null) return (false, requestError);
        if (!string.IsNullOrWhiteSpace(model.AssignedAcceptanceToId) &&
            !await ValidAcceptanceAssigneeAsync(task.ProjectId, model.AssignedAcceptanceToId, cancellationToken))
            return (false, "Người được giao nghiệm thu không hợp lệ.");
        var lifecycle = new TaskLifecycle(dbContext);
        var error = await lifecycle.ValidateChangeAsync(task, TaskStatusModel.PendingInspection, 100,
            task.Assignments.Count, null, null, inspectionRequested: true, cancellationToken: cancellationToken);
        if (error is not null) return (false, error);
        var request = await InspectionWorkflow.StageAsync(dbContext, task, userId, cancellationToken);
        request.LocationArea = model.LocationArea?.Trim();
        request.ChecklistSummary = model.ChecklistSummary?.Trim();
        request.ScheduledAt = model.ScheduledAt.HasValue ? QualityTime.ToUtc(model.ScheduledAt.Value) : null;
        request.IsMaterialsRelated = model.IsMaterialsRelated;
        request.AssignedAcceptanceToId = NullIfEmpty(model.AssignedAcceptanceToId);
        lifecycle.Apply(task, TaskStatusModel.PendingInspection, 100, userId);
        try { await dbContext.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException)
        {
            return (false, "Công việc vừa được người khác cập nhật. Vui lòng tải lại dữ liệu mới nhất trước khi lưu.");
        }
        return (true, null);
    }

    public async Task<(bool Succeeded, string? Error)> RecordInspectionAsync(
        int id, InspectionResultViewModel model, string userId, IReadOnlyCollection<string> roles, CancellationToken cancellationToken = default)
    {
        if (!Valid(model) || model.Result is not (InspectionResult.Passed or InspectionResult.Failed))
            return (false, "Phải chọn kết quả đạt hoặc không đạt.");
        if (model.Result == InspectionResult.Failed
            && string.IsNullOrWhiteSpace(model.CorrectiveAction))
        {
            return (false, "Nghiệm thu không đạt phải có nội dung khắc phục.");
        }
        var inspection = await dbContext.InspectionRequests
            .Include(item => item.Task)
            .SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (inspection is null) return (false, "Không tìm thấy yêu cầu nghiệm thu.");
        var access = await QualityAccess.LoadAsync(dbContext, userId, roles, cancellationToken);
        if (access is null || inspection.ProjectId != inspection.Task.ProjectId ||
            !access.CanManage(inspection.Task.ProjectId))
            return (false, "Bạn không có quyền ghi trên dự án này.");
        if (inspection.RequestedById == userId)
            return (false, "Người yêu cầu không được tự kiểm tra hoặc nghiệm thu hồ sơ của mình.");
        if (model.RowVersion != inspection.RowVersion) return (false, Conflict);
        if (inspection.Result != InspectionResult.Pending)
            return (false, "Chỉ được ghi kết quả cho yêu cầu đang chờ.");
        var latestId = await dbContext.InspectionRequests.AsNoTracking()
            .Where(item => item.TaskId == inspection.TaskId)
            .OrderByDescending(item => item.RequestedAt).ThenByDescending(item => item.Id)
            .Select(item => item.Id).FirstAsync(cancellationToken);
        if (latestId == inspection.Id && !inspection.Task.RequiresInspection)
            return (false, "Công việc không yêu cầu nghiệm thu.");
        if (latestId == inspection.Id && model.Result == InspectionResult.Failed && inspection.Task.PercentComplete == 100 &&
            (!model.NewPercentComplete.HasValue || model.NewPercentComplete.Value is < 0 or >= 100))
            return (false, "Nhập phần trăm hoàn thành mới từ 0 đến dưới 100 khi nghiệm thu không đạt.");
        if (latestId == inspection.Id)
        {
            var targetStatus = model.Result == InspectionResult.Passed ? TaskStatusModel.Completed : TaskStatusModel.NeedsRework;
            var targetPercent = model.Result == InspectionResult.Passed ? 100 :
                inspection.Task.PercentComplete == 100 ? model.NewPercentComplete!.Value : inspection.Task.PercentComplete;
            var legacyCorrection = inspection.Task.Status == TaskStatusModel.Completed;
            var error = await new TaskLifecycle(dbContext).ValidateChangeAsync(
                inspection.Task, targetStatus, targetPercent, 0, model.DelayReason, null,
                inspectionResult: model.Result, legacyInspectionCorrection: legacyCorrection, cancellationToken: cancellationToken);
            if (error is not null) return (false, error);
            if (legacyCorrection && model.Result == InspectionResult.Failed)
                new TaskAuditService(dbContext).Add(inspection.Task, userId, "Reopened",
                    reason: "Điều chỉnh sau nghiệm thu không đạt; xem nội dung khắc phục trong yêu cầu nghiệm thu.");
        }
        inspection.Result = model.Result;
        inspection.ResultNotes = model.Notes?.Trim();
        inspection.CorrectiveAction = model.CorrectiveAction?.Trim();
        inspection.InspectedById = userId;
        inspection.InspectedAt = DateTime.UtcNow;
        inspection.History.Add(new InspectionHistory
        {
            Result = model.Result, Notes = model.Notes?.Trim(), InspectedById = userId,
            FromResult = InspectionResult.Pending, ToResult = model.Result,
            ActionType = "Recorded", CorrectiveActionSnapshot = model.CorrectiveAction?.Trim(),
            ActorDisplayName = await ActorNameAsync(userId, cancellationToken),
            SummaryVietnamese = $"Kiểm tra: Chờ kiểm tra → {model.Result.DisplayName()}. {model.Notes}"
        });
        if (latestId == inspection.Id)
        {
            new TaskLifecycle(dbContext).Apply(
                inspection.Task,
                model.Result == InspectionResult.Passed ? TaskStatusModel.Completed : TaskStatusModel.NeedsRework,
                model.Result == InspectionResult.Passed ? 100 :
                    inspection.Task.PercentComplete == 100 ? model.NewPercentComplete!.Value : inspection.Task.PercentComplete,
                userId, model.DelayReason,
                note: model.Result == InspectionResult.Failed ? "Nghiệm thu không đạt; xem nội dung khắc phục." : null);
        }
        else
        {
            inspection.Task.ConcurrencyStamp = Guid.NewGuid();
        }
        try { await dbContext.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException)
        {
            return (false, "Công việc vừa được người khác cập nhật. Vui lòng tải lại dữ liệu mới nhất trước khi lưu.");
        }
        return (true, null);
    }

    public async Task<(bool Succeeded, string? Error)> UpdateIncidentAsync(
        int id, IncidentActionViewModel model, string userId, IReadOnlyCollection<string> roles,
        CancellationToken cancellationToken = default)
    {
        var access = await QualityAccess.LoadAsync(dbContext, userId, roles, cancellationToken);
        var incident = access is null ? null : await access.Incidents(dbContext.Incidents)
            .SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (incident is null || access is null || !access.CanWrite(incident.ProjectId))
            return (false, "Không tìm thấy sự cố hoặc không có quyền ghi.");
        if (!Valid(model) || !Enum.IsDefined(model.Action)) return (false, "Dữ liệu thao tác sự cố không hợp lệ.");
        if (model.RowVersion != incident.RowVersion) return (false, Conflict);
        var before = incident.Status;
        switch (model.Action)
        {
            case IncidentActionType.Assign:
                if (!access.CanManage(incident.ProjectId) || before is not (IncidentStatus.Open or IncidentStatus.InProgress))
                    return (false, "Không được phân công hồ sơ ở trạng thái này.");
                if (!await ValidWorkAssigneeAsync(incident.ProjectId, model.AssignedToId,
                    incident.Category == IncidentCategory.Materials, null, cancellationToken))
                    return (false, "Người xử lý phải hoạt động và thuộc đúng dự án.");
                if (!model.DueAt.HasValue || QualityTime.ToUtc(model.DueAt.Value) <= Now)
                    return (false, "Phải nhập hạn xử lý trong tương lai.");
                incident.AssignedToId = model.AssignedToId;
                incident.DueAt = QualityTime.ToUtc(model.DueAt.Value);
                incident.RootCause = model.RootCause?.Trim();
                incident.Status = IncidentStatus.InProgress;
                break;
            case IncidentActionType.Resolve:
                if (!access.CanResolve(incident) || before != IncidentStatus.InProgress)
                    return (false, "Không có quyền báo khắc phục hoặc sự cố chưa được phân công.");
                if (string.IsNullOrWhiteSpace(model.Note)) return (false, "Phải nhập phương án khắc phục.");
                if (incident.Severity is IncidentSeverity.High or IncidentSeverity.Critical &&
                    string.IsNullOrWhiteSpace(model.RootCause ?? incident.RootCause))
                    return (false, "Sự cố ảnh hưởng cao/nghiêm trọng phải có nguyên nhân gốc.");
                if (!await dbContext.QualityDocumentLinks.AnyAsync(item => item.IncidentId == id &&
                    item.ProjectDocument.ProjectId == incident.ProjectId && !item.ProjectDocument.IsArchived &&
                    item.DocumentVersion.DocumentId == item.ProjectDocumentId, cancellationToken))
                    return (false, "Phải liên kết tài liệu hoặc hình ảnh minh chứng trước khi báo hoàn tất.");
                incident.Resolution = model.Note.Trim();
                incident.RootCause = model.RootCause?.Trim() ?? incident.RootCause;
                incident.ResolvedAt = Now;
                incident.Status = IncidentStatus.Resolved;
                break;
            case IncidentActionType.Close:
                if (!access.CanManage(incident.ProjectId) || before != IncidentStatus.Resolved ||
                    incident.AssignedToId == userId)
                    return (false, "Chỉ người có thẩm quyền độc lập với người khắc phục được xác minh đóng.");
                if (string.IsNullOrWhiteSpace(model.Note)) return (false, "Phải ghi nội dung xác minh / lý do ngoại lệ.");
                if (await dbContext.PunchListItems.AnyAsync(item =>
                    item.IncidentId == id && item.Status != PunchListStatus.Verified, cancellationToken))
                    return (false, "Còn đầu việc khắc phục chưa được xác minh.");
                incident.Status = IncidentStatus.Closed;
                break;
            case IncidentActionType.Reopen:
                if (!access.CanManage(incident.ProjectId) || before != IncidentStatus.Closed)
                    return (false, "Chỉ người có thẩm quyền được mở lại sự cố đã đóng.");
                if (string.IsNullOrWhiteSpace(model.Note)) return (false, "Mở lại phải có lý do.");
                incident.Status = IncidentStatus.InProgress;
                break;
        }
        var note = model.Action == IncidentActionType.Assign
            ? $"Phân công: {await ActorNameAsync(model.AssignedToId!, cancellationToken)}; hạn: {QualityTime.Display(incident.DueAt)}. {model.Note}"
            : model.Note?.Trim();
        await AddIncidentHistoryAsync(incident, before, model.Action.ToString(), note, userId, cancellationToken);
        return await SaveAsync(cancellationToken);
    }

    public async Task<(bool Succeeded, string? Error)> UpdateRfiAsync(
        int id, RfiActionViewModel model, string userId, IReadOnlyCollection<string> roles,
        CancellationToken cancellationToken = default)
    {
        var access = await QualityAccess.LoadAsync(dbContext, userId, roles, cancellationToken);
        var rfi = access is null ? null : await access.Rfis(dbContext.RfiRequests)
            .Include(item => item.Responses).SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (access is null || rfi is null || !access.CanWrite(rfi.ProjectId))
            return (false, "Không tìm thấy RFI hoặc không có quyền ghi.");
        if (!Valid(model) || !Enum.IsDefined(model.Action)) return (false, "Dữ liệu thao tác RFI không hợp lệ.");
        if (model.RowVersion != rfi.RowVersion) return (false, Conflict);
        if (rfi.Status == RfiStatus.Closed) return (false, "RFI đã đóng, không được thay đổi.");
        if (access.IsAdmin && model.Action is RfiActionType.Close or RfiActionType.Clarify &&
            string.IsNullOrWhiteSpace(model.Note)) return (false, "Quản trị viên phải ghi lý do xử lý ngoại lệ.");
        var before = rfi.Status;
        switch (model.Action)
        {
            case RfiActionType.Assign:
                if (!access.CanManage(rfi.ProjectId)) return (false, "Không có quyền phân công phản hồi.");
                if (!await ValidResponderAsync(rfi.ProjectId, model.AssignedToId, rfi.IsMaterialsRelated, cancellationToken))
                    return (false, "Người trả lời không hoạt động, ngoài phạm vi hoặc không có quyền phản hồi.");
                if (!model.DueAt.HasValue || QualityTime.ToUtc(model.DueAt.Value) <= Now)
                    return (false, "Phải nhập hạn phản hồi trong tương lai.");
                rfi.AssignedToId = model.AssignedToId;
                rfi.DueAt = QualityTime.ToUtc(model.DueAt.Value);
                break;
            case RfiActionType.Clarify:
                if (!access.CanCloseRfi(rfi) || before != RfiStatus.Answered)
                    return (false, "Không có quyền yêu cầu làm rõ ở trạng thái này.");
                if (string.IsNullOrWhiteSpace(model.Note)) return (false, "Phải ghi câu hỏi/lý do làm rõ thêm.");
                rfi.Status = RfiStatus.Open;
                break;
            case RfiActionType.Close:
                if (!access.CanCloseRfi(rfi) || before != RfiStatus.Answered)
                    return (false, "Chỉ được đóng RFI đã trả lời và trong phạm vi tham gia.");
                var latest = rfi.Responses.OrderByDescending(item => item.RevisionNo).FirstOrDefault();
                if (latest is null || latest.Id != model.ResponseId || string.IsNullOrWhiteSpace(latest.ResponseText))
                    return (false, "Phải xác nhận đủ thông tin của phản hồi phiên bản mới nhất.");
                latest.IsAccepted = true;
                rfi.Status = RfiStatus.Closed;
                rfi.ClosedById = userId;
                rfi.ClosedAt = Now;
                break;
        }
        var note = model.Action == RfiActionType.Assign
            ? $"Giao trả lời: {await ActorNameAsync(model.AssignedToId!, cancellationToken)}; hạn: {QualityTime.Display(rfi.DueAt)}. {model.Note}"
            : model.Note?.Trim();
        await AddRfiHistoryAsync(rfi, before, model.Action.ToString(), note, userId, cancellationToken);
        return await SaveAsync(cancellationToken);
    }

    public async Task<(bool Succeeded, string? Error)> LinkDocumentAsync(
        QualityDocumentLinkViewModel model, string userId, IReadOnlyCollection<string> roles,
        CancellationToken cancellationToken = default)
    {
        if (documentService is null) return (false, "Dịch vụ Tài liệu chưa được cấu hình để liên kết minh chứng.");
        if (!Valid(model) || !Enum.IsDefined(model.Kind)) return (false, "Dữ liệu liên kết không hợp lệ.");
        var parent = await LoadParentAsync(model.Kind, model.RecordId, userId, roles, cancellationToken);
        if (parent is null || !CanAttach(parent.Value)) return (false, "Không có quyền liên kết minh chứng vào hồ sơ này.");
        if (model.RowVersion != parent.Value.Version) return (false, Conflict);
        var version = await VisibleVersionAsync(model.DocumentVersionId, parent.Value.ProjectId, userId, cancellationToken);
        if (version is null) return (false, "Phiên bản tài liệu không tồn tại, ngoài dự án, đã lưu trữ hoặc không có quyền xem.");
        if (await DocumentLinks(model.Kind, model.RecordId).AnyAsync(item =>
            item.DocumentVersionId == model.DocumentVersionId, cancellationToken))
            return (false, "Phiên bản minh chứng đã được liên kết.");
        dbContext.QualityDocumentLinks.Add(new QualityDocumentLink
        {
            IncidentId = model.Kind == QualityRecordKind.Incident ? model.RecordId : null,
            RfiRequestId = model.Kind == QualityRecordKind.Rfi ? model.RecordId : null,
            InspectionRequestId = model.Kind == QualityRecordKind.Inspection ? model.RecordId : null,
            ProjectDocumentId = version.DocumentId, DocumentVersionId = version.Id,
            LinkedById = userId, LinkedAt = Now, Note = model.Note?.Trim()
        });
        await AddParentHistoryAsync(parent.Value, "DocumentLinked",
            $"Liên kết minh chứng {version.Document.DocumentCode}, phiên bản {version.VersionNumber}. {model.Note}",
            userId, cancellationToken);
        Touch(parent.Value);
        return await SaveAsync(cancellationToken);
    }

    public async Task<(bool Succeeded, string? Error)> AcceptInspectionAsync(
        int id, AcceptanceViewModel model, string userId, IReadOnlyCollection<string> roles,
        CancellationToken cancellationToken = default)
    {
        if (documentService is null) return (false, "Dịch vụ Tài liệu chưa được cấu hình để kiểm tra biên bản nghiệm thu.");
        var access = await QualityAccess.LoadAsync(dbContext, userId, roles, cancellationToken);
        var inspection = access is null ? null : await access.Inspections(dbContext.InspectionRequests)
            .Include(item => item.Task).SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (inspection is null || access is null || !access.CanAccept(inspection))
            return (false, "Không có quyền nghiệm thu độc lập cho yêu cầu này.");
        if (!Valid(model)) return (false, "Dữ liệu nghiệm thu không hợp lệ.");
        if (model.RowVersion != inspection.RowVersion) return (false, Conflict);
        if (inspection.AcceptedAt.HasValue) return (false, "Biên bản đã được nghiệm thu; không được xác nhận lại.");
        if (!await IsLatestAsync(inspection, cancellationToken)) return (false, "Chỉ được nghiệm thu yêu cầu kiểm tra mới nhất đã đạt.");
        if (access.IsAdmin && string.IsNullOrWhiteSpace(model.Note)) return (false, "Quản trị viên phải ghi lý do nghiệm thu ngoại lệ.");
        if (await dbContext.PunchListItems.AnyAsync(item =>
            item.InspectionRequestId == id && item.Status != PunchListStatus.Verified, cancellationToken))
            return (false, "Còn đầu việc khắc phục chưa được xác minh.");
        var version = await VisibleVersionAsync(model.DocumentVersionId, inspection.ProjectId, userId, cancellationToken);
        if (version is null || version.ApprovalStatus != DocumentApprovalStatus.Approved)
            return (false, "Biên bản phải là phiên bản tài liệu đã phê duyệt, thuộc cùng dự án và có quyền xem.");
        if (!await dbContext.QualityDocumentLinks.AnyAsync(item => item.InspectionRequestId == id &&
            item.DocumentVersionId == version.Id, cancellationToken))
            return (false, "Phải liên kết biên bản vào yêu cầu kiểm tra trước khi nghiệm thu.");
        inspection.AcceptedById = userId;
        inspection.AcceptedAt = Now;
        inspection.AcceptanceNote = model.Note?.Trim();
        inspection.AcceptanceDocumentVersionId = version.Id;
        await AddInspectionHistoryAsync(inspection, "Accepted",
            $"Nghiệm thu chính thức với {version.Document.DocumentCode}, phiên bản {version.VersionNumber}. {model.Note}",
            userId, cancellationToken);
        // Serialize acceptance against a concurrent newer inspection or task reopening.
        inspection.Task.ConcurrencyStamp = Guid.NewGuid();
        return await SaveAsync(cancellationToken);
    }

    public async Task<(bool Succeeded, string? Error)> AssignAcceptanceAsync(
        int id, InspectionAssignmentViewModel model, string userId, IReadOnlyCollection<string> roles,
        CancellationToken cancellationToken = default)
    {
        var access = await QualityAccess.LoadAsync(dbContext, userId, roles, cancellationToken);
        var item = access is null ? null : await access.Inspections(dbContext.InspectionRequests)
            .SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (access is null || item is null || !access.CanManage(item.ProjectId) || item.AcceptedAt.HasValue)
            return (false, "Không có quyền phân công hoặc hồ sơ đã được nghiệm thu.");
        if (!Valid(model) || model.AssignedAcceptanceToId == item.RequestedById ||
            !await ValidAcceptanceAssigneeAsync(item.ProjectId, model.AssignedAcceptanceToId, cancellationToken))
            return (false, "Phải giao người có quyền nghiệm thu, hoạt động, đúng dự án và khác người yêu cầu.");
        if (model.RowVersion != item.RowVersion) return (false, Conflict);
        item.AssignedAcceptanceToId = model.AssignedAcceptanceToId;
        await AddInspectionHistoryAsync(item, "AcceptanceAssigned",
            $"Giao nghiệm thu chính thức: {await ActorNameAsync(model.AssignedAcceptanceToId, cancellationToken)}.",
            userId, cancellationToken);
        return await SaveAsync(cancellationToken);
    }

    public async Task<(bool Succeeded, string? Error)> SavePunchItemAsync(
        PunchListViewModel model, string userId, IReadOnlyCollection<string> roles,
        CancellationToken cancellationToken = default)
    {
        if (!Valid(model) || !Enum.IsDefined(model.Kind) || !Enum.IsDefined(model.Status) ||
            model.Kind == QualityRecordKind.Rfi) return (false, "Dữ liệu đầu việc khắc phục không hợp lệ.");
        var parent = await LoadParentAsync(model.Kind, model.RecordId, userId, roles, cancellationToken);
        if (parent is null || !parent.Value.Access.CanWrite(parent.Value.ProjectId) || !IsParentOpen(parent.Value))
            return (false, "Không có quyền ghi hoặc hồ sơ cha đã khóa.");
        if (model.RowVersion != parent.Value.Version) return (false, Conflict);
        PunchListItem item;
        PunchListStatus before;
        string action;
        var materials = parent.Value.Incident?.Category == IncidentCategory.Materials ||
            parent.Value.Inspection?.IsMaterialsRelated == true;
        var inspectionTaskId = parent.Value.Inspection?.TaskId;
        if (!model.ItemId.HasValue)
        {
            if (!parent.Value.Access.CanManage(parent.Value.ProjectId) ||
                string.IsNullOrWhiteSpace(model.Description) || model.Status != PunchListStatus.Open)
                return (false, "Chỉ quản lý được tạo đầu việc có mô tả ở trạng thái đang mở.");
            if (!string.IsNullOrWhiteSpace(model.AssignedToId) &&
                (!await ValidWorkAssigneeAsync(parent.Value.ProjectId, model.AssignedToId, materials, inspectionTaskId, cancellationToken) ||
                 !model.DueDate.HasValue || QualityTime.ToUtc(model.DueDate.Value) <= Now))
                return (false, "Người nhận và hạn khắc phục không hợp lệ.");
            item = new PunchListItem
            {
                IncidentId = model.Kind == QualityRecordKind.Incident ? model.RecordId : null,
                InspectionRequestId = model.Kind == QualityRecordKind.Inspection ? model.RecordId : null,
                Description = model.Description.Trim(), AssignedToId = NullIfEmpty(model.AssignedToId),
                DueDate = model.DueDate.HasValue ? QualityTime.ToUtc(model.DueDate.Value) : null
            };
            dbContext.PunchListItems.Add(item);
            before = PunchListStatus.Open;
            action = "Created";
        }
        else
        {
            var saved = await dbContext.PunchListItems.SingleOrDefaultAsync(candidate => candidate.Id == model.ItemId &&
                (model.Kind == QualityRecordKind.Incident ? candidate.IncidentId == model.RecordId :
                    candidate.InspectionRequestId == model.RecordId), cancellationToken);
            if (saved is null || saved.Status == PunchListStatus.Verified)
                return (false, "Đầu việc không tồn tại hoặc đã xác minh.");
            item = saved;
            before = item.Status;
            action = "Updated";
            if (model.Status == PunchListStatus.InProgress && before is PunchListStatus.Open or PunchListStatus.InProgress or PunchListStatus.Resolved)
            {
                if (!parent.Value.Access.CanManage(parent.Value.ProjectId) ||
                    !await ValidWorkAssigneeAsync(parent.Value.ProjectId, model.AssignedToId, materials, inspectionTaskId, cancellationToken) ||
                    !model.DueDate.HasValue || QualityTime.ToUtc(model.DueDate.Value) <= Now)
                    return (false, "Chỉ quản lý được phân công người hợp lệ và hạn xử lý trong tương lai.");
                item.AssignedToId = model.AssignedToId;
                item.DueDate = QualityTime.ToUtc(model.DueDate.Value);
            }
            else if (model.Status == PunchListStatus.Resolved && before == PunchListStatus.InProgress)
            {
                if (!(parent.Value.Access.IsManager || item.AssignedToId == userId &&
                        (roles.Contains("Worker") || materials && roles.Contains("Materials Staff"))) ||
                    string.IsNullOrWhiteSpace(model.Note))
                    return (false, "Phải là quản lý/người được giao và nhập nội dung khắc phục.");
                item.Resolution = model.Note.Trim();
            }
            else if (model.Status == PunchListStatus.Verified && before == PunchListStatus.Resolved)
            {
                if (!parent.Value.Access.IsManager || item.AssignedToId == userId || string.IsNullOrWhiteSpace(model.Note))
                    return (false, "Xác minh phải độc lập với người được giao và có nội dung kiểm tra.");
                item.VerificationNote = model.Note.Trim();
                item.VerifiedById = userId;
                item.VerifiedAt = Now;
            }
            else return (false, "Chuyển trạng thái đầu việc không hợp lệ.");
            item.Status = model.Status;
        }
        item.History.Add(new PunchListHistory
        {
            FromStatus = before, ToStatus = item.Status, ActionType = action,
            Note = model.Note?.Trim() ?? $"Người nhận: {item.AssignedToId}; hạn: {QualityTime.Display(item.DueDate)}.",
            ChangedById = userId, ChangedAt = Now, ActorDisplayName = await ActorNameAsync(userId, cancellationToken)
        });
        await AddParentHistoryAsync(parent.Value, "PunchUpdated", $"Đầu việc khắc phục: {item.Description}; {item.Status.DisplayName()}.", userId, cancellationToken);
        Touch(parent.Value);
        return await SaveAsync(cancellationToken);
    }

    private static bool Valid(object model) => Validator.TryValidateObject(model,
        new ValidationContext(model), new List<ValidationResult>(), validateAllProperties: true);
    private static string? NullIfEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private async Task<(bool Succeeded, string? Error)> SaveAsync(CancellationToken cancellationToken)
    {
        try { await dbContext.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException) { return (false, Conflict); }
        return (true, null);
    }

    private async Task<bool> ValidAssigneeAsync(int projectId, string? userId, CancellationToken cancellationToken) =>
        !string.IsNullOrWhiteSpace(userId) && await dbContext.Users.AnyAsync(user =>
            user.Id == userId && user.IsActive && (dbContext.ProjectMembers.Any(member =>
                member.ProjectId == projectId && member.UserId == userId && member.IsActive) ||
                dbContext.Projects.Any(project => project.Id == projectId && project.ProjectManagerId == userId)),
            cancellationToken);

    private async Task<IReadOnlyCollection<string>> UserRolesAsync(string userId, CancellationToken cancellationToken) =>
        await (from membership in dbContext.UserRoles join role in dbContext.Roles on membership.RoleId equals role.Id
            where membership.UserId == userId && role.Name != null select role.Name).ToArrayAsync(cancellationToken);

    private async Task<bool> ValidWorkAssigneeAsync(int projectId, string? userId, bool materials,
        int? inspectionTaskId, CancellationToken cancellationToken)
    {
        if (!await ValidAssigneeAsync(projectId, userId, cancellationToken)) return false;
        var access = await QualityAccess.LoadAsync(dbContext, userId!, await UserRolesAsync(userId!, cancellationToken), cancellationToken);
        if (access is null || !access.CanWrite(projectId)) return false;
        if (access.IsManager || materials && access.Roles.Contains("Materials Staff")) return true;
        return access.Roles.Contains("Worker") && (!inspectionTaskId.HasValue ||
            await dbContext.TaskAssignments.AnyAsync(item =>
                item.TaskId == inspectionTaskId && item.UserId == userId, cancellationToken));
    }

    private async Task<bool> ValidResponderAsync(int projectId, string? userId, bool materials, CancellationToken cancellationToken)
    {
        if (!await ValidAssigneeAsync(projectId, userId, cancellationToken)) return false;
        var access = await QualityAccess.LoadAsync(dbContext, userId!, await UserRolesAsync(userId!, cancellationToken), cancellationToken);
        return access is not null && access.CanWrite(projectId) &&
            (access.IsManager || access.Roles.Contains("Client Representative") ||
             materials && access.Roles.Contains("Materials Staff"));
    }

    private async Task<bool> ValidAcceptanceAssigneeAsync(int projectId, string userId, CancellationToken cancellationToken)
    {
        if (!await ValidAssigneeAsync(projectId, userId, cancellationToken)) return false;
        var access = await QualityAccess.LoadAsync(dbContext, userId, await UserRolesAsync(userId, cancellationToken), cancellationToken);
        return access is not null && access.CanAccept(new InspectionRequest
        {
            ProjectId = projectId, RequestedById = "", AssignedAcceptanceToId = userId, Result = InspectionResult.Passed
        });
    }

    private async Task<string> ActorNameAsync(string userId, CancellationToken cancellationToken) =>
        InspectionWorkflow.ActorName(await dbContext.Users.AsNoTracking().SingleAsync(user => user.Id == userId, cancellationToken));

    private async Task AddIncidentHistoryAsync(Incident item, IncidentStatus before, string action, string? note,
        string userId, CancellationToken cancellationToken) => item.History.Add(new IncidentHistory
        {
            FromStatus = before, ToStatus = item.Status, ActionType = action, Note = note,
            ChangedById = userId, ChangedAt = Now, ActorDisplayName = await ActorNameAsync(userId, cancellationToken)
        });

    private async Task AddRfiHistoryAsync(RfiRequest item, RfiStatus before, string action, string? note,
        string userId, CancellationToken cancellationToken) => item.History.Add(new RfiHistory
        {
            FromStatus = before, ToStatus = item.Status, ActionType = action, Note = note,
            ChangedById = userId, ChangedAt = Now, ActorDisplayName = await ActorNameAsync(userId, cancellationToken)
        });

    private async Task AddInspectionHistoryAsync(InspectionRequest item, string action, string? note,
        string userId, CancellationToken cancellationToken) => item.History.Add(new InspectionHistory
        {
            Result = item.Result, FromResult = item.Result, ToResult = item.Result, SummaryVietnamese = note, ActionType = action,
            CorrectiveActionSnapshot = item.CorrectiveAction,
            InspectedById = userId, InspectedAt = Now, ActorDisplayName = await ActorNameAsync(userId, cancellationToken)
        });

    private async Task<bool> IsLatestAsync(InspectionRequest item, CancellationToken cancellationToken) =>
        await dbContext.InspectionRequests.Where(candidate => candidate.TaskId == item.TaskId)
            .OrderByDescending(candidate => candidate.RequestedAt).ThenByDescending(candidate => candidate.Id)
            .Select(candidate => candidate.Id).FirstAsync(cancellationToken) == item.Id;

    private IQueryable<QualityDocumentLink> DocumentLinks(QualityRecordKind kind, int id) =>
        dbContext.QualityDocumentLinks.Where(item => kind == QualityRecordKind.Incident ? item.IncidentId == id :
            kind == QualityRecordKind.Rfi ? item.RfiRequestId == id : item.InspectionRequestId == id);

    private async Task<DocumentVersion?> VisibleVersionAsync(int id, int projectId, string userId, CancellationToken cancellationToken)
    {
        if (documentService is null) return null;
        var version = await dbContext.DocumentVersions.AsNoTracking().Include(item => item.Document)
            .SingleOrDefaultAsync(item => item.Id == id && item.Document.ProjectId == projectId &&
                !item.Document.IsArchived, cancellationToken);
        if (version is null) return null;
        return await documentService.GetByIdAsync(version.DocumentId, userId, false, cancellationToken, includeArchived: false) is not null
            ? version : null;
    }

    private readonly record struct Parent(QualityAccess Access, int ProjectId, Guid Version,
        Incident? Incident = null, RfiRequest? Rfi = null, InspectionRequest? Inspection = null);

    private async Task<Parent?> LoadParentAsync(QualityRecordKind kind, int id, string userId,
        IReadOnlyCollection<string> roles, CancellationToken cancellationToken)
    {
        var access = await QualityAccess.LoadAsync(dbContext, userId, roles, cancellationToken);
        if (access is null) return null;
        if (kind == QualityRecordKind.Incident)
        {
            var item = await access.Incidents(dbContext.Incidents).SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
            return item is null ? null : new Parent(access, item.ProjectId, item.RowVersion, Incident: item);
        }
        if (kind == QualityRecordKind.Rfi)
        {
            var item = await access.Rfis(dbContext.RfiRequests).SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
            return item is null ? null : new Parent(access, item.ProjectId, item.RowVersion, Rfi: item);
        }
        if (kind == QualityRecordKind.Inspection)
        {
            var item = await access.Inspections(dbContext.InspectionRequests).SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
            return item is null ? null : new Parent(access, item.ProjectId, item.RowVersion, Inspection: item);
        }
        return null;
    }

    private static bool IsParentOpen(Parent parent) =>
        parent.Incident?.Status != IncidentStatus.Closed && parent.Rfi?.Status != RfiStatus.Closed &&
        parent.Inspection?.AcceptedAt is null;

    private static bool CanAttach(Parent parent) =>
        parent.Incident is not null && parent.Access.CanAttach(parent.Incident) ||
        parent.Rfi is not null && parent.Access.CanAttach(parent.Rfi) ||
        parent.Inspection is not null && parent.Access.CanAttach(parent.Inspection);

    private void Touch(Parent parent)
    {
        if (parent.Incident is not null) parent.Incident.RowVersion = Guid.NewGuid();
        if (parent.Rfi is not null) parent.Rfi.RowVersion = Guid.NewGuid();
        if (parent.Inspection is not null) parent.Inspection.RowVersion = Guid.NewGuid();
    }

    private async Task AddParentHistoryAsync(Parent parent, string action, string note, string userId, CancellationToken cancellationToken)
    {
        if (parent.Incident is not null) await AddIncidentHistoryAsync(parent.Incident, parent.Incident.Status, action, note, userId, cancellationToken);
        if (parent.Rfi is not null) await AddRfiHistoryAsync(parent.Rfi, parent.Rfi.Status, action, note, userId, cancellationToken);
        if (parent.Inspection is not null) await AddInspectionHistoryAsync(parent.Inspection, action, note, userId, cancellationToken);
    }

    private async Task<string?> ValidateProjectTaskAsync(
        int projectId, int? taskId, CancellationToken cancellationToken)
    {
        var projectExists = await dbContext.Projects.AnyAsync(
            project => project.Id == projectId && !project.IsArchived &&
                project.Status != ProjectStatus.Completed && project.Status != ProjectStatus.Cancelled, cancellationToken);
        if (!projectExists) return "Dự án không hợp lệ.";
        if (taskId.HasValue && !await dbContext.Tasks.AnyAsync(
                task => task.Id == taskId && task.ProjectId == projectId && task.Status != TaskStatusModel.Cancelled, cancellationToken))
            return "Công việc không thuộc dự án.";
        return null;
    }
}
