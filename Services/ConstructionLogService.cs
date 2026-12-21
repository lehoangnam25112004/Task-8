using System.Security.Claims;
using System.Text;
using System.Text.Json;
using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.Services.Interfaces;
using ConstructionProjectManagement.ViewModels;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Task = System.Threading.Tasks.Task;

namespace ConstructionProjectManagement.Services;

public sealed class ConstructionLogService : IConstructionLogService
{
    private const long MaximumFileSize = 10 * 1024 * 1024;
    private const int MaximumEvidenceFiles = 20;
    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);
    private static readonly HashSet<string> AllowedExtensions =
        [".jpg", ".jpeg", ".png", ".webp", ".pdf"];
    private static readonly HashSet<string> MainEditorRoles =
        [RoleNames.ProjectManager, RoleNames.SiteManager, RoleNames.SupervisingEngineer];
    private static readonly HashSet<string> Shifts = ["Ca ngày", "Ca đêm", "Tăng ca"];
    private static readonly HashSet<string> WeatherConditions =
        ["Nắng", "Râm mát", "Mưa nhẹ", "Mưa lớn ngừng thi công", "Gió mạnh"];
    private static readonly HashSet<string> ActivityStatuses = ["Completed", "InProgress", "Paused"];
    private static readonly HashSet<string> EquipmentConditions = ["Hoạt động tốt", "Giảm công suất", "Hỏng dừng ca"];
    private static readonly HashSet<string> MaterialUsages = ["Tiêu thụ thi công", "Tiếp nhận tại bãi", "Hao hụt / Không đạt"];

    private readonly ApplicationDbContext dbContext;
    private readonly IWebHostEnvironment environment;
    private readonly IConstructionLogAccessService accessService;
    private readonly IProjectDocumentService documentService;
    private readonly TimeProvider clock;

    public ConstructionLogService(ApplicationDbContext dbContext, IWebHostEnvironment environment)
        : this(dbContext, environment, new ConstructionLogAccessService(dbContext),
            new ProjectDocumentService(dbContext, environment), TimeProvider.System)
    {
    }

    public ConstructionLogService(
        ApplicationDbContext dbContext,
        IWebHostEnvironment environment,
        IConstructionLogAccessService accessService,
        IProjectDocumentService documentService,
        TimeProvider clock)
    {
        this.dbContext = dbContext;
        this.environment = environment;
        this.accessService = accessService;
        this.documentService = documentService;
        this.clock = clock;
    }

    public async Task<ConstructionLogPageViewModel> GetPagedLogsAsync(
        ClaimsPrincipal user, ConstructionLogFilterViewModel filter,
        CancellationToken cancellationToken = default)
    {
        var projectIds = await accessService.GetAccessibleProjectIdsAsync(user, cancellationToken);
        var roles = await accessService.GetRolesAsync(user, cancellationToken);
        var userId = GetUserId(user);
        IQueryable<ConstructionLog> query = dbContext.ConstructionLogs.AsNoTracking()
            .Where(log => projectIds.Contains(log.ProjectId));

        if (roles.Contains(RoleNames.ClientRepresentative))
            query = query.Where(log => log.Status == ConstructionLogStatus.Submitted ||
                log.Status == ConstructionLogStatus.Confirmed || log.Status == ConstructionLogStatus.Locked);

        if (roles.Contains(RoleNames.Worker) &&
            !roles.Overlaps([RoleNames.Admin, RoleNames.ProjectDirector, RoleNames.ProjectManager,
                RoleNames.SiteManager, RoleNames.SupervisingEngineer, RoleNames.MaterialsStaff]))
        {
            var employeeIds = dbContext.Employees.AsNoTracking()
                .Where(employee => employee.UserId == userId && employee.IsActive)
                .Select(employee => employee.Id);
            query = query.Where(log => log.CreatedById == userId ||
                log.Workforces.Any(row =>
                    (row.EmployeeId.HasValue && employeeIds.Contains(row.EmployeeId.Value)) ||
                    (row.ConstructionTeamId.HasValue && dbContext.TeamMembers.Any(member =>
                        member.TeamId == row.ConstructionTeamId.Value && member.IsActive &&
                        !member.LeftAt.HasValue && employeeIds.Contains(member.EmployeeId)))));
        }

        if (filter.ProjectId.HasValue)
            query = query.Where(log => log.ProjectId == filter.ProjectId.Value);
        if (filter.FromDate.HasValue)
            query = query.Where(log => log.LogDate >= filter.FromDate.Value.Date);
        if (filter.ToDate.HasValue)
            query = query.Where(log => log.LogDate < filter.ToDate.Value.Date.AddDays(1));
        if (filter.Status.HasValue)
            query = query.Where(log => log.Status == filter.Status.Value);
        if (!string.IsNullOrWhiteSpace(filter.ShiftName))
            query = filter.ShiftName == "Ca ngày"
                ? query.Where(log => log.ShiftName == "Ca ngày" || log.ShiftName == null || log.ShiftName.Trim() == "")
                : query.Where(log => log.ShiftName == filter.ShiftName);
        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var term = filter.Search.Trim();
            query = query.Where(log =>
                (log.LogCode != null && log.LogCode.Contains(term)) ||
                (log.SiteArea != null && log.SiteArea.Contains(term)) ||
                (log.WorkPerformed != null && log.WorkPerformed.Contains(term)) ||
                (log.CreatedBy.FullName != null && log.CreatedBy.FullName.Contains(term)) ||
                log.CreatedBy.Email!.Contains(term));
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var page = Math.Max(1, filter.Page);
        const int pageSize = 20;
        var logs = await query
            .Include(log => log.Project)
            .Include(log => log.CreatedBy)
            .Include(log => log.Equipment)
            .Include(log => log.Activities)
            .Include(log => log.Workforces)
            .Include(log => log.Equipments)
            .Include(log => log.Materials)
            .Include(log => log.Attachments)
            .AsSplitQuery()
            .OrderByDescending(log => log.LogDate)
            .ThenByDescending(log => log.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);
        var projects = await dbContext.Projects.AsNoTracking()
            .Where(project => projectIds.Contains(project.Id))
            .OrderBy(project => project.ProjectCode)
            .ToListAsync(cancellationToken);
        var editableLogIds = new HashSet<int>();
        foreach (var log in logs)
        {
            if (userId is not null)
                await FilterDocumentAttachmentsAsync(log, userId, roles, cancellationToken);
            if (await accessService.CanEditLogAsync(user, log, cancellationToken))
                editableLogIds.Add(log.Id);
        }
        var canCreate = false;
        if (!roles.Contains(RoleNames.ClientRepresentative))
            foreach (var project in projects)
                if (await accessService.CanCreateLogAsync(user, project.Id, cancellationToken))
                {
                    canCreate = true;
                    break;
                }

        filter.Page = page;
        return new ConstructionLogPageViewModel
        {
            Logs = logs,
            Projects = projects,
            Filter = filter,
            TotalCount = totalCount,
            EditableLogIds = editableLogIds,
            CanCreate = canCreate
        };
    }

    public async Task<ConstructionLog?> GetLogDetailsAsync(
        ClaimsPrincipal user, int id, CancellationToken cancellationToken = default)
    {
        var log = await dbContext.ConstructionLogs.AsNoTracking()
            .Include(item => item.Project)
            .Include(item => item.CreatedBy)
            .Include(item => item.Equipment)
            .Include(item => item.Activities).ThenInclude(item => item.Task)
            .Include(item => item.Activities).ThenInclude(item => item.WorkItem)
            .Include(item => item.Workforces).ThenInclude(item => item.ConstructionTeam)
            .Include(item => item.Workforces).ThenInclude(item => item.Employee)
                .ThenInclude(item => item!.User)
            .Include(item => item.Equipments).ThenInclude(item => item.Equipment)
            .Include(item => item.Equipments).ThenInclude(item => item.EquipmentAssignment)
            .Include(item => item.Materials).ThenInclude(item => item.Material)
            .Include(item => item.Attachments).ThenInclude(item => item.UploadedBy)
            .Include(item => item.Histories).ThenInclude(item => item.Actor)
            .AsSplitQuery()
            .SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (log is null || !await accessService.CanViewLogAsync(user, log, cancellationToken))
            return null;
        var roles = await accessService.GetRolesAsync(user, cancellationToken);
        var userId = GetUserId(user)!;
        await FilterDocumentAttachmentsAsync(log, userId, roles, cancellationToken);
        return log;
    }

    private async Task FilterDocumentAttachmentsAsync(
        ConstructionLog log, string userId, IReadOnlySet<string> roles, CancellationToken cancellationToken)
    {
        foreach (var attachment in log.Attachments.Where(item => item.ProjectDocumentId.HasValue).ToList())
        {
            var document = await GetAccessibleDocumentAsync(userId, roles, log.ProjectId,
                attachment.ProjectDocumentId!.Value, cancellationToken);
            if (document is null)
                log.Attachments.Remove(attachment);
            else
            {
                var version = document.Versions.Single(item => item.IsCurrent);
                attachment.FileName = version.OriginalFileName;
                attachment.ContentType = version.ContentType;
            }
        }
    }

    public async Task<IReadOnlyCollection<ConstructionLogSelectOption>> GetAvailableProjectDocumentsAsync(
        ClaimsPrincipal user, CancellationToken cancellationToken = default)
    {
        var userId = GetUserId(user);
        if (userId is null || !await accessService.IsActiveUserAsync(user, cancellationToken))
            return [];
        var roles = await accessService.GetRolesAsync(user, cancellationToken);
        var projectIds = await accessService.GetAccessibleProjectIdsAsync(user, cancellationToken);
        var documents = await documentService.GetVisibleAsync(userId, roles.Contains(RoleNames.Admin), cancellationToken);
        var options = new List<ConstructionLogSelectOption>();
        foreach (var document in documents.Where(item => item.ProjectId.HasValue && projectIds.Contains(item.ProjectId.Value)))
        {
            var accessible = await GetAccessibleDocumentAsync(userId, roles, document.ProjectId!.Value,
                document.Id, cancellationToken);
            if (accessible is not null)
                options.Add(new ConstructionLogSelectOption(accessible.Id,
                    $"{accessible.DocumentCode} - {accessible.Title}", null, accessible.ProjectId!.Value));
        }
        return options;
    }

    public async Task<ConstructionLogSaveResult> SaveDraftAsync(
        ClaimsPrincipal user, ConstructionLogEditViewModel model,
        CancellationToken cancellationToken = default)
    {
        var userId = GetUserId(user);
        if (userId is null || !await accessService.IsActiveUserAsync(user, cancellationToken))
            return Failure("Tài khoản không còn hoạt động.");

        var roles = await accessService.GetRolesAsync(user, cancellationToken);
        if (roles.Contains(RoleNames.ClientRepresentative))
            return Failure("Đại diện khách hàng không được tạo hoặc sửa nhật ký.");

        var isNew = model.Id == 0;
        var isMaterialsOnly = roles.Contains(RoleNames.MaterialsStaff) &&
            !roles.Overlaps([RoleNames.ProjectManager, RoleNames.SiteManager, RoleNames.SupervisingEngineer]);
        var isWorkerOnly = roles.Contains(RoleNames.Worker) &&
            !roles.Overlaps([RoleNames.ProjectManager, RoleNames.SiteManager, RoleNames.SupervisingEngineer,
                RoleNames.MaterialsStaff]);
        var log = isNew
            ? null
            : await dbContext.ConstructionLogs
                .Include(item => item.Activities).Include(item => item.Workforces)
                .Include(item => item.Equipments).Include(item => item.Materials)
                .Include(item => item.Attachments)
                .SingleOrDefaultAsync(item => item.Id == model.Id, cancellationToken);
        if (!isNew && log is null)
            return Failure("Không tìm thấy nhật ký.");
        if (isNew
                ? !await accessService.CanCreateLogAsync(user, model.ProjectId, cancellationToken)
                : !await accessService.CanEditLogAsync(user, log!, cancellationToken))
            return Failure("Bạn không có quyền tạo hoặc chỉnh sửa nhật ký này.");

        var projectId = isNew ? model.ProjectId : log!.ProjectId;
        if (!isNew && model.ProjectId != projectId)
            return Failure("Không thể chuyển nhật ký sang dự án khác.");
        var project = await dbContext.Projects.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == projectId, cancellationToken);
        if (project is null || project.IsArchived ||
            project.Status is ProjectStatus.Completed or ProjectStatus.Cancelled)
            return Failure("Dự án đã đóng hoặc lưu trữ; nhật ký chỉ được xem.");

        var now = clock.GetUtcNow();
        var localToday = now.ToOffset(VietnamOffset).Date;
        var logDate = model.LogDate.Date;
        if (logDate > localToday)
            return Failure("Không thể lập nhật ký cho ngày trong tương lai theo giờ Việt Nam.");

        var late = IsLate(logDate, now);
        if (!isMaterialsOnly && late && string.IsNullOrWhiteSpace(model.LateReason))
            return Failure("Nhật ký lập muộn quá 24 giờ kể từ cuối ngày thi công; vui lòng nhập lý do.");
        if (!isMaterialsOnly && (!isWorkerOnly || isNew) &&
            (string.IsNullOrWhiteSpace(model.Weather) || string.IsNullOrWhiteSpace(model.WorkPerformed)))
            return Failure("Vui lòng nhập thời tiết và công việc đã thực hiện.");
        if (isWorkerOnly && !isNew && string.IsNullOrWhiteSpace(model.WorkPerformed))
            return Failure("Vui lòng nhập công việc đã thực hiện.");
        if (model.EvidenceFiles.Count > MaximumEvidenceFiles)
            return Failure($"Mỗi nhật ký chỉ được tải tối đa {MaximumEvidenceFiles} tệp trong một lần.");

        var canEditGeneral = !isMaterialsOnly && (!isWorkerOnly || isNew);
        var canEditActivities = !isMaterialsOnly;
        var canEditWorkforces = !isMaterialsOnly;
        var canEditEquipments = !isMaterialsOnly && !isWorkerOnly;
        var canEditMaterials = !isWorkerOnly;
        var canAddFiles = !isMaterialsOnly;

        if (!canAddFiles && (model.ProjectDocumentIds.Count > 0 ||
            model.RemovedAttachmentIds.Count > 0 || model.RemoveLegacyAttachment))
            return Failure("Bạn không có quyền thay đổi minh chứng.");
        if (isNew && (model.RemovedAttachmentIds.Count > 0 || model.RemoveLegacyAttachment))
            return Failure("Minh chứng cần gỡ không tồn tại.");
        var removals = new List<ConstructionLogAttachment>();
        foreach (var id in model.RemovedAttachmentIds.Distinct())
        {
            var attachment = log?.Attachments.SingleOrDefault(item => item.Id == id);
            if (attachment is null || attachment.ProjectDocumentId.HasValue &&
                await GetAccessibleDocumentAsync(userId, roles, projectId,
                    attachment.ProjectDocumentId.Value, cancellationToken) is null)
                return Failure("Minh chứng cần gỡ không tồn tại hoặc bạn không có quyền truy cập.");
            removals.Add(attachment);
        }
        if (model.RemoveLegacyAttachment && string.IsNullOrWhiteSpace(log?.AttachmentStorageName))
            return Failure("Minh chứng cũ cần gỡ không tồn tại.");
        var documentsToAdd = new List<ProjectDocument>();
        foreach (var id in model.ProjectDocumentIds.Distinct())
        {
            var document = await GetAccessibleDocumentAsync(userId, roles, projectId, id, cancellationToken);
            if (document is null || document.IsArchived)
                return Failure("Tài liệu không thuộc dự án hoặc bạn không có quyền truy cập.");
            if (log?.Attachments.Any(item => item.ProjectDocumentId == id && !removals.Contains(item)) == true)
                return Failure("Tài liệu này đã được liên kết với nhật ký.");
            documentsToAdd.Add(document);
        }

        var activeActivities = canEditActivities ? model.Activities : [];
        var activeWorkforces = canEditWorkforces ? model.Workforces : [];
        var activeEquipments = canEditEquipments ? model.Equipments : [];
        var activeMaterials = canEditMaterials ? model.Materials : [];
        var materialIds = new HashSet<int>();
        foreach (var row in activeMaterials.Where(row => row.Id.HasValue))
        {
            var original = log?.Materials.SingleOrDefault(item => item.Id == row.Id);
            if (original is null || !materialIds.Add(original.Id))
                return Failure("Dòng vật tư không tồn tại trong nhật ký hoặc bị trùng.");
            if (row.MaterialTransactionId.HasValue && row.MaterialTransactionId != original.MaterialTransactionId)
                return Failure("Không thể thay đổi giao dịch của dòng vật tư đã lưu.");
            if (original.MaterialTransactionId.HasValue && row.MaterialId != original.MaterialId)
                return Failure("Không thể thay đổi vật tư của dòng đã liên kết giao dịch; hãy xóa dòng và thêm dòng mới.");
            row.MaterialTransactionId = original.MaterialTransactionId;
        }
        if (canEditGeneral &&
            (!IsAllowed(model.ShiftName, Shifts, log?.ShiftName, allowEmpty: true) ||
             !IsAllowed(model.WeatherCondition, WeatherConditions, log?.WeatherCondition, allowEmpty: true)))
            return Failure("Ca làm việc hoặc loại thời tiết không hợp lệ.");
        if (activeActivities.Where(HasActivityContent).Any(row =>
                !IsAllowed(row.ExecutionStatus, ActivityStatuses,
                    log?.Activities.Select(item => item.ExecutionStatus))) ||
            activeEquipments.Where(row => row.EquipmentId > 0).Any(row =>
                !IsAllowed(row.ConditionStatus, EquipmentConditions,
                    log?.Equipments.Select(item => item.ConditionStatus))) ||
            activeMaterials.Where(HasMaterialContent).Any(row =>
                !IsAllowed(row.UsageType, MaterialUsages,
                    log?.Materials.Select(item => item.UsageType))))
            return Failure("Trạng thái công việc, tình trạng thiết bị hoặc loại vật tư không hợp lệ.");
        var workerScope = isWorkerOnly
            ? await LoadWorkerScopeAsync(userId, projectId, cancellationToken)
            : null;
        if (workerScope is not null && activeWorkforces.Any(row =>
                HasWorkforceContent(row) &&
                !IsWorkerWorkforce(row, workerScope.EmployeeIds, workerScope.TeamIds)))
            return Failure("Công nhân chỉ được cập nhật nhân lực thuộc tổ/nhân sự của mình.");

        var validationError = await ValidateReferencesAsync(
            projectId, activeActivities, activeWorkforces, activeEquipments, activeMaterials, cancellationToken);
        if (validationError is not null)
            return Failure(validationError);
        await PopulateWorkforceSnapshotsAsync(activeWorkforces, log?.Workforces, cancellationToken);
        var legacyEquipment = canEditEquipments
            ? await ValidateLegacyEquipmentAsync(userId, projectId, log, model.EquipmentId, cancellationToken)
            : (Error: (string?)null, PreserveExisting: false);
        if (legacyEquipment.Error is not null)
            return Failure(legacyEquipment.Error);

        var uploads = new List<(IFormFile File, string? Caption, bool Legacy)>();
        if (canAddFiles && model.Attachment is { Length: > 0 } legacyAttachment)
            uploads.Add((legacyAttachment, null, true));
        if (canAddFiles)
            uploads.AddRange(model.EvidenceFiles.Select((file, index) => (file, index))
                .Where(item => item.file.Length > 0)
                .Select(item => (item.file,
                    item.index < model.EvidenceCaptions.Count ? model.EvidenceCaptions[item.index] : null,
                    false)));

        foreach (var upload in uploads)
        {
            var validation = await ValidateUploadAsync(upload.File, cancellationToken);
            if (validation is not null)
                return Failure(validation);
        }

        var normalizedShift = string.IsNullOrWhiteSpace(model.ShiftName) ? "Ca ngày" : model.ShiftName.Trim();
        var duplicate = await dbContext.ConstructionLogs.AsNoTracking().AnyAsync(item =>
            item.ProjectId == projectId && item.LogDate == logDate && item.SiteArea == model.SiteArea &&
            (item.ShiftName == normalizedShift || normalizedShift == "Ca ngày" &&
                (item.ShiftName == null || item.ShiftName.Trim() == "")) &&
            item.Id != model.Id, cancellationToken);
        var writtenFiles = new List<string>();
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            if (isNew)
            {
                log = new ConstructionLog
                {
                    ProjectId = projectId,
                    CreatedById = userId,
                    CreatedAt = DateTime.UtcNow,
                    Status = ConstructionLogStatus.Draft,
                    RowVersion = 1
                };
                dbContext.ConstructionLogs.Add(log);
            }
            else
            {
                if (model.RowVersion != log!.RowVersion)
                    return Failure("Bản ghi đã được người khác cập nhật. Tải lại dữ liệu mới nhất rồi thử lại.");
                dbContext.Entry(log).Property(item => item.RowVersion).OriginalValue = model.RowVersion;
                log.RowVersion = checked(model.RowVersion + 1);
                log.UpdatedById = userId;
                log.UpdatedAt = DateTime.UtcNow;
            }

            var previousStatus = log!.Status;
            var beforeSnapshot = isNew ? null : Snapshot(log);
            if (canEditGeneral)
            {
                log.LogDate = logDate;
                log.Weather = model.Weather.Trim();
                log.WeatherCondition = TrimToNull(model.WeatherCondition);
                log.ShiftName = normalizedShift;
                log.SiteArea = TrimToNull(model.SiteArea);
                log.Workforce = TrimToNull(model.Workforce);
                log.WorkPerformed = model.WorkPerformed.Trim();
                log.EquipmentUsed = TrimToNull(model.EquipmentUsed);
                log.Issues = TrimToNull(model.Issues);
                log.LateReason = late ? model.LateReason!.Trim() : TrimToNull(model.LateReason);
                log.IsLateEntry = late;
            }
            else if (isWorkerOnly)
            {
                log.Workforce = TrimToNull(model.Workforce);
                log.WorkPerformed = model.WorkPerformed.Trim();
            }
            if (isMaterialsOnly)
            {
                log.MaterialsUsed = TrimToNull(model.MaterialsUsed);
            }
            else if (canEditGeneral)
            {
                log.MaterialsUsed = TrimToNull(model.MaterialsUsed);
            }

            if (canEditEquipments)
            {
                log.EquipmentId = legacyEquipment.PreserveExisting ? log.EquipmentId : model.EquipmentId;
                ReplaceRows(log.Activities, activeActivities, ToEntity);
                ReplaceRows(log.Workforces, activeWorkforces, ToEntity);
                ReplaceRows(log.Equipments, activeEquipments, ToEntity);
                ReplaceRows(log.Materials, activeMaterials, ToEntity);
            }
            else
            {
                if (canEditActivities)
                    ReplaceRows(log.Activities, activeActivities, ToEntity);
                if (canEditWorkforces)
                {
                    if (workerScope is null)
                        ReplaceRows(log.Workforces, activeWorkforces, ToEntity);
                    else
                        ReplaceWorkerWorkforces(log.Workforces, activeWorkforces, workerScope.EmployeeIds,
                            workerScope.TeamIds);
                }
                if (canEditMaterials)
                    ReplaceRows(log.Materials, activeMaterials, ToEntity);
            }

            var removedEvidence = removals.Select(item => new
            {
                item.Id,
                StorageName = item.ProjectDocumentId is null ? item.StorageName : null
            }).ToList();
            var removedLegacyStorage = model.RemoveLegacyAttachment ? log.AttachmentStorageName : null;
            foreach (var attachment in removals)
                dbContext.ConstructionLogAttachments.Remove(attachment);
            if (model.RemoveLegacyAttachment)
            {
                log.AttachmentFileName = null;
                log.AttachmentStorageName = null;
            }
            foreach (var upload in uploads)
                await SaveUploadAsync(log, upload.File, upload.Caption, upload.Legacy, userId, writtenFiles,
                    cancellationToken);
            foreach (var document in documentsToAdd)
            {
                var version = document.Versions.Single(item => item.IsCurrent);
                log.Attachments.Add(new ConstructionLogAttachment
                {
                    ProjectDocumentId = document.Id,
                    FileName = version.OriginalFileName,
                    StorageName = version.StoredFileName,
                    ContentType = version.ContentType,
                    FileSize = version.FileSize,
                    UploadedById = userId
                });
            }

            if (isNew)
            {
                await dbContext.SaveChangesAsync(cancellationToken);
                log.LogCode = await GenerateLogCodeAsync(
                    project.ProjectCode, projectId, logDate, log.Id, cancellationToken);
            }
            var action = isNew ? "Created" : "Updated";
            var summary = isNew ? "Đã tạo bản nháp nhật ký thi công." : "Đã cập nhật bản nháp nhật ký thi công.";
            dbContext.ConstructionLogHistories.Add(CreateHistory(log, userId, action, previousStatus,
                previousStatus, summary, model.LateReason, beforeSnapshot));
            if (removedEvidence.Count > 0 || removedLegacyStorage is not null)
            {
                var removalHistory = CreateHistory(log, userId, "AttachmentUnlinked", previousStatus,
                    previousStatus, "Đã gỡ liên kết minh chứng; tệp gốc được giữ lại.", null);
                removalHistory.SnapshotJson = JsonSerializer.Serialize(new
                {
                    Attachments = removedEvidence,
                    LegacyStorageName = removedLegacyStorage
                });
                dbContext.ConstructionLogHistories.Add(removalHistory);
            }
            await dbContext.SaveChangesAsync(cancellationToken);

            if (!isNew && string.IsNullOrWhiteSpace(log.LogCode))
            {
                log.LogCode = await GenerateLogCodeAsync(project.ProjectCode, projectId, logDate, log.Id, cancellationToken);
                await dbContext.SaveChangesAsync(cancellationToken);
            }
            await transaction.CommitAsync(cancellationToken);
            return new ConstructionLogSaveResult(true, Warning: duplicate
                ? "Đã lưu. Đã có nhật ký cùng dự án, ngày, khu vực và ca; hãy kiểm tra tránh trùng lặp."
                : null);
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync(cancellationToken);
            CleanupFiles(writtenFiles);
            return Failure("Bản ghi vừa được người khác cập nhật. Tải lại dữ liệu mới nhất rồi thử lại.");
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            CleanupFiles(writtenFiles);
            throw;
        }
    }

    public async Task<ConstructionLogSaveResult> TransitionStatusAsync(
        ClaimsPrincipal user, int logId, LogWorkflowAction action, string? reason,
        CancellationToken cancellationToken = default)
    {
        var userId = GetUserId(user);
        if (userId is null || !await accessService.IsActiveUserAsync(user, cancellationToken))
            return Failure("Tài khoản không còn hoạt động.");

        var log = await dbContext.ConstructionLogs
            .SingleOrDefaultAsync(item => item.Id == logId, cancellationToken);
        if (log is null || !await accessService.CanViewLogAsync(user, log, cancellationToken))
            return Failure("Không tìm thấy nhật ký hoặc bạn không có quyền truy cập.");

        var roles = await accessService.GetRolesAsync(user, cancellationToken);
        var fromStatus = log.Status;
        var beforeSnapshot = Snapshot(log);
        var toStatus = fromStatus;
        var historyAction = string.Empty;
        var summary = string.Empty;
        var cleanedReason = TrimToNull(reason);
        switch (action)
        {
            case LogWorkflowAction.Submit:
                if (!await accessService.CanSubmitLogAsync(user, log, cancellationToken) ||
                    fromStatus is not (ConstructionLogStatus.Draft or ConstructionLogStatus.RevisionRequired))
                    return Failure("Nhật ký không ở trạng thái có thể gửi hoặc bạn không có quyền gửi.");
                var now = clock.GetUtcNow();
                if (log.LogDate.Date > now.ToOffset(VietnamOffset).Date)
                    return Failure("Không thể gửi nhật ký cho ngày trong tương lai theo giờ Việt Nam.");
                if (IsLate(log.LogDate, now) && string.IsNullOrWhiteSpace(log.LateReason))
                    return Failure("Vui lòng nhập lý do lập muộn trước khi gửi nhật ký.");
                log.IsLateEntry = IsLate(log.LogDate, now);
                toStatus = ConstructionLogStatus.Submitted;
                historyAction = "Submitted";
                summary = "Đã gửi nhật ký thi công để kiểm tra.";
                break;
            case LogWorkflowAction.RequestRevision:
                if (fromStatus != ConstructionLogStatus.Submitted ||
                    !await accessService.CanReviewOrConfirmAsync(user, log, cancellationToken) ||
                    !(roles.Contains(RoleNames.ClientRepresentative) ||
                      roles.Overlaps([RoleNames.ProjectDirector, RoleNames.ProjectManager, RoleNames.SupervisingEngineer])))
                    return Failure("Chỉ có thể yêu cầu chỉnh sửa nhật ký đang chờ kiểm tra.");
                if (string.IsNullOrWhiteSpace(cleanedReason))
                    return Failure("Vui lòng nhập lý do yêu cầu chỉnh sửa.");
                toStatus = ConstructionLogStatus.RevisionRequired;
                historyAction = "RevisionRequested";
                summary = "Đã yêu cầu chỉnh sửa nhật ký thi công.";
                break;
            case LogWorkflowAction.Confirm:
                if (fromStatus != ConstructionLogStatus.Submitted ||
                    roles.Contains(RoleNames.ClientRepresentative) ||
                    !roles.Overlaps([RoleNames.ProjectDirector, RoleNames.ProjectManager, RoleNames.SupervisingEngineer]) ||
                    !await accessService.CanReviewOrConfirmAsync(user, log, cancellationToken))
                    return Failure("Bạn không có quyền xác nhận nhật ký đang chờ kiểm tra.");
                if (log.CreatedById == userId)
                    return Failure("Người lập không được tự xác nhận nhật ký của mình.");
                toStatus = ConstructionLogStatus.Confirmed;
                log.ConfirmedById = userId;
                log.ConfirmedAt = DateTime.UtcNow;
                historyAction = "Confirmed";
                summary = "Đã xác nhận nhật ký thi công tại hiện trường.";
                break;
            case LogWorkflowAction.ApproveLock:
                if (fromStatus != ConstructionLogStatus.Confirmed ||
                    !await accessService.CanApproveAndLockAsync(user, log, cancellationToken))
                    return Failure("Chỉ nhật ký đã xác nhận mới được phê duyệt và khóa.");
                if (log.CreatedById == userId)
                    return Failure("Người lập không được tự phê duyệt nhật ký của mình.");
                toStatus = ConstructionLogStatus.Locked;
                log.ApprovedById = userId;
                log.ApprovedAt = DateTime.UtcNow;
                historyAction = "ApprovedLocked";
                summary = "Đã phê duyệt và khóa hồ sơ nhật ký.";
                break;
            case LogWorkflowAction.Reopen:
                if (fromStatus != ConstructionLogStatus.Locked ||
                    !await accessService.CanReopenAsync(user, log, cancellationToken))
                    return Failure("Bạn không có quyền mở lại nhật ký đã khóa.");
                if (string.IsNullOrWhiteSpace(cleanedReason))
                    return Failure("Vui lòng nhập lý do mở lại nhật ký.");
                toStatus = ConstructionLogStatus.RevisionRequired;
                historyAction = "Reopened";
                summary = "Đã mở lại hồ sơ nhật ký để chỉnh sửa.";
                break;
            default:
                return Failure("Thao tác trạng thái không hợp lệ.");
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            dbContext.Entry(log).Property(item => item.RowVersion).OriginalValue = log.RowVersion;
            log.Status = toStatus;
            log.RowVersion = checked(log.RowVersion + 1);
            log.UpdatedById = userId;
            log.UpdatedAt = DateTime.UtcNow;
            dbContext.ConstructionLogHistories.Add(CreateHistory(
                log, userId, historyAction, fromStatus, toStatus, summary, cleanedReason, beforeSnapshot));
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new ConstructionLogSaveResult(true);
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync(cancellationToken);
            return Failure("Nhật ký vừa được người khác cập nhật. Tải lại dữ liệu mới nhất rồi thử lại.");
        }
    }

    public async Task<ConstructionLogFileResult?> GetAttachmentFileAsync(
        ClaimsPrincipal user, int logId, int? attachmentId, bool download,
        CancellationToken cancellationToken = default)
    {
        var log = await dbContext.ConstructionLogs.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == logId, cancellationToken);
        if (log is null || !await accessService.CanViewLogAsync(user, log, cancellationToken))
            return null;

        string? storageName;
        string fileName;
        string contentType;
        if (attachmentId.HasValue)
        {
            var attachment = await dbContext.ConstructionLogAttachments.AsNoTracking()
                .SingleOrDefaultAsync(item =>
                    item.Id == attachmentId.Value && item.ConstructionLogId == logId, cancellationToken);
            if (attachment is null)
                return null;
            if (attachment.ProjectDocumentId.HasValue)
            {
                var userId = GetUserId(user)!;
                var roles = await accessService.GetRolesAsync(user, cancellationToken);
                if (await GetAccessibleDocumentAsync(userId, roles, log.ProjectId,
                        attachment.ProjectDocumentId.Value, cancellationToken) is null)
                    return null;
                var result = await documentService.GetFileAsync(attachment.ProjectDocumentId.Value, null,
                    userId, roles.Contains(RoleNames.Admin), preview: !download, cancellationToken);
                return result.FilePath is null || result.Version is null || result.Document?.ProjectId != log.ProjectId ||
                    (RequiresApprovedDocument(roles) &&
                     (result.Document.ApprovalStatus != DocumentApprovalStatus.Approved ||
                      result.Version.ApprovalStatus != DocumentApprovalStatus.Approved))
                    ? null
                    : new ConstructionLogFileResult(result.FilePath,
                        Path.GetFileName(result.Version.OriginalFileName), result.Version.ContentType);
            }
            storageName = attachment.StorageName;
            fileName = attachment.FileName;
            contentType = attachment.ContentType;
        }
        else
        {
            storageName = log.AttachmentStorageName;
            fileName = log.AttachmentFileName ?? "attachment";
            contentType = ContentTypeFromExtension(Path.GetExtension(fileName));
        }

        if (string.IsNullOrWhiteSpace(storageName))
            return null;
        var directory = Path.GetFullPath(Path.Combine(environment.ContentRootPath, "App_Data", "ConstructionLogs"));
        var path = Path.GetFullPath(Path.Combine(directory, Path.GetFileName(storageName)));
        if (!path.StartsWith(directory + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ||
            !File.Exists(path))
            return null;
        return new ConstructionLogFileResult(path, Path.GetFileName(fileName), contentType);
    }

    public async Task<(bool Succeeded, string? Error)> SaveAsync(
        ConstructionLogEditViewModel model, string userId,
        CancellationToken cancellationToken = default)
    {
        var projectExists = await dbContext.Projects.AnyAsync(
            project => project.Id == model.ProjectId && !project.IsArchived, cancellationToken);
        if (!projectExists)
            return (false, "Dự án không hợp lệ.");

        var existingLog = model.Id == 0 ? null : await dbContext.ConstructionLogs
            .SingleOrDefaultAsync(item => item.Id == model.Id, cancellationToken)
            ?? throw new InvalidOperationException("Không tìm thấy nhật ký.");
        var equipmentId = model.EquipmentId;
        var actor = equipmentId.HasValue || existingLog?.EquipmentId is not null
            ? await EquipmentActorContext.LoadAsync(dbContext, userId, cancellationToken)
            : null;
        if (existingLog?.EquipmentId is not null && (actor is null || !actor.CanViewProject(existingLog.ProjectId)))
        {
            if (model.ProjectId != existingLog.ProjectId || equipmentId.HasValue)
                return (false, "Bạn không có quyền thay đổi dự án hoặc thiết bị liên kết của nhật ký này.");
            equipmentId = existingLog.EquipmentId;
        }
        else if (equipmentId.HasValue &&
            (actor is null || !actor.CanViewProject(model.ProjectId) ||
             !await dbContext.EquipmentAssignments.AnyAsync(assignment =>
                 assignment.EquipmentId == equipmentId && assignment.ProjectId == model.ProjectId,
                 cancellationToken)))
        {
            return (false, "Thiết bị không thuộc phạm vi dự án hoặc chưa từng được bàn giao cho dự án này.");
        }

        var log = existingLog;
        if (log is null)
        {
            log = new ConstructionLog { ProjectId = model.ProjectId, CreatedById = userId };
            dbContext.ConstructionLogs.Add(log);
        }
        log.ProjectId = model.ProjectId;
        log.LogDate = model.LogDate.Date;
        log.Weather = model.Weather.Trim();
        log.Workforce = model.Workforce?.Trim();
        log.WorkPerformed = model.WorkPerformed.Trim();
        log.MaterialsUsed = model.MaterialsUsed?.Trim();
        log.EquipmentUsed = model.EquipmentUsed?.Trim();
        log.EquipmentId = equipmentId;
        log.Issues = model.Issues?.Trim();
        var savedPath = (string?)null;
        if (model.Attachment is { Length: > 0 } attachment)
        {
            var validation = await ValidateUploadAsync(attachment, cancellationToken, legacyOnly: true);
            if (validation is not null)
                return (false, validation);
            var directory = GetStorageDirectory();
            Directory.CreateDirectory(directory);
            var storageName = $"{Guid.NewGuid():N}{Path.GetExtension(attachment.FileName).ToLowerInvariant()}";
            savedPath = Path.Combine(directory, storageName);
            try
            {
                await using var stream = File.Create(savedPath);
                await attachment.CopyToAsync(stream, cancellationToken);
            }
            catch
            {
                if (File.Exists(savedPath))
                    File.Delete(savedPath);
                throw;
            }
            log.AttachmentFileName = Path.GetFileName(attachment.FileName);
            log.AttachmentStorageName = storageName;
        }
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            return (true, null);
        }
        catch
        {
            if (savedPath is not null && File.Exists(savedPath))
                File.Delete(savedPath);
            throw;
        }
    }

    private async Task<string?> ValidateReferencesAsync(
        int projectId,
        IReadOnlyCollection<ConstructionLogActivityInputViewModel> activities,
        IReadOnlyCollection<ConstructionLogWorkforceInputViewModel> workforces,
        IReadOnlyCollection<ConstructionLogEquipmentInputViewModel> equipments,
        IReadOnlyCollection<ConstructionLogMaterialInputViewModel> materials,
        CancellationToken cancellationToken)
    {
        foreach (var row in activities.Where(HasActivityContent))
        {
            if (string.IsNullOrWhiteSpace(row.ActivityDescription))
                return "Mỗi dòng công việc cần có nội dung mô tả.";
            if (row.TaskId.HasValue && !await dbContext.Tasks.AnyAsync(item =>
                    item.Id == row.TaskId && item.ProjectId == projectId, cancellationToken))
                return "Công việc tham chiếu không thuộc dự án của nhật ký.";
            if (row.WorkItemId.HasValue && !await dbContext.WorkItems.AnyAsync(item =>
                    item.Id == row.WorkItemId && item.ProjectId == projectId && !item.IsArchived, cancellationToken))
                return "WBS tham chiếu không thuộc dự án của nhật ký.";
            if (row.ActualQuantity < 0 || row.PlannedQuantity < 0 ||
                row.StartTime.HasValue && row.EndTime.HasValue && row.EndTime < row.StartTime)
                return "Khối lượng và thời gian công việc không hợp lệ.";
        }

        foreach (var row in workforces.Where(HasWorkforceContent))
        {
            if (string.IsNullOrWhiteSpace(row.RoleOrTrade) || row.Headcount < 1 || row.AbsentCount < 0)
                return "Thông tin tổ đội/nhân lực không hợp lệ.";
            if (row.ConstructionTeamId.HasValue && !await dbContext.ConstructionTeams.AnyAsync(team =>
                    team.Id == row.ConstructionTeamId && team.ProjectId == projectId && team.IsActive, cancellationToken))
                return "Tổ đội tham chiếu không thuộc dự án hoặc đã ngừng hoạt động.";
            if (row.EmployeeId.HasValue && !await dbContext.Employees.AnyAsync(employee =>
                    employee.Id == row.EmployeeId && employee.IsActive &&
                    (dbContext.ProjectMembers.Any(member =>
                         member.ProjectId == projectId && member.EmployeeId == employee.Id && member.IsActive) ||
                     dbContext.TeamMembers.Any(member => member.EmployeeId == employee.Id && member.IsActive &&
                         !member.LeftAt.HasValue && member.Team.ProjectId == projectId)), cancellationToken))
                return "Nhân sự tham chiếu không hoạt động hoặc không thuộc dự án.";
        }

        foreach (var row in equipments.Where(item => item.EquipmentId > 0))
        {
            if (row.OperatingHours is < 0 or > 24 || row.DowntimeHours is < 0 or > 24)
                return "Giờ hoạt động và giờ dừng phải nằm trong khoảng 0–24.";
            var assignment = await dbContext.EquipmentAssignments.AsNoTracking()
                .AnyAsync(item => item.Id == row.EquipmentAssignmentId &&
                    item.EquipmentId == row.EquipmentId && item.ProjectId == projectId, cancellationToken);
            if (!assignment)
                return "Thiết bị phải có phiếu bàn giao thuộc đúng dự án.";
            if (row.DowntimeHours > 0 && string.IsNullOrWhiteSpace(row.StopReason))
                return "Vui lòng nhập lý do khi thiết bị có giờ dừng.";
        }

        foreach (var row in materials.Where(HasMaterialContent))
        {
            if (row.QuantityUsed <= 0 || string.IsNullOrWhiteSpace(row.Unit) ||
                string.IsNullOrWhiteSpace(row.MaterialNameSnapshot))
                return "Thông tin vật tư và số lượng sử dụng không hợp lệ.";
            if (row.MaterialId.HasValue && !await dbContext.Materials.AnyAsync(
                    item => item.Id == row.MaterialId && item.IsActive, cancellationToken))
                return "Vật tư không tồn tại hoặc đã ngừng hoạt động.";
            if (row.MaterialTransactionId.HasValue &&
                !await dbContext.MaterialTransactions.AnyAsync(item =>
                    item.Id == row.MaterialTransactionId && item.ProjectId == projectId &&
                    item.MaterialId == row.MaterialId, cancellationToken))
                return "Giao dịch vật tư tham chiếu không thuộc dự án của nhật ký.";
            if (row.MaterialId.HasValue && !row.MaterialTransactionId.HasValue &&
                !await dbContext.MaterialTransactions.AnyAsync(item =>
                    item.MaterialId == row.MaterialId && item.ProjectId == projectId, cancellationToken))
                return "Vật tư chưa có giao dịch thuộc dự án này.";
        }
        return null;
    }

    private async Task<(string? Error, bool PreserveExisting)> ValidateLegacyEquipmentAsync(
        string userId, int projectId, ConstructionLog? log, int? requestedEquipmentId,
        CancellationToken cancellationToken)
    {
        var selectedEquipmentId = requestedEquipmentId;
        var existingEquipmentId = log?.EquipmentId;
        var actor = selectedEquipmentId.HasValue || existingEquipmentId.HasValue
            ? await EquipmentActorContext.LoadAsync(dbContext, userId, cancellationToken)
            : null;
        if (existingEquipmentId.HasValue && (actor is null || !actor.CanViewProject(log!.ProjectId)))
        {
            if (log!.ProjectId != projectId || selectedEquipmentId.HasValue)
                return ("Bạn không có quyền thay đổi dự án hoặc thiết bị liên kết của nhật ký này.", false);
            return (null, true);
        }
        if (existingEquipmentId.HasValue && !selectedEquipmentId.HasValue &&
            !await dbContext.EquipmentAssignments.AnyAsync(item =>
                item.EquipmentId == existingEquipmentId && item.ProjectId == projectId, cancellationToken))
            return (null, true);
        if (selectedEquipmentId.HasValue &&
            (actor is null || !actor.CanViewProject(projectId) ||
             !await dbContext.EquipmentAssignments.AnyAsync(item =>
                 item.EquipmentId == selectedEquipmentId && item.ProjectId == projectId, cancellationToken)))
            return ("Thiết bị không thuộc phạm vi dự án hoặc chưa từng được bàn giao cho dự án này.", false);
        return (null, false);
    }

    private async Task<string?> ValidateUploadAsync(
        IFormFile file, CancellationToken cancellationToken, bool legacyOnly = false)
    {
        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!AllowedExtensions.Contains(extension) || legacyOnly && extension is not (".jpg" or ".jpeg" or ".png"))
            return "Tệp đính kèm chỉ hỗ trợ JPG, PNG, WEBP hoặc PDF.";
        if (file.Length <= 0 || file.Length > MaximumFileSize)
            return "Mỗi tệp đính kèm phải lớn hơn 0 và không vượt quá 10 MB.";
        await using var stream = file.OpenReadStream();
        var signature = new byte[Math.Min(12, (int)file.Length)];
        var read = await stream.ReadAsync(signature, cancellationToken);
        signature = signature[..read];
        var valid = extension switch
        {
            ".jpg" or ".jpeg" => signature.Length >= 3 && signature[0] == 0xFF &&
                signature[1] == 0xD8 && signature[2] == 0xFF,
            ".png" => signature.Length >= 8 && signature.AsSpan(0, 8).SequenceEqual(
                new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }),
            ".webp" => signature.Length >= 12 &&
                Encoding.ASCII.GetString(signature, 0, 4) == "RIFF" &&
                Encoding.ASCII.GetString(signature, 8, 4) == "WEBP",
            ".pdf" => signature.Length >= 5 && Encoding.ASCII.GetString(signature, 0, 5) == "%PDF-",
            _ => false
        };
        return valid ? null : "Chữ ký tệp không khớp với phần mở rộng.";
    }

    private async Task SaveUploadAsync(
        ConstructionLog log, IFormFile file, string? caption, bool legacy,
        string userId, ICollection<string> writtenFiles, CancellationToken cancellationToken)
    {
        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        var storageName = $"{Guid.NewGuid():N}{extension}";
        var path = Path.Combine(GetStorageDirectory(), storageName);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        writtenFiles.Add(path);
        await using (var stream = File.Create(path))
            await file.CopyToAsync(stream, cancellationToken);

        if (legacy)
        {
            log.AttachmentFileName = Path.GetFileName(file.FileName);
            log.AttachmentStorageName = storageName;
            return;
        }

        log.Attachments.Add(new ConstructionLogAttachment
        {
            FileName = Path.GetFileName(file.FileName),
            StorageName = storageName,
            ContentType = ContentTypeFromExtension(extension),
            FileSize = file.Length,
            Caption = caption,
            UploadedById = userId,
            UploadedAt = DateTime.UtcNow
        });
    }

    private ConstructionLogHistory CreateHistory(
        ConstructionLog log, string actorId, string action, ConstructionLogStatus? fromStatus,
        ConstructionLogStatus? toStatus, string summary, string? reason, object? beforeSnapshot = null) =>
        new()
        {
            ConstructionLog = log,
            ActorId = actorId,
            ActorNameSnapshot = dbContext.Users.AsNoTracking()
                .Where(user => user.Id == actorId)
                .Select(user => user.FullName ?? user.Email ?? user.UserName ?? actorId)
                .FirstOrDefault() ?? actorId,
            Action = action,
            FromStatus = fromStatus,
            ToStatus = toStatus,
            Reason = TrimToNull(reason),
            SummaryVietnamese = summary,
            SnapshotJson = JsonSerializer.Serialize(new
            {
                Before = beforeSnapshot,
                After = Snapshot(log)
            }),
            OccurredAt = DateTime.UtcNow
        };

    private static IReadOnlyDictionary<string, object?> Snapshot(ConstructionLog log) =>
        new Dictionary<string, object?>
        {
            ["LogCode"] = log.LogCode,
            ["ProjectId"] = log.ProjectId,
            ["LogDate"] = log.LogDate,
            ["SiteArea"] = log.SiteArea,
            ["ShiftName"] = log.ShiftName,
            ["Weather"] = log.Weather,
            ["WeatherCondition"] = log.WeatherCondition,
            ["WorkPerformed"] = log.WorkPerformed,
            ["Workforce"] = log.Workforce,
            ["MaterialsUsed"] = log.MaterialsUsed,
            ["EquipmentUsed"] = log.EquipmentUsed,
            ["EquipmentId"] = log.EquipmentId,
            ["Issues"] = log.Issues,
            ["Status"] = log.Status,
            ["RowVersion"] = log.RowVersion
        };

    private async Task<string> GenerateLogCodeAsync(
        string projectCode, int projectId, DateTime logDate, int logId, CancellationToken cancellationToken)
    {
        var normalizedCode = new string(projectCode.Trim().ToUpperInvariant()
            .Where(character => char.IsAsciiLetterOrDigit(character) || character == '-').ToArray());
        var sequence = await dbContext.ConstructionLogs.CountAsync(log =>
            log.ProjectId == projectId && log.LogDate == logDate, cancellationToken);
        var prefix = $"NK-{normalizedCode}-{logDate:yyyyMMdd}";
        var candidate = $"{prefix}-{sequence:D2}";
        while (await dbContext.ConstructionLogs.AnyAsync(log =>
                   log.Id != logId && log.LogCode == candidate, cancellationToken))
            candidate = $"{prefix}-{++sequence:D2}";
        return candidate.Length <= 50 ? candidate : candidate[^50..];
    }

    private static bool IsLate(DateTime logDate, DateTimeOffset now)
    {
        var localEndOfDay = new DateTimeOffset(logDate.Date.AddDays(1), VietnamOffset).AddTicks(-1);
        return now > localEndOfDay.AddHours(24).ToUniversalTime();
    }

    private async Task<ProjectDocument?> GetAccessibleDocumentAsync(
        string userId, IReadOnlySet<string> roles, int projectId, int documentId,
        CancellationToken cancellationToken)
    {
        var document = await documentService.GetByIdAsync(documentId, userId,
            roles.Contains(RoleNames.Admin), cancellationToken);
        if (document?.ProjectId != projectId)
            return null;
        var version = document.Versions.SingleOrDefault(item => item.IsCurrent);
        if (version is null)
            return null;
        if (RequiresApprovedDocument(roles) &&
            (document.ApprovalStatus != DocumentApprovalStatus.Approved ||
             version.ApprovalStatus != DocumentApprovalStatus.Approved))
            return null;
        return document;
    }

    private static bool RequiresApprovedDocument(IReadOnlySet<string> roles) =>
        roles.Contains(RoleNames.ClientRepresentative) ||
        roles.Contains(RoleNames.Worker) && !roles.Contains(RoleNames.Admin);

    private static bool IsAllowed(string? value, IReadOnlySet<string> allowed, string? existing, bool allowEmpty = false) =>
        IsAllowed(value, allowed, existing is null ? null : [existing], allowEmpty);

    private static bool IsAllowed(string? value, IReadOnlySet<string> allowed,
        IEnumerable<string>? existing, bool allowEmpty = false)
    {
        if (string.IsNullOrWhiteSpace(value)) return allowEmpty;
        return allowed.Contains(value) || existing?.Contains(value, StringComparer.Ordinal) == true;
    }

    private async Task PopulateWorkforceSnapshotsAsync(
        IEnumerable<ConstructionLogWorkforceInputViewModel> rows,
        ICollection<ConstructionLogWorkforce>? existing, CancellationToken cancellationToken)
    {
        foreach (var row in rows.Where(HasWorkforceContent))
        {
            if (row.EmployeeId.HasValue)
            {
                row.EmployeeNameSnapshot = existing?.FirstOrDefault(item =>
                    item.EmployeeId == row.EmployeeId && !string.IsNullOrWhiteSpace(item.EmployeeNameSnapshot))
                    ?.EmployeeNameSnapshot ??
                    await dbContext.Employees.AsNoTracking().Where(item => item.Id == row.EmployeeId)
                        .Select(item => !string.IsNullOrWhiteSpace(item.User.FullName)
                            ? item.User.FullName : item.User.UserName ?? item.EmployeeCode)
                        .SingleAsync(cancellationToken);
            }
            else if (row.ConstructionTeamId.HasValue)
            {
                row.EmployeeNameSnapshot = existing?.FirstOrDefault(item =>
                    item.EmployeeId == null && item.ConstructionTeamId == row.ConstructionTeamId &&
                    !string.IsNullOrWhiteSpace(item.EmployeeNameSnapshot))?.EmployeeNameSnapshot ??
                    await dbContext.ConstructionTeams.AsNoTracking().Where(item => item.Id == row.ConstructionTeamId)
                        .Select(item => item.Name).SingleAsync(cancellationToken);
            }
        }
    }

    private string GetStorageDirectory() =>
        Path.Combine(environment.ContentRootPath, "App_Data", "ConstructionLogs");

    private static string? GetUserId(ClaimsPrincipal user) =>
        user.FindFirstValue(ClaimTypes.NameIdentifier);

    private static ConstructionLogSaveResult Failure(string error) => new(false, error);

    private static string? TrimToNull(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static bool HasActivityContent(ConstructionLogActivityInputViewModel row) =>
        !string.IsNullOrWhiteSpace(row.ActivityDescription) || row.TaskId.HasValue || row.WorkItemId.HasValue;

    private static bool HasWorkforceContent(ConstructionLogWorkforceInputViewModel row) =>
        !string.IsNullOrWhiteSpace(row.RoleOrTrade) || row.ConstructionTeamId.HasValue || row.EmployeeId.HasValue;

    private static bool HasMaterialContent(ConstructionLogMaterialInputViewModel row) =>
        !string.IsNullOrWhiteSpace(row.MaterialNameSnapshot) || row.MaterialId.HasValue ||
        row.MaterialTransactionId.HasValue;

    private async Task<WorkerScope> LoadWorkerScopeAsync(
        string userId, int projectId, CancellationToken cancellationToken)
    {
        var employeeIds = await dbContext.Employees.AsNoTracking()
            .Where(employee => employee.UserId == userId && employee.IsActive)
            .Select(employee => employee.Id)
            .ToHashSetAsync(cancellationToken);
        var teamIds = await dbContext.TeamMembers.AsNoTracking()
            .Where(member => employeeIds.Contains(member.EmployeeId) && member.IsActive &&
                !member.LeftAt.HasValue && member.Team.ProjectId == projectId)
            .Select(member => member.TeamId)
            .ToHashSetAsync(cancellationToken);
        return new WorkerScope(employeeIds, teamIds);
    }

    private static bool IsWorkerWorkforce(
        ConstructionLogWorkforceInputViewModel row, IReadOnlySet<int> employeeIds, IReadOnlySet<int> teamIds) =>
        row.EmployeeId.HasValue && employeeIds.Contains(row.EmployeeId.Value) ||
        row.ConstructionTeamId.HasValue && teamIds.Contains(row.ConstructionTeamId.Value);

    private static void ReplaceWorkerWorkforces(
        ICollection<ConstructionLogWorkforce> target,
        IEnumerable<ConstructionLogWorkforceInputViewModel> inputs,
        IReadOnlySet<int> employeeIds,
        IReadOnlySet<int> teamIds)
    {
        foreach (var existing in target.Where(row =>
                     row.EmployeeId.HasValue && employeeIds.Contains(row.EmployeeId.Value) ||
                     row.ConstructionTeamId.HasValue && teamIds.Contains(row.ConstructionTeamId.Value)).ToList())
            target.Remove(existing);
        foreach (var input in inputs.Where(row => IsWorkerWorkforce(row, employeeIds, teamIds)))
            if (ToEntity(input) is { } entity)
                target.Add(entity);
    }

    private static void ReplaceRows<TInput, TEntity>(
        ICollection<TEntity> target, IEnumerable<TInput> inputs, Func<TInput, TEntity?> convert)
        where TEntity : class
    {
        target.Clear();
        foreach (var input in inputs)
            if (convert(input) is { } entity)
                target.Add(entity);
    }

    private static ConstructionLogActivity? ToEntity(ConstructionLogActivityInputViewModel row)
    {
        if (!HasActivityContent(row))
            return null;
        return new ConstructionLogActivity
        {
            TaskId = row.TaskId,
            WorkItemId = row.WorkItemId,
            ActivityDescription = row.ActivityDescription!.Trim(),
            LocationDetail = TrimToNull(row.LocationDetail),
            StartTime = row.StartTime,
            EndTime = row.EndTime,
            PlannedQuantity = row.PlannedQuantity,
            ActualQuantity = row.ActualQuantity,
            Unit = TrimToNull(row.Unit),
            ExecutionStatus = row.ExecutionStatus,
            Notes = TrimToNull(row.Notes)
        };
    }

    private static ConstructionLogWorkforce? ToEntity(ConstructionLogWorkforceInputViewModel row)
    {
        if (!HasWorkforceContent(row))
            return null;
        return new ConstructionLogWorkforce
        {
            ConstructionTeamId = row.ConstructionTeamId,
            EmployeeId = row.EmployeeId,
            EmployeeNameSnapshot = TrimToNull(row.EmployeeNameSnapshot),
            RoleOrTrade = row.RoleOrTrade!.Trim(),
            Headcount = row.Headcount,
            AbsentCount = row.AbsentCount,
            Notes = TrimToNull(row.Notes)
        };
    }

    private static ConstructionLogEquipment? ToEntity(ConstructionLogEquipmentInputViewModel row)
    {
        if (row.EquipmentId <= 0)
            return null;
        return new ConstructionLogEquipment
        {
            EquipmentId = row.EquipmentId,
            EquipmentAssignmentId = row.EquipmentAssignmentId,
            EquipmentNameSnapshot = TrimToNull(row.EquipmentNameSnapshot),
            OperatingHours = row.OperatingHours,
            DowntimeHours = row.DowntimeHours,
            ConditionStatus = row.ConditionStatus.Trim(),
            StopReason = TrimToNull(row.StopReason)
        };
    }

    private static ConstructionLogMaterial? ToEntity(ConstructionLogMaterialInputViewModel row)
    {
        if (!HasMaterialContent(row))
            return null;
        return new ConstructionLogMaterial
        {
            MaterialId = row.MaterialId,
            MaterialTransactionId = row.MaterialTransactionId,
            MaterialNameSnapshot = row.MaterialNameSnapshot!.Trim(),
            QuantityUsed = row.QuantityUsed,
            Unit = row.Unit!.Trim(),
            UsageType = row.UsageType.Trim(),
            Notes = TrimToNull(row.Notes)
        };
    }

    private static string ContentTypeFromExtension(string extension) => extension.ToLowerInvariant() switch
    {
        ".jpg" or ".jpeg" => "image/jpeg",
        ".png" => "image/png",
        ".webp" => "image/webp",
        ".pdf" => "application/pdf",
        _ => "application/octet-stream"
    };

    private static void CleanupFiles(IEnumerable<string> paths)
    {
        foreach (var path in paths)
            if (File.Exists(path))
                File.Delete(path);
    }

    private sealed record WorkerScope(IReadOnlySet<int> EmployeeIds, IReadOnlySet<int> TeamIds);
}
