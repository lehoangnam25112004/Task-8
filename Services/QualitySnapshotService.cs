using System.Text.Json;
using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Helpers;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace ConstructionProjectManagement.Services;

public sealed class QualitySnapshotService(ApplicationDbContext db, QualityReportService reports,
    TimeProvider clock, ILogger<QualitySnapshotService> logger)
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
                input.Reason?.Length > 1000 ||
                access.IsAdmin && string.IsNullOrWhiteSpace(input.Reason))
                return (false, "Không có quyền chốt báo cáo, dự án không hợp lệ hoặc thiếu lý do của quản trị viên.");
            if (input.StartDate == default || input.EndDate == default ||
                input.StartDate.Date == DateTime.MinValue.Date || input.EndDate.Date == DateTime.MaxValue.Date ||
                input.StartDate.Date > input.EndDate.Date)
                return (false, "Kỳ báo cáo không hợp lệ.");
            var projects = new List<QualitySnapshotProject>();
            foreach (var id in input.ProjectIds.OrderBy(x => x))
            {
                var (report, error) = await reports.GetAsync(new QualityReportFilter
                {
                    ProjectId = id, StartDate = input.StartDate, EndDate = input.EndDate
                }, userId, ct);
                if (report is null) return (false, error);
                var incidentIds = report.Incidents.Select(x => x.Id).ToArray();
                var publicIds = await db.Incidents.AsNoTracking().Where(x =>
                    x.ProjectId == id && !x.IsInternal && incidentIds.Contains(x.Id))
                    .Select(x => x.Id).ToArrayAsync(ct);
                var publicSet = publicIds.ToHashSet();
                var client = new QualityReportViewModel
                {
                    ProjectCode = report.ProjectCode,
                    RetrievedAtUtc = report.RetrievedAtUtc,
                    Incidents = report.Incidents.Where(x => publicSet.Contains(x.Id)).ToArray(),
                    Rfis = report.Rfis,
                    Inspections = report.Inspections
                };
                projects.Add(new QualitySnapshotProject(id, report, client));
            }
            snapshot = new ReportSnapshot
            {
                ProjectId = projects.Count == 1 ? projects[0].ProjectId : null,
                ReportType = ProjectReportType.Quality.ToString(),
                PeriodStartUtc = Task12Rules.DateToUtc(input.StartDate),
                PeriodEndUtc = Task12Rules.DateToUtc(input.EndDate.Date.AddDays(1)),
                FilterCriteriaJson = JsonSerializer.Serialize(new { ProjectIds = projects.Select(x => x.ProjectId).ToArray() }),
                PayloadJson = JsonSerializer.Serialize(new QualitySnapshotPayload(projects)),
                IncludesFinancialData = false, GeneratedById = userId,
                GeneratedByNameSnapshot = access.Name, GeneratedAt = clock.GetUtcNow().UtcDateTime
            };
            db.ReportSnapshots.Add(snapshot);
            if (access.IsAdmin)
                foreach (var project in projects)
                    db.Set<Task12AuditLog>().Add(new Task12AuditLog
                    {
                        ProjectId = project.ProjectId, Action = "QualitySnapshotCreated", ActorId = userId,
                        ActorNameSnapshot = access.Name, Reason = input.Reason!.Trim(), CreatedAt = snapshot.GeneratedAt
                    });
            return (true, null);
        }, ct);
        return result.Succeeded ? (snapshot!.Id, null) : (null, result.Error);
    }

    public async Task<(QualitySnapshotRead? Data, string? Error)> GetAsync(int id, string userId,
        CancellationToken ct = default)
    {
        if (db.Database.CurrentTransaction is not null) return await GetCoreAsync(id, userId, false, ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var result = await GetCoreAsync(id, userId, false, ct);
        await tx.CommitAsync(ct);
        return result;
    }

    public async Task<(QualitySnapshotRead? Data, string? Error)> GetClientPreviewAsync(int id, string userId,
        CancellationToken ct = default)
    {
        if (db.Database.CurrentTransaction is not null) return await GetCoreAsync(id, userId, true, ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var result = await GetCoreAsync(id, userId, true, ct);
        await tx.CommitAsync(ct);
        return result;
    }

    public async Task<(QualitySnapshotRead? Data, string? Error)> GetForExportAsync(int id, string userId,
        CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var access = await Task12Access.LoadAsync(db, userId, ct);
        var (snapshot, error) = await GetCoreAsync(id, userId, false, ct);
        if (access is null || snapshot is null) return (null, error ?? "Không có quyền xuất báo cáo.");
        if (!(access.IsManager || access.Has(RoleNames.SiteManager) || access.Has(RoleNames.SupervisingEngineer) ||
              access.Has(RoleNames.MaterialsStaff) || access.IsClient && snapshot.PublishedAt.HasValue))
            return (null, "Không có quyền xuất báo cáo này.");
        await tx.CommitAsync(ct);
        return (snapshot, null);
    }

    private async Task<(QualitySnapshotRead? Data, string? Error)> GetCoreAsync(int id, string userId,
        bool preview, CancellationToken ct)
    {
        var access = await Task12Access.LoadAsync(db, userId, ct);
        var snapshot = await db.ReportSnapshots.AsNoTracking().SingleOrDefaultAsync(x =>
            x.Id == id && x.ReportType == ProjectReportType.Quality.ToString(), ct);
        if (access is null || snapshot is null) return (null, "Không có quyền xem báo cáo đã chốt.");
        var payload = ReadPayload(snapshot);
        if (payload is null) return (null, "Dữ liệu báo cáo đã chốt không hợp lệ.");
        if (payload.Projects.Any(x => !access.CanViewProject(x.ProjectId)))
            return (null, "Phạm vi dự án hiện tại không bao gồm toàn bộ báo cáo đã chốt.");
        if (preview && !access.Has(RoleNames.ProjectDirector))
            return (null, "Không có quyền xem trước bản công bố.");
        var client = preview || access.IsClient && snapshot.PublishedToClientAt.HasValue;
        if (!client && !ProgressReportService.CanViewLive(access)) return (null, "Báo cáo chưa được công bố.");
        var selected = payload.Projects.Select(x =>
            new QualitySnapshotProjectRead(x.ProjectId, client ? x.Client : x.Internal)).ToArray();
        foreach (var project in selected)
            if (!await CanReadAllAsync(project, access, client, ct))
                return (null, "Quyền hiện tại không bao gồm toàn bộ dữ liệu trong báo cáo đã chốt.");
        return (new QualitySnapshotRead(snapshot.Id, snapshot.PeriodStartUtc, snapshot.PeriodEndUtc,
            snapshot.GeneratedAt, snapshot.GeneratedByNameSnapshot, snapshot.PublishedToClientAt,
            snapshot.RowVersion, access.Has(RoleNames.ProjectDirector) && snapshot.GeneratedById != userId &&
            !snapshot.PublishedToClientAt.HasValue && payload.Projects.All(x => access.CanWrite(x.ProjectId)),
            selected, access.IsManager || access.Has(RoleNames.SiteManager) ||
            access.Has(RoleNames.SupervisingEngineer) || access.Has(RoleNames.MaterialsStaff) ||
            access.IsClient && snapshot.PublishedToClientAt.HasValue), null);
    }

    private async Task<bool> CanReadAllAsync(QualitySnapshotProjectRead project, Task12Access access,
        bool client, CancellationToken ct)
    {
        var quality = QualityAccess.ForScope(client ? access.Scope : access.WithoutClientRole().Scope);
        var incidents = quality.Incidents(db.Incidents.AsNoTracking()).Where(x => x.ProjectId == project.ProjectId);
        var inspections = quality.Inspections(db.InspectionRequests.AsNoTracking()).Where(x => x.ProjectId == project.ProjectId);
        if (client)
            incidents = incidents.Where(x => !x.IsInternal);
        else if (!quality.IsManager)
        {
            var materials = access.Has(RoleNames.MaterialsStaff);
            var worker = access.Has(RoleNames.Worker);
            var userId = access.UserId;
            incidents = incidents.Where(x => materials && x.Category == IncidentCategory.Materials ||
                worker && x.Task != null && x.Task.ProjectId == x.ProjectId &&
                x.Task.Assignments.Any(a => a.UserId == userId));
            inspections = inspections.Where(x => materials && x.IsMaterialsRelated ||
                worker && x.Task.Assignments.Any(a => a.UserId == userId));
        }
        var incidentIds = project.Report.Incidents.Select(x => x.Id).Distinct().ToArray();
        var rfiIds = project.Report.Rfis.Select(x => x.Id).Distinct().ToArray();
        var inspectionPairs = project.Report.Inspections.SelectMany(x =>
            x.History.Select(y => (x.TaskId, y.Id)).Concat(x.Latest is null ? [] : [(x.TaskId, x.Latest.Id)])).ToArray();
        var inspectionIds = inspectionPairs.Select(x => x.Id).Distinct().ToArray();
        var visibleInspections = await inspections.Where(x => inspectionIds.Contains(x.Id))
            .Select(x => new { x.TaskId, x.Id }).ToArrayAsync(ct);
        var visiblePairs = visibleInspections.Select(x => (x.TaskId, x.Id)).ToHashSet();
        return await incidents.CountAsync(x => incidentIds.Contains(x.Id), ct) == incidentIds.Length &&
            await quality.Rfis(db.RfiRequests.AsNoTracking()).CountAsync(x =>
                x.ProjectId == project.ProjectId && rfiIds.Contains(x.Id), ct) == rfiIds.Length &&
            inspectionPairs.All(visiblePairs.Contains);
    }

    public Task<(bool Succeeded, string? Error)> PublishAsync(int id, Guid rowVersion, string userId,
        string? reason, CancellationToken ct = default) =>
        Task12Transaction.RunAsync(db, logger, async () =>
        {
            var access = await Task12Access.LoadAsync(db, userId, ct);
            var snapshot = await db.ReportSnapshots.SingleOrDefaultAsync(x =>
                x.Id == id && x.ReportType == ProjectReportType.Quality.ToString(), ct);
            var payload = snapshot is null ? null : ReadPayload(snapshot);
            if (access is null || snapshot is null || payload is null || !access.Has(RoleNames.ProjectDirector) ||
                snapshot.GeneratedById == userId || snapshot.PublishedToClientAt.HasValue ||
                payload.Projects.Any(x => !access.CanWrite(x.ProjectId)) || reason?.Length > 1000 ||
                access.IsAdmin && string.IsNullOrWhiteSpace(reason))
                return (false, "Không có quyền công bố độc lập hoặc báo cáo không hợp lệ.");
            if (snapshot.RowVersion != rowVersion) return (false, Task12Rules.Conflict);
            foreach (var project in payload.Projects)
                if (!await CanReadAllAsync(new QualitySnapshotProjectRead(project.ProjectId, project.Client), access, true, ct))
                    return (false, "Không thể công bố vì quyền hoặc dữ liệu nguồn đã thay đổi.");
            snapshot.PublishedToClientAt = clock.GetUtcNow().UtcDateTime;
            snapshot.PublishedToClientById = userId;
            snapshot.PublicationReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
            if (access.IsAdmin)
                foreach (var project in payload.Projects)
                    db.Set<Task12AuditLog>().Add(new Task12AuditLog
                    {
                        ProjectId = project.ProjectId, Action = "QualitySnapshotPublished", ActorId = userId,
                        ActorNameSnapshot = access.Name, Reason = reason!.Trim(), CreatedAt = snapshot.PublishedToClientAt.Value
                    });
            return (true, null);
        }, ct);

    private QualitySnapshotPayload? ReadPayload(ReportSnapshot snapshot)
    {
        try
        {
            var payload = JsonSerializer.Deserialize<QualitySnapshotPayload>(snapshot.PayloadJson);
            var filter = JsonSerializer.Deserialize<FilterMetadata>(snapshot.FilterCriteriaJson);
            if (payload?.Projects is null || payload.Projects.Count == 0 || snapshot.IncludesFinancialData ||
                snapshot.PeriodStartUtc >= snapshot.PeriodEndUtc ||
                payload.Projects.Any(x => x is null || x.ProjectId <= 0 ||
                    !Valid(x.Internal) || !Valid(x.Client)) ||
                payload.Projects.Select(x => x.ProjectId).Distinct().Count() != payload.Projects.Count ||
                filter?.ProjectIds is null || !filter.ProjectIds.OrderBy(x => x)
                    .SequenceEqual(payload.Projects.Select(x => x.ProjectId).OrderBy(x => x)) ||
                (payload.Projects.Count == 1 ? snapshot.ProjectId != payload.Projects[0].ProjectId : snapshot.ProjectId.HasValue))
            {
                logger.LogError("Payload báo cáo chất lượng {Id} không hợp lệ.", snapshot.Id);
                return null;
            }
            return payload;
        }
        catch (JsonException ex)
        {
            logger.LogError(ex, "Không đọc được payload báo cáo chất lượng {Id}.", snapshot.Id);
            return null;
        }
    }

    private static bool Valid(QualityReportViewModel? report) =>
        report is not null && !string.IsNullOrWhiteSpace(report.ProjectCode) &&
        report.Incidents is not null && report.Rfis is not null && report.Inspections is not null &&
        report.Incidents.All(x => x is not null && x.Id > 0) &&
        report.Rfis.All(x => x is not null && x.Id > 0) &&
        report.Inspections.All(x => x is not null && x.TaskId > 0 && x.History is not null &&
            x.History.All(y => y is not null && y.Id > 0) && (x.Latest is null || x.Latest.Id > 0));

    private sealed record FilterMetadata(IReadOnlyList<int> ProjectIds);
}
