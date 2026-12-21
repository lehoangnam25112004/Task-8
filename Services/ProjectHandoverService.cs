using System.Text.Json;
using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Helpers;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace ConstructionProjectManagement.Services;

public sealed class ProjectHandoverService(ApplicationDbContext db, ProjectCostService costs,
    TimeProvider clock, ILogger<ProjectHandoverService> logger)
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;
    private HandoverGate Gate => new(db, costs);

    public async Task<(HandoverReadViewModel? Data, string? Error)> GetAsync(int id, string userId, CancellationToken ct = default)
    {
        var access = await Task12Access.LoadAsync(db, userId, ct);
        return await GetCoreAsync(id, access, userId, ct);
    }

    public async Task<(HandoverReadViewModel? Data, string? Error)> GetDetailsAsync(int id, string userId, CancellationToken ct = default)
    {
        var access = await Task12Access.LoadAsync(db, userId, ct);
        return await GetCoreAsync(id, access, userId, ct, includeLinkOptions: true);
    }

    internal async Task<(HandoverReadViewModel? Data, string? Error)> GetForReportAsync(
        int id, Task12Access access, CancellationToken ct)
    {
        var internalAccess = access.WithoutClientRole();
        return await GetCoreAsync(id, internalAccess, access.UserId, ct);
    }

    private async Task<(HandoverReadViewModel? Data, string? Error)> GetCoreAsync(
        int id, Task12Access? access, string userId, CancellationToken ct, bool includeLinkOptions = false)
    {
        var entry = await LoadAsync(id, ct);
        if (entry is null || access is null || !await CanViewAsync(entry, access, ct))
        {
            logger.LogWarning("Từ chối đọc bàn giao {Id}, actor {ActorId}.", id, userId);
            return (null, "Không có quyền xem bàn giao này.");
        }
        var full = access.IsManager || access.Has(RoleNames.SiteManager) || access.Has(RoleNames.SupervisingEngineer) ||
            access.IsClient && entry.HandoverType == HandoverType.ClientHandover;
        var scope = await Gate.ResolveAsync(entry.ProjectId, entry.WorkItemId, ct);
        var taskIds = scope.Tasks.Select(x => x.Id).ToArray();
        var assigned = access.Has(RoleNames.Worker)
            ? await db.TaskAssignments.AsNoTracking().Where(x => x.UserId == userId && taskIds.Contains(x.TaskId))
                .Select(x => x.TaskId).ToArrayAsync(ct) : [];
        var editable = access.CanWrite(entry.ProjectId) && entry.Status is HandoverStatus.Draft or HandoverStatus.Rejected;
        var mutable = access.CanWrite(entry.ProjectId) && entry.Status.HasValue && entry.Status != HandoverStatus.Accepted;
        var documents = new List<Task12DocumentReference>();
        if (full)
            foreach (var link in entry.Documents)
            {
                var version = await costs.VisibleVersionAsync(link.DocumentVersionId, entry.ProjectId, access, ct);
                if (version is not null && version.DocumentId == link.ProjectDocumentId)
                    documents.Add(new(link.ProjectDocumentId, link.DocumentVersionId, link.DocumentRole)
                    {
                        Title = link.ProjectDocument.Title, VersionNumber = version.VersionNumber
                    });
            }
        var linkedInspectionIds = entry.Inspections.Select(link => link.InspectionRequestId).ToArray();
        var inspections = linkedInspectionIds.Length == 0 ? [] :
            await QualityAccess.ForScope(access.Scope).Inspections(db.InspectionRequests.AsNoTracking())
                .Where(item => linkedInspectionIds.Contains(item.Id) && item.ProjectId == entry.ProjectId &&
                    taskIds.Contains(item.TaskId) && item.Result == InspectionResult.Passed && item.AcceptedAt.HasValue)
                .OrderBy(item => item.InspectionCode).ThenBy(item => item.Id)
                .Select(item => new HandoverInspectionReference(item.Id, item.InspectionCode, item.Task.Title, item.AcceptedAt))
                .ToListAsync(ct);
        var canAttach = mutable && CanAttach(entry, access);
        var availableDocuments = new List<HandoverDocumentOption>();
        var availableInspections = new List<HandoverInspectionReference>();
        if (includeLinkOptions && canAttach)
        {
            var linkedVersionIds = entry.Documents.Select(link => link.DocumentVersionId).ToArray();
            var candidates = await db.DocumentVersions.AsNoTracking()
                .Where(version => version.Document.ProjectId == entry.ProjectId &&
                    version.ApprovalStatus == DocumentApprovalStatus.Approved && !linkedVersionIds.Contains(version.Id))
                .OrderBy(version => version.Document.DocumentCode).ThenBy(version => version.VersionNumber)
                .Select(version => new HandoverDocumentOption(version.Id, version.DocumentId,
                    version.Document.DocumentCode, version.Document.Title, version.VersionNumber, version.OriginalFileName))
                .ToListAsync(ct);
            foreach (var group in candidates.GroupBy(item => item.DocumentId))
                if (await costs.VisibleVersionAsync(group.First().Id, entry.ProjectId, access, ct) is not null)
                    availableDocuments.AddRange(group);
            availableInspections = await QualityAccess.ForScope(access.Scope).Inspections(db.InspectionRequests.AsNoTracking())
                .Where(item => item.ProjectId == entry.ProjectId && taskIds.Contains(item.TaskId) &&
                    item.Result == InspectionResult.Passed && item.AcceptedAt.HasValue && !linkedInspectionIds.Contains(item.Id))
                .OrderBy(item => item.InspectionCode).ThenBy(item => item.Id)
                .Select(item => new HandoverInspectionReference(item.Id, item.InspectionCode, item.Task.Title, item.AcceptedAt))
                .ToListAsync(ct);
        }
        return (new HandoverReadViewModel
        {
            Id = entry.Id, ProjectId = entry.ProjectId, ProjectCode = entry.Project.ProjectCode,
            ProjectName = entry.Project.Name, HandoverCode = entry.HandoverCode,
            Title = entry.Title, Notes = access.IsWorkerOnly ? null : entry.Notes,
            HandoverType = entry.HandoverType, Status = entry.Status, IsConfirmed = entry.IsConfirmed,
            WorkItemId = entry.WorkItemId, HandoverDate = entry.Status is null ? entry.HandoverDate.Date : Task12Rules.LocalDate(entry.HandoverDate),
            ReceivedByName = entry.ReceivedByName, AssignedReceiverId = entry.AssignedReceiverId,
            SupplementOfHandoverId = entry.SupplementOfHandoverId, RowVersion = entry.RowVersion,
            CanEdit = editable && CanEdit(entry, access),
            CanSubmit = editable && entry.Status == HandoverStatus.Draft && CanEdit(entry, access) && access.CanCreateHandover(entry.HandoverType),
            CanAccept = access.CanAccept(entry), CanAttach = canAttach,
            CanPrint = (entry.Status == HandoverStatus.Accepted || entry.Status is null && entry.IsConfirmed) && full,
            CanSupplement = access.CanWrite(entry.ProjectId) && entry.Status == HandoverStatus.Accepted &&
                !entry.SupplementOfHandoverId.HasValue && access.CanCreateHandover(entry.HandoverType),
            Items = entry.Items.Where(x => full || x.TaskId.HasValue && assigned.Contains(x.TaskId.Value))
                .Select(x => new HandoverItemInput
                {
                    WorkItemId = x.WorkItemId, TaskId = x.TaskId, ItemDescription = x.ItemDescription,
                    Unit = x.Unit, DeliveredQuantity = x.DeliveredQuantity, Notes = x.Notes
                }).ToList(),
            Checklist = entry.Checklist.Where(x => full || access.Has(RoleNames.MaterialsStaff) && x.Domain == ChecklistDomain.Materials)
                .OrderBy(x => x.SortOrder).Select(x => new HandoverChecklistReadViewModel(x.Id, x.ItemTitle, x.Domain,
                    x.IsMandatory, x.CheckStatus, x.EvidenceNote, x.RequiredDocumentRole, mutable && access.CanCheck(x.Domain))).ToList(),
            AssignedTasks = scope.Tasks.Where(x => assigned.Contains(x.Id)).Select(x => new Task12TaskReference(x.Id, x.Title)).ToList(),
            Documents = documents,
            Inspections = inspections,
            AvailableDocuments = availableDocuments,
            AvailableInspections = availableInspections,
            History = full ? entry.History.OrderBy(x => x.CreatedAt).ThenBy(x => x.Id).Select(x =>
                new HandoverHistoryReadViewModel(x.ActionType, x.FromStatus, x.ToStatus, x.ActorNameSnapshot, x.CreatedAt, x.Reason)).ToList() : []
        }, null);
    }

    public static List<ChecklistDefinition> DefaultChecklist(HandoverType type)
    {
        var items = new List<ChecklistDefinition>
        {
            new() { Title = "Hoàn tất phạm vi công việc", Domain = ChecklistDomain.Site },
            new() { Title = "Hoàn tất kiểm tra, nghiệm thu và tồn tại chất lượng", Domain = ChecklistDomain.Technical },
            new() { Title = "Biên bản bàn giao", DocumentRole = "TransferMinute" }
        };
        if (type == HandoverType.ClientHandover)
            items.AddRange([
                new() { Title = "Bản vẽ hoàn công", Domain = ChecklistDomain.Technical, DocumentRole = "AsBuiltDrawing" },
                new() { Title = "Hướng dẫn vận hành/bảo trì", Domain = ChecklistDomain.Technical, DocumentRole = "OperationManual" },
                new() { Title = "Biên bản nghiệm thu", Domain = ChecklistDomain.Technical, DocumentRole = "AcceptanceMinute" }
            ]);
        return items;
    }

    public async Task<(bool Succeeded, string? Error)> PublishTemplateAsync(
        TemplateFormViewModel model, string userId, CancellationToken ct = default) =>
        await Task12Transaction.RunAsync(db, logger, async () =>
        {
            var access = await Task12Access.LoadAsync(db, userId, ct);
            if (access is null || !access.CanWrite(model.ProjectId) ||
                !(access.IsAdmin || access.Has(RoleNames.ProjectDirector)))
                return (false, "Chỉ giám đốc dự án hoặc quản trị viên xử lý ngoại lệ được phát hành mẫu danh sách kiểm tra trong phạm vi được phép.");
            if (!ProjectCostService.Valid(model) || !ProjectCostService.HasReason(model.Reason) ||
                !Enum.IsDefined(model.HandoverType) || model.Items.Count is 0 or > 50 ||
                model.Items.Any(x => !ProjectCostService.Valid(x) || !Enum.IsDefined(x.Domain) || string.IsNullOrWhiteSpace(x.Title)) ||
                model.Items.Select(x => x.Title.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() != model.Items.Count)
                return (false, "Mẫu danh sách kiểm tra không hợp lệ, trùng tiêu đề hoặc thiếu lý do.");
            foreach (var required in DefaultChecklist(model.HandoverType))
                if (!model.Items.Any(x => x.Title.Trim() == required.Title && x.IsMandatory &&
                    x.Domain == required.Domain && x.DocumentRole == required.DocumentRole))
                    return (false, "Không được loại bỏ hoặc hạ yêu cầu các mục bắt buộc của mẫu chuẩn.");
            var json = JsonSerializer.Serialize(model.Items);
            if (json.Length > 20000) return (false, "Mẫu danh sách kiểm tra vượt giới hạn 20.000 ký tự.");
            db.ChecklistTemplateVersions.Add(new ChecklistTemplateVersion
            {
                ProjectId = model.ProjectId, HandoverType = model.HandoverType,
                VersionNo = (await db.ChecklistTemplateVersions.Where(x => x.ProjectId == model.ProjectId &&
                    x.HandoverType == model.HandoverType).MaxAsync(x => (int?)x.VersionNo, ct) ?? 0) + 1,
                DefinitionJson = json, PublishedById = userId, PublishedAt = Now, Reason = model.Reason.Trim()
            });
            return (true, null);
        }, ct);

    public async Task<(bool Succeeded, string? Error)> SaveAsync(
        HandoverFormViewModel model, string userId, CancellationToken ct = default) =>
        await Task12Transaction.RunAsync(db, logger, async () =>
        {
            var access = await Task12Access.LoadAsync(db, userId, ct);
            if (access is null || !access.CanWrite(model.ProjectId) ||
                !Enum.IsDefined(model.HandoverType) || !access.CanCreateHandover(model.HandoverType))
                return (false, "Không có quyền tạo/sửa loại bàn giao trong dự án này.");
            if (!ProjectCostService.Valid(model) || model.HandoverDate == default ||
                string.IsNullOrWhiteSpace(model.Title) || string.IsNullOrWhiteSpace(model.ReceivedByName) ||
                model.Items.Count is 0 or > 200 || model.Items.Any(x => !ProjectCostService.Valid(x) ||
                    string.IsNullOrWhiteSpace(x.ItemDescription) ||
                    x.DeliveredQuantity.HasValue && !Task12Rules.ValidAmount(x.DeliveredQuantity.Value, true)) ||
                model.Items.Where(x => x.TaskId.HasValue).Select(x => x.TaskId).Distinct().Count() != model.Items.Count(x => x.TaskId.HasValue))
                return (false, "Dữ liệu/phạm vi bàn giao không hợp lệ hoặc trùng công việc.");
            if ((access.IsAdmin || model.SupplementOfHandoverId.HasValue) && !ProjectCostService.HasReason(model.Reason))
                return (false, "Ngoại lệ của quản trị viên/biên bản bổ sung phải có lý do.");
            var entry = model.Id.HasValue ? await LoadAsync(model.Id.Value, ct) : null;
            if (model.Id.HasValue && (entry is null || entry.ProjectId != model.ProjectId ||
                entry.Status is not (HandoverStatus.Draft or HandoverStatus.Rejected) || !CanEdit(entry, access)))
                return (false, "Không được sửa bản legacy/đã tiếp nhận hoặc bản ngoài quyền chỉnh sửa.");
            if (entry is not null && entry.RowVersion != model.RowVersion) return (false, Task12Rules.Conflict);
            if (entry is not null && (entry.HandoverType != model.HandoverType ||
                entry.SupplementOfHandoverId != model.SupplementOfHandoverId))
                return (false, "Không được đổi loại/nguồn biên bản bổ sung của hồ sơ hiện có.");
            var scopeError = await costs.ValidateWorkAsync(model.ProjectId, model.WorkItemId, null, ct);
            if (scopeError is not null) return (false, scopeError);
            var scope = await Gate.ResolveAsync(model.ProjectId, model.WorkItemId, ct);
            foreach (var item in model.Items)
            {
                scopeError = await costs.ValidateWorkAsync(model.ProjectId, item.WorkItemId, item.TaskId, ct);
                if (scopeError is not null) return (false, scopeError);
                if (item.WorkItemId.HasValue && !scope.WorkItemIds.Contains(item.WorkItemId.Value) ||
                    item.TaskId.HasValue && !scope.Tasks.Any(x => x.Id == item.TaskId))
                    return (false, "Dòng bàn giao nằm ngoài phạm vi dự án/cây WBS đã chọn.");
            }
            if (model.AssignedReceiverId is not null &&
                !await ValidReceiverAsync(model.AssignedReceiverId, model.ProjectId, model.HandoverType, ct))
                return (false, "Bên nhận phải đang hoạt động, đúng vai trò/phạm vi; đại diện khách hàng phải thuộc tổ chức khách hàng và là thành viên dự án đang hoạt động.");
            if (model.SupplementOfHandoverId.HasValue)
            {
                var original = await db.ProjectHandovers.AsNoTracking().SingleOrDefaultAsync(x =>
                    x.Id == model.SupplementOfHandoverId && x.Status == HandoverStatus.Accepted &&
                    x.SupplementOfHandoverId == null, ct);
                if (original is null || original.ProjectId != model.ProjectId || original.WorkItemId != model.WorkItemId ||
                    original.HandoverType != model.HandoverType)
                    return (false, "Biên bản bổ sung phải liên kết bản gốc Accepted cùng dự án, loại và phạm vi.");
            }
            var previous = entry?.Status;
            if (entry is null)
            {
                var template = await db.ChecklistTemplateVersions.AsNoTracking().Where(x =>
                    x.ProjectId == model.ProjectId && x.HandoverType == model.HandoverType)
                    .OrderByDescending(x => x.VersionNo).FirstOrDefaultAsync(ct);
                if (template is null) return (false, "Giám đốc dự án phải phát hành mẫu danh sách kiểm tra trước khi lập bàn giao.");
                List<ChecklistDefinition>? definitions;
                try { definitions = JsonSerializer.Deserialize<List<ChecklistDefinition>>(template.DefinitionJson); }
                catch (JsonException ex)
                {
                    logger.LogError(ex, "Mẫu checklist {Id} không đọc được.", template.Id);
                    return (false, "Mẫu danh sách kiểm tra không hợp lệ; cần kiểm tra dữ liệu mẫu.");
                }
                if (definitions is null || definitions.Count == 0)
                    return (false, "Mẫu danh sách kiểm tra không có định nghĩa hợp lệ.");
                entry = new ProjectHandover
                {
                    ProjectId = model.ProjectId, HandoverType = model.HandoverType,
                    Title = model.Title.Trim(), ReceivedByName = model.ReceivedByName.Trim(),
                    HandedOverById = userId, HandoverCode = $"BG-{model.ProjectId}-{Guid.NewGuid():N}",
                    ChecklistTemplateVersionId = template.Id, SupplementOfHandoverId = model.SupplementOfHandoverId,
                    Checklist = definitions.Select((x, index) => new HandoverChecklistItem
                    {
                        SortOrder = index, ItemTitle = x.Title.Trim(), IsMandatory = x.IsMandatory,
                        Domain = x.Domain, RequiredDocumentRole = x.DocumentRole
                    }).ToList()
                };
                db.ProjectHandovers.Add(entry);
            }
            if (entry.Inspections.Any(x => !scope.Tasks.Any(t => t.Id == x.InspectionRequest.TaskId)))
                return (false, "Không được đổi phạm vi làm mất liên kết nghiệm thu đã lưu.");
            entry.WorkItemId = model.WorkItemId;
            var duplicate = await Gate.DuplicateAsync(entry, scope, ct);
            if (duplicate is not null) return (false, duplicate);
            db.HandoverItems.RemoveRange(entry.Items);
            entry.Items = model.Items.Select(x => new HandoverItem
            {
                WorkItemId = x.WorkItemId, TaskId = x.TaskId, ItemDescription = x.ItemDescription.Trim(),
                Unit = x.Unit?.Trim(), DeliveredQuantity = x.DeliveredQuantity, Notes = x.Notes?.Trim()
            }).ToList();
            entry.Title = model.Title.Trim();
            entry.Notes = model.Notes?.Trim();
            entry.ReceivedByName = model.AssignedReceiverId is null ? model.ReceivedByName.Trim() :
                (await db.Users.AsNoTracking().SingleAsync(x => x.Id == model.AssignedReceiverId, ct)).FullName
                    ?? model.ReceivedByName.Trim();
            entry.AssignedReceiverId = model.AssignedReceiverId;
            entry.HandoverDate = Task12Rules.DateToUtc(model.HandoverDate);
            entry.Status = HandoverStatus.Draft;
            entry.RejectionReason = null;
            foreach (var check in entry.Checklist)
            {
                check.CheckStatus = ChecklistCheckStatus.Pending;
                check.CheckedById = null;
                check.CheckedAt = null;
                check.EvidenceNote = null;
            }
            Update(entry, access, previous, model.SupplementOfHandoverId.HasValue && !model.Id.HasValue
                ? "SupplementCreated" : model.Id.HasValue ? "Updated" : "Created", model.Reason);
            return (true, null);
        }, ct);

    public async Task<(bool Succeeded, string? Error)> CheckAsync(int id, List<ChecklistInput> items,
        Task12ActionViewModel model, string userId, CancellationToken ct = default) =>
        await Task12Transaction.RunAsync(db, logger, async () =>
        {
            var access = await Task12Access.LoadAsync(db, userId, ct);
            var entry = await LoadAsync(id, ct);
            var error = MutableError(entry, access, model);
            if (error is not null) return (false, error);
            if (items.Count is 0 or > 50 || items.Select(x => x.Id).Distinct().Count() != items.Count ||
                items.Any(x => !ProjectCostService.Valid(x) || !Enum.IsDefined(x.CheckStatus) ||
                    x.CheckStatus != ChecklistCheckStatus.Pending && !ProjectCostService.HasReason(x.EvidenceNote)))
                return (false, "Danh sách kiểm tra không hợp lệ hoặc thiếu minh chứng/lý do không áp dụng.");
            foreach (var item in items)
            {
                var check = entry!.Checklist.SingleOrDefault(x => x.Id == item.Id);
                if (check is null || !access!.CanCheck(check.Domain))
                    return (false, "Không có quyền kiểm tra mục thuộc chuyên môn khác.");
                check.CheckStatus = item.CheckStatus;
                check.EvidenceNote = item.EvidenceNote?.Trim();
                check.CheckedById = item.CheckStatus == ChecklistCheckStatus.Pending ? null : userId;
                check.CheckedAt = item.CheckStatus == ChecklistCheckStatus.Pending ? null : Now;
            }
            Update(entry!, access!, entry!.Status, "ChecklistChecked", model.Reason);
            return (true, null);
        }, ct);

    public async Task<(bool Succeeded, string? Error)> LinkDocumentAsync(int id, int versionId, string role,
        Task12ActionViewModel model, string userId, CancellationToken ct = default) =>
        await Task12Transaction.RunAsync(db, logger, async () =>
        {
            var access = await Task12Access.LoadAsync(db, userId, ct);
            var entry = await LoadAsync(id, ct);
            var error = MutableError(entry, access, model);
            if (error is not null) return (false, error);
            if (!CanAttach(entry!, access!) || !Task12Rules.DocumentRoles.Contains(role) &&
                !entry!.Checklist.Any(x => x.RequiredDocumentRole == role))
                return (false, "Không có quyền đính kèm hoặc vai trò tài liệu không thuộc mẫu.");
            var version = await costs.VisibleVersionAsync(versionId, entry!.ProjectId, access!, ct);
            if (version is null || entry.Documents.Any(x => x.DocumentVersionId == versionId && x.DocumentRole == role))
                return (false, "Hồ sơ phải được phê duyệt cùng dự án, có quyền xem và chưa liên kết.");
            entry.Documents.Add(new HandoverDocumentLink
            {
                DocumentVersionId = version.Id, ProjectDocumentId = version.DocumentId,
                DocumentRole = role, LinkedById = userId, LinkedAt = Now
            });
            Update(entry, access!, entry.Status, "DocumentLinked", model.Reason);
            return (true, null);
        }, ct);

    public async Task<(bool Succeeded, string? Error)> LinkInspectionAsync(int id, int inspectionId,
        Task12ActionViewModel model, string userId, CancellationToken ct = default) =>
        await Task12Transaction.RunAsync(db, logger, async () =>
        {
            var access = await Task12Access.LoadAsync(db, userId, ct);
            var entry = await LoadAsync(id, ct);
            var error = MutableError(entry, access, model);
            if (error is not null) return (false, error);
            if (!CanAttach(entry!, access!)) return (false, "Không có quyền liên kết nghiệm thu.");
            var inspection = await QualityAccess.ForScope(access!.Scope).Inspections(db.InspectionRequests.AsNoTracking())
                .SingleOrDefaultAsync(x => x.Id == inspectionId && x.ProjectId == entry!.ProjectId, ct);
            var scope = await Gate.ResolveAsync(entry!.ProjectId, entry.WorkItemId, ct);
            if (inspection is null || inspection.Result != InspectionResult.Passed || !inspection.AcceptedAt.HasValue ||
                !scope.Tasks.Any(x => x.Id == inspection.TaskId) || entry.Inspections.Any(x => x.InspectionRequestId == inspectionId))
                return (false, "Nghiệm thu phải Passed/Accepted trong phạm vi, có quyền xem và chưa liên kết.");
            entry.Inspections.Add(new HandoverInspectionLink { InspectionRequestId = inspectionId, LinkedById = userId, LinkedAt = Now });
            Update(entry, access, entry.Status, "InspectionLinked", model.Reason);
            return (true, null);
        }, ct);

    public async Task<(bool Succeeded, string? Error)> TransitionAsync(int id, string action,
        Task12ActionViewModel model, string userId, CancellationToken ct = default) =>
        await Task12Transaction.RunAsync(db, logger, async () =>
        {
            var access = await Task12Access.LoadAsync(db, userId, ct);
            var entry = await LoadAsync(id, ct);
            var error = MutableError(entry, access, model);
            if (error is not null) return (false, error);
            var previous = entry!.Status;
            if (action == "Submit")
            {
                if (entry.Status != HandoverStatus.Draft || !CanEdit(entry, access!) ||
                    !access!.CanCreateHandover(entry.HandoverType) || entry.AssignedReceiverId is null ||
                    !await ValidReceiverAsync(entry.AssignedReceiverId, entry.ProjectId, entry.HandoverType, ct))
                    return (false, "Chỉ được trình bản nháp hợp lệ, có bên nhận đang hoạt động đúng vai trò/phạm vi.");
                entry.Status = HandoverStatus.Submitted;
                entry.SubmittedAt = Now;
            }
            else if (action is "Accept" or "Reject")
            {
                if (!access!.CanAccept(entry) || entry.AssignedReceiverId is null ||
                    !await ValidReceiverAsync(entry.AssignedReceiverId, entry.ProjectId, entry.HandoverType, ct))
                    return (false, "Không có quyền tiếp nhận độc lập hoặc bên nhận không còn vai trò/phạm vi được phép.");
                if (action == "Reject")
                {
                    if (!ProjectCostService.HasReason(model.Reason)) return (false, "Từ chối bàn giao phải có lý do.");
                    entry.Status = HandoverStatus.Rejected;
                    entry.RejectionReason = model.Reason!.Trim();
                }
                else
                {
                    error = await Gate.ValidateAsync(entry, access, ct);
                    if (error is not null) return (false, error);
                    var actor = await db.Users.AsNoTracking().SingleAsync(x => x.Id == userId, ct);
                    entry.Status = HandoverStatus.Accepted;
                    entry.IsConfirmed = true;
                    entry.ConfirmedAt = Now;
                    entry.AcceptedById = userId;
                    entry.ReceiverOrganizationSnapshot = actor.OrganizationName;
                    entry.ReceiverRoleSnapshot = entry.HandoverType == HandoverType.ClientHandover ? RoleNames.ClientRepresentative :
                        new[] { RoleNames.Admin, RoleNames.ProjectDirector, RoleNames.ProjectManager, RoleNames.SiteManager, RoleNames.SupervisingEngineer }
                            .First(access.Has);
                }
            }
            else return (false, "Thao tác bàn giao không hợp lệ; sau Accepted hãy lập bản bổ sung có lý do.");
            Update(entry, access!, previous, action, model.Reason);
            return (true, null);
        }, ct);

    internal async Task<bool> CanViewAsync(ProjectHandover entry, Task12Access access, CancellationToken ct)
    {
        if (!access.CanViewProject(entry.ProjectId)) return false;
        if (access.IsManager || access.Has(RoleNames.SiteManager) || access.Has(RoleNames.SupervisingEngineer) ||
            access.IsClient && entry.HandoverType == HandoverType.ClientHandover ||
            access.Has(RoleNames.MaterialsStaff) && entry.Checklist.Any(x => x.Domain == ChecklistDomain.Materials)) return true;
        if (!access.Has(RoleNames.Worker)) return false;
        var scope = await Gate.ResolveAsync(entry.ProjectId, entry.WorkItemId, ct);
        var taskIds = scope.Tasks.Select(x => x.Id).ToArray();
        return await db.TaskAssignments.AnyAsync(x => x.UserId == access.UserId && taskIds.Contains(x.TaskId), ct);
    }

    private Task<ProjectHandover?> LoadAsync(int id, CancellationToken ct) =>
        db.ProjectHandovers.Include(x => x.Project).Include(x => x.Items).Include(x => x.Checklist).Include(x => x.Documents).ThenInclude(x => x.ProjectDocument)
            .Include(x => x.Inspections).ThenInclude(x => x.InspectionRequest).Include(x => x.History)
            .AsSplitQuery().SingleOrDefaultAsync(x => x.Id == id, ct);

    private async Task<bool> ValidReceiverAsync(string userId, int projectId, HandoverType type, CancellationToken ct)
    {
        var receiver = await Task12Access.LoadAsync(db, userId, ct);
        return receiver is not null && receiver.CanViewProject(projectId) &&
            (type == HandoverType.ClientHandover ? receiver.IsClient :
                receiver.IsManager || receiver.Has(RoleNames.SiteManager) || receiver.Has(RoleNames.SupervisingEngineer));
    }

    private static bool CanEdit(ProjectHandover entry, Task12Access access) => access.IsManager ||
        entry.HandedOverById == access.UserId && access.CanCreateHandover(entry.HandoverType);
    private static bool CanAttach(ProjectHandover entry, Task12Access access) => CanEdit(entry, access) ||
        access.Has(RoleNames.SupervisingEngineer);
    private static string? MutableError(ProjectHandover? entry, Task12Access? access, Task12ActionViewModel model)
    {
        if (entry is null || access is null || !access.CanWrite(entry.ProjectId))
            return "Không có quyền xử lý bàn giao trong dự án này.";
        if (entry.Status is null or HandoverStatus.Accepted) return "Bản legacy/đã tiếp nhận chỉ đọc; hãy lập biên bản bổ sung.";
        if (!ProjectCostService.Valid(model) || entry.RowVersion != model.RowVersion) return Task12Rules.Conflict;
        return access.IsAdmin && !ProjectCostService.HasReason(model.Reason) ? "Quản trị viên phải ghi lý do ngoại lệ." : null;
    }

    private void Update(ProjectHandover entry, Task12Access access, HandoverStatus? previous, string action, string? reason)
    {
        entry.RowVersion = Guid.NewGuid();
        entry.UpdatedById = access.UserId;
        entry.UpdatedAt = Now;
        entry.History.Add(new HandoverHistory
        {
            ActionType = action, FromStatus = previous?.ToString(), ToStatus = entry.Status?.ToString(),
            Reason = reason?.Trim(), ActorId = access.UserId, ActorNameSnapshot = access.Name, CreatedAt = Now
        });
    }
}
