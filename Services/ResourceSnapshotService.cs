using System.Security.Claims;
using System.Text.Json;
using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Helpers;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.Services.Interfaces;
using ConstructionProjectManagement.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace ConstructionProjectManagement.Services;

public sealed class ResourceSnapshotService(ApplicationDbContext db, ResourceReportService reports,
    IConstructionLogAccessService logAccess, TimeProvider clock, ILogger<ResourceSnapshotService> logger)
{
    public async Task<(int? Id, string? Error)> CreateAsync(ProgressSnapshotCreate input, string userId,
        CancellationToken ct = default)
    {
        ReportSnapshot? snapshot = null;
        var result = await Task12Transaction.RunAsync(db, logger, async () =>
        {
            var access = await Task12Access.LoadAsync(db, userId, ct);
            if (access is null || !access.CanGenerateSnapshot || input.ProjectIds.Count == 0 ||
                input.ProjectIds.Distinct().Count() != input.ProjectIds.Count ||
                input.ProjectIds.Any(id => !access.CanWrite(id)) ||
                input.Reason?.Length > 1000 || access.IsAdmin && string.IsNullOrWhiteSpace(input.Reason))
                return (false, "Không có quyền chốt báo cáo, dự án không hợp lệ hoặc thiếu lý do của quản trị viên.");
            if (input.StartDate == default || input.EndDate == default ||
                input.StartDate.Date == DateTime.MinValue.Date || input.EndDate.Date == DateTime.MaxValue.Date ||
                input.StartDate.Date > input.EndDate.Date)
                return (false, "Kỳ báo cáo không hợp lệ.");
            var projects = new List<ResourceSnapshotProject>();
            foreach (var id in input.ProjectIds.OrderBy(x => x))
            {
                var (report, error) = await reports.GetAsync(new ResourceReportFilter
                {
                    ProjectId = id, StartDate = input.StartDate, EndDate = input.EndDate
                }, userId, ct);
                if (report is null) return (false, error);
                var publicRows = report.Rows.Where(x => x.SourceKind != ResourceSourceKind.StockTransaction)
                    .Select(x => x with { ScopeLinkId = null, ScopeTaskId = null }).ToArray();
                var client = new ResourceReportViewModel
                {
                    ProjectCode = report.ProjectCode, RetrievedAtUtc = report.RetrievedAtUtc, Rows = publicRows,
                    Totals = publicRows.GroupBy(x => (x.Source, x.Name, x.Unit))
                        .Select(x => new ResourceQuantityTotal(x.Key.Source, x.Key.Name, x.Key.Unit, x.Sum(row => row.Quantity)))
                        .OrderBy(x => x.Source).ThenBy(x => x.Name).ThenBy(x => x.Unit).ToArray(),
                    EquipmentAssignments = report.EquipmentAssignments.Select(x => x with { ScopeTaskId = null }).ToArray()
                };
                projects.Add(new ResourceSnapshotProject(id, report, client));
            }
            snapshot = new ReportSnapshot
            {
                ProjectId = projects.Count == 1 ? projects[0].ProjectId : null,
                ReportType = ProjectReportType.Resources.ToString(),
                PeriodStartUtc = Task12Rules.DateToUtc(input.StartDate),
                PeriodEndUtc = Task12Rules.DateToUtc(input.EndDate.Date.AddDays(1)),
                FilterCriteriaJson = JsonSerializer.Serialize(new { ProjectIds = projects.Select(x => x.ProjectId).ToArray() }),
                PayloadJson = JsonSerializer.Serialize(new ResourceSnapshotPayload(projects)),
                IncludesFinancialData = false, GeneratedById = userId,
                GeneratedByNameSnapshot = access.Name, GeneratedAt = clock.GetUtcNow().UtcDateTime
            };
            db.ReportSnapshots.Add(snapshot);
            if (access.IsAdmin)
                foreach (var project in projects)
                    db.Set<Task12AuditLog>().Add(new Task12AuditLog
                    {
                        ProjectId = project.ProjectId, Action = "ResourceSnapshotCreated", ActorId = userId,
                        ActorNameSnapshot = access.Name, Reason = input.Reason!.Trim(), CreatedAt = snapshot.GeneratedAt
                    });
            return (true, null);
        }, ct);
        return result.Succeeded ? (snapshot!.Id, null) : (null, result.Error);
    }

    public Task<(ResourceSnapshotRead? Data, string? Error)> GetAsync(int id, string userId, CancellationToken ct = default) =>
        ReadAsync(id, userId, false, false, ct);

    public Task<(ResourceSnapshotRead? Data, string? Error)> GetClientPreviewAsync(int id, string userId, CancellationToken ct = default) =>
        ReadAsync(id, userId, true, false, ct);

    public Task<(ResourceSnapshotRead? Data, string? Error)> GetForExportAsync(int id, string userId, CancellationToken ct = default) =>
        ReadAsync(id, userId, false, true, ct);

    private async Task<(ResourceSnapshotRead? Data, string? Error)> ReadAsync(int id, string userId,
        bool preview, bool export, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is not null) return await GetCoreAsync(id, userId, preview, export, ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var result = await GetCoreAsync(id, userId, preview, export, ct);
        await tx.CommitAsync(ct);
        return result;
    }

    private async Task<(ResourceSnapshotRead? Data, string? Error)> GetCoreAsync(int id, string userId,
        bool preview, bool export, CancellationToken ct)
    {
        var access = await Task12Access.LoadAsync(db, userId, ct);
        var snapshot = await db.ReportSnapshots.AsNoTracking().SingleOrDefaultAsync(x =>
            x.Id == id && x.ReportType == ProjectReportType.Resources.ToString(), ct);
        if (access is null || snapshot is null) return (null, "Không có quyền xem báo cáo đã chốt.");
        var payload = ReadPayload(snapshot);
        if (payload is null) return (null, "Dữ liệu báo cáo đã chốt không hợp lệ.");
        if (payload.Projects.Any(x => !access.CanViewProject(x.ProjectId)))
            return (null, "Phạm vi dự án hiện tại không bao gồm toàn bộ báo cáo đã chốt.");
        if (preview && !access.Has(RoleNames.ProjectDirector)) return (null, "Không có quyền xem trước bản công bố.");
        var client = preview || access.IsClient && snapshot.PublishedToClientAt.HasValue;
        if (!client && !ProgressReportService.CanViewLive(access)) return (null, "Báo cáo chưa được công bố.");
        var canExport = access.IsManager || access.Has(RoleNames.SiteManager) || access.Has(RoleNames.SupervisingEngineer) ||
            access.Has(RoleNames.MaterialsStaff) || access.IsClient && snapshot.PublishedToClientAt.HasValue;
        if (export && !canExport) return (null, "Không có quyền xuất báo cáo này.");
        var selected = payload.Projects.Select(x => new ResourceSnapshotProjectRead(x.ProjectId, client ? x.Client : x.Internal)).ToArray();
        foreach (var project in selected)
            if (!await CanReadAllAsync(project, access, client,
                client ? payload.Projects.Single(x => x.ProjectId == project.ProjectId).Internal : null, ct))
                return (null, "Quyền hiện tại không bao gồm toàn bộ dữ liệu trong báo cáo đã chốt.");
        return (new ResourceSnapshotRead(snapshot.Id, snapshot.PeriodStartUtc, snapshot.PeriodEndUtc,
            snapshot.GeneratedAt, snapshot.GeneratedByNameSnapshot, snapshot.PublishedToClientAt, snapshot.RowVersion,
            access.Has(RoleNames.ProjectDirector) && snapshot.GeneratedById != userId &&
            !snapshot.PublishedToClientAt.HasValue && payload.Projects.All(x => access.CanWrite(x.ProjectId)),
            canExport, selected), null);
    }

    private async Task<bool> CanReadAllAsync(ResourceSnapshotProjectRead project, Task12Access access, bool client,
        ResourceReportViewModel? internalReport, CancellationToken ct)
    {
        var rows = project.Report.Rows;
        var sourceRows = (internalReport ?? project.Report).Rows.ToDictionary(x => (x.SourceKind, x.SourceId));
        if (rows.Any(x => !sourceRows.ContainsKey((x.SourceKind, x.SourceId)))) return false;
        ResourceQuantityRow Trace(ResourceQuantityRow row) => sourceRows[(row.SourceKind, row.SourceId)];
        var logs = rows.Where(x => x.LogId.HasValue).Select(x => x.LogId!.Value).Distinct().ToArray();
        var currentLogs = await db.ConstructionLogs.AsNoTracking()
            .Where(x => x.ProjectId == project.ProjectId && logs.Contains(x.Id)).ToArrayAsync(ct);
        if (currentLogs.Length != logs.Length) return false;
        var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, access.UserId)]));
        foreach (var log in currentLogs)
            if (!await logAccess.CanViewLogAsync(principal, log, ct)) return false;
        var full = client || access.IsManager || access.Has(RoleNames.SiteManager) || access.Has(RoleNames.SupervisingEngineer);
        var materials = access.Has(RoleNames.MaterialsStaff);
        var worker = access.Has(RoleNames.Worker);
        var userId = access.UserId;
        foreach (var group in rows.GroupBy(x => x.SourceKind))
        {
            var ids = group.Select(x => x.SourceId).ToArray();
            switch (group.Key)
            {
                case ResourceSourceKind.Workforce:
                    if (!full) return false;
                    var workforce = await db.ConstructionLogWorkforces.AsNoTracking().Where(x => ids.Contains(x.Id))
                        .Select(x => new { x.Id, x.ConstructionLogId }).ToArrayAsync(ct);
                    var workforceKeys = workforce.Select(x => (x.Id, x.ConstructionLogId)).ToHashSet();
                    if (group.Any(x => !workforceKeys.Contains((x.SourceId, x.LogId!.Value)))) return false;
                    break;
                case ResourceSourceKind.Activity:
                    var activities = db.ConstructionLogActivities.AsNoTracking().Where(x => ids.Contains(x.Id));
                    if (!full) activities = activities.Where(x => worker && x.Task != null && x.Task.ProjectId == project.ProjectId &&
                        x.Task.Assignments.Any(a => a.UserId == userId));
                    var activityRows = await activities.Select(x => new { x.Id, x.ConstructionLogId, x.TaskId }).ToArrayAsync(ct);
                    var activityKeys = activityRows.Select(x => (x.Id, x.ConstructionLogId, x.TaskId)).ToHashSet();
                    if (group.Any(x => !activityKeys.Contains((x.SourceId, x.LogId!.Value, Trace(x).ScopeTaskId)))) return false;
                    break;
                case ResourceSourceKind.MaterialLog:
                    var material = db.ConstructionLogMaterials.AsNoTracking().Where(x => ids.Contains(x.Id));
                    if (!full && !materials)
                        material = material.Where(x => worker && x.MaterialTransaction != null &&
                            x.MaterialTransaction.ProjectId == project.ProjectId && x.MaterialTransaction.Task != null &&
                            x.MaterialId == x.MaterialTransaction.MaterialId && x.MaterialTransaction.Task.ProjectId == project.ProjectId &&
                            x.MaterialTransaction.Task.Assignments.Any(a => a.UserId == userId));
                    var materialRows = await material.Select(x => new { x.Id, x.ConstructionLogId, x.MaterialTransactionId,
                        TaskId = x.MaterialTransaction != null ? x.MaterialTransaction.TaskId : null }).ToArrayAsync(ct);
                    var materialKeys = materialRows.Select(x => (x.Id, x.ConstructionLogId,
                        LinkId: x.MaterialTransactionId, x.TaskId)).ToHashSet();
                    if (group.Any(x => !materialKeys.Contains((x.SourceId, x.LogId!.Value,
                        Trace(x).ScopeLinkId, Trace(x).ScopeTaskId)))) return false;
                    break;
                case ResourceSourceKind.EquipmentLog:
                    var equipment = db.ConstructionLogEquipments.AsNoTracking().Where(x => ids.Contains(x.Id));
                    if (!full) equipment = equipment.Where(x => worker && x.EquipmentAssignment != null &&
                        x.EquipmentAssignment.ProjectId == project.ProjectId && x.EquipmentAssignment.AssignedToId == userId &&
                        x.EquipmentAssignment.EquipmentId == x.EquipmentId && x.EquipmentAssignment.Task != null &&
                        x.EquipmentAssignment.Task.ProjectId == project.ProjectId &&
                        x.EquipmentAssignment.Task.Assignments.Any(a => a.UserId == userId));
                    var equipmentRows = await equipment.Select(x => new { x.Id, x.ConstructionLogId, x.EquipmentAssignmentId,
                        TaskId = x.EquipmentAssignment != null ? x.EquipmentAssignment.TaskId : null }).ToArrayAsync(ct);
                    var equipmentKeys = equipmentRows.Select(x => (x.Id, x.ConstructionLogId,
                        LinkId: x.EquipmentAssignmentId, x.TaskId)).ToHashSet();
                    if (group.Any(x => !equipmentKeys.Contains((x.SourceId, x.LogId!.Value,
                        Trace(x).ScopeLinkId, Trace(x).ScopeTaskId)))) return false;
                    break;
                case ResourceSourceKind.StockTransaction:
                    if (client) return false;
                    var stockAccess = await MaterialAccess.LoadAsync(db, userId, ct);
                    if (!stockAccess.CanReadHistory || !stockAccess.CanViewProject(project.ProjectId)) return false;
                    if (await db.MaterialTransactions.AsNoTracking().CountAsync(x =>
                        x.ProjectId == project.ProjectId && ids.Contains(x.Id), ct) != ids.Length) return false;
                    break;
                default: return false;
            }
        }
        var assignments = project.Report.EquipmentAssignments;
        var sourceAssignments = (internalReport ?? project.Report).EquipmentAssignments.ToDictionary(x => x.SourceId);
        if (assignments.Any(x => !sourceAssignments.ContainsKey(x.SourceId))) return false;
        var assignmentIds = assignments.Select(x => x.SourceId).ToArray();
        var assignmentQuery = db.EquipmentAssignments.AsNoTracking().Where(x => x.ProjectId == project.ProjectId && assignmentIds.Contains(x.Id));
        if (!full) assignmentQuery = assignmentQuery.Where(x => worker && x.AssignedToId == userId && x.Task != null &&
            x.Task.ProjectId == project.ProjectId && x.Task.Assignments.Any(a => a.UserId == userId));
        var currentAssignments = await assignmentQuery.Select(x => new { x.Id, x.TaskId }).ToArrayAsync(ct);
        var assignmentKeys = currentAssignments.Select(x => (x.Id, x.TaskId)).ToHashSet();
        return assignments.All(x => assignmentKeys.Contains((x.SourceId, sourceAssignments[x.SourceId].ScopeTaskId)));
    }

    public Task<(bool Succeeded, string? Error)> PublishAsync(int id, Guid rowVersion, string userId, string? reason,
        CancellationToken ct = default) =>
        Task12Transaction.RunAsync(db, logger, async () =>
        {
            var access = await Task12Access.LoadAsync(db, userId, ct);
            var snapshot = await db.ReportSnapshots.SingleOrDefaultAsync(x =>
                x.Id == id && x.ReportType == ProjectReportType.Resources.ToString(), ct);
            var payload = snapshot is null ? null : ReadPayload(snapshot);
            if (access is null || snapshot is null || payload is null || !access.Has(RoleNames.ProjectDirector) ||
                snapshot.GeneratedById == userId || snapshot.PublishedToClientAt.HasValue ||
                payload.Projects.Any(x => !access.CanWrite(x.ProjectId)) || reason?.Length > 1000 ||
                access.IsAdmin && string.IsNullOrWhiteSpace(reason))
                return (false, "Không có quyền công bố độc lập hoặc báo cáo không hợp lệ.");
            if (snapshot.RowVersion != rowVersion) return (false, Task12Rules.Conflict);
            foreach (var project in payload.Projects)
                if (!await CanReadAllAsync(new ResourceSnapshotProjectRead(project.ProjectId, project.Client), access, true, project.Internal, ct))
                    return (false, "Không thể công bố vì quyền hoặc dữ liệu nguồn đã thay đổi.");
            snapshot.PublishedToClientAt = clock.GetUtcNow().UtcDateTime;
            snapshot.PublishedToClientById = userId;
            snapshot.PublicationReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
            if (access.IsAdmin)
                foreach (var project in payload.Projects)
                    db.Set<Task12AuditLog>().Add(new Task12AuditLog
                    {
                        ProjectId = project.ProjectId, Action = "ResourceSnapshotPublished", ActorId = userId,
                        ActorNameSnapshot = access.Name, Reason = reason!.Trim(), CreatedAt = snapshot.PublishedToClientAt.Value
                    });
            return (true, null);
        }, ct);

    private ResourceSnapshotPayload? ReadPayload(ReportSnapshot snapshot)
    {
        try
        {
            var payload = JsonSerializer.Deserialize<ResourceSnapshotPayload>(snapshot.PayloadJson);
            var filter = JsonSerializer.Deserialize<FilterMetadata>(snapshot.FilterCriteriaJson);
            if (payload?.Projects is null || payload.Projects.Count == 0 || snapshot.IncludesFinancialData ||
                snapshot.PeriodStartUtc >= snapshot.PeriodEndUtc ||
                payload.Projects.Any(x => x is null || x.ProjectId <= 0 || !Valid(x.Internal, false) || !Valid(x.Client, true)) ||
                payload.Projects.Select(x => x.ProjectId).Distinct().Count() != payload.Projects.Count ||
                filter?.ProjectIds is null || !filter.ProjectIds.OrderBy(x => x)
                    .SequenceEqual(payload.Projects.Select(x => x.ProjectId).OrderBy(x => x)) ||
                (payload.Projects.Count == 1 ? snapshot.ProjectId != payload.Projects[0].ProjectId : snapshot.ProjectId.HasValue))
            {
                logger.LogError("Payload báo cáo nguồn lực {Id} không hợp lệ.", snapshot.Id);
                return null;
            }
            return payload;
        }
        catch (JsonException ex)
        {
            logger.LogError(ex, "Không đọc được payload báo cáo nguồn lực {Id}.", snapshot.Id);
            return null;
        }
    }

    private static bool Valid(ResourceReportViewModel? report, bool client) =>
        report is not null && !string.IsNullOrWhiteSpace(report.ProjectCode) &&
        report.Rows is not null && report.Totals is not null && report.EquipmentAssignments is not null &&
        report.Rows.All(x => x is not null && x.SourceId > 0 && Enum.IsDefined(x.SourceKind) &&
            (x.SourceKind == ResourceSourceKind.StockTransaction ? !client && !x.LogId.HasValue :
                x.LogId > 0 && x.LogVersion > 0) && (!client || !x.ScopeLinkId.HasValue && !x.ScopeTaskId.HasValue)) &&
        report.Rows.Select(x => (x.SourceKind, x.SourceId)).Distinct().Count() == report.Rows.Count &&
        report.EquipmentAssignments.All(x => x is not null && x.SourceId > 0 && (!client || !x.ScopeTaskId.HasValue)) &&
        report.EquipmentAssignments.Select(x => x.SourceId).Distinct().Count() == report.EquipmentAssignments.Count &&
        (!client || report.Totals.All(x => !x.Source.StartsWith("Phiếu kho", StringComparison.Ordinal)));

    private sealed record FilterMetadata(IReadOnlyList<int> ProjectIds);
}
