using System.Text.Json;
using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Helpers;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace ConstructionProjectManagement.Services;

public sealed class ProgressSnapshotService(ApplicationDbContext db, ProgressReportService progress,
    TimeProvider clock, ILogger<ProgressSnapshotService> logger)
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<(int? Id, string? Error)> CreateAsync(ProgressSnapshotCreate input, string userId,
        CancellationToken ct = default)
    {
        ReportSnapshot? snapshot = null;
        var result = await Task12Transaction.RunAsync(db, logger, async () =>
        {
            var access = await Task12Access.LoadAsync(db, userId, ct);
            if (access is null || !access.CanGenerateSnapshot || input.ProjectIds.Count == 0 ||
                input.ProjectIds.Any(id => !access.CanWrite(id)) ||
                input.ProjectIds.Distinct().Count() != input.ProjectIds.Count ||
                input.Reason?.Length > 1000 ||
                access.IsAdmin && (string.IsNullOrWhiteSpace(input.Reason) || input.Reason.Length > 1000))
                return (false, "Không có quyền chốt báo cáo, dự án không hợp lệ hoặc thiếu lý do của quản trị viên.");
            if (input.StartDate == default || input.EndDate == default ||
                input.StartDate.Date == DateTime.MinValue.Date || input.EndDate.Date == DateTime.MaxValue.Date ||
                input.StartDate.Date > input.EndDate.Date)
                return (false, "Kỳ báo cáo không hợp lệ.");
            var projects = new List<ProgressSnapshotProject>();
            foreach (var id in input.ProjectIds.OrderBy(x => x))
            {
                var (report, error) = await progress.GetAsync(new ProgressReportFilter
                {
                    ProjectId = id, StartDate = input.StartDate, EndDate = input.EndDate
                }, userId, ct);
                if (report is null) return (false, error);
                projects.Add(new ProgressSnapshotProject(id, report));
            }
            snapshot = new ReportSnapshot
            {
                ProjectId = projects.Count == 1 ? projects[0].ProjectId : null,
                ReportType = ProjectReportType.Progress.ToString(),
                PeriodStartUtc = Task12Rules.DateToUtc(input.StartDate),
                PeriodEndUtc = Task12Rules.DateToUtc(input.EndDate.Date.AddDays(1)),
                FilterCriteriaJson = JsonSerializer.Serialize(new { ProjectIds = projects.Select(x => x.ProjectId).ToArray() }),
                PayloadJson = JsonSerializer.Serialize(new ProgressSnapshotPayload(projects)),
                IncludesFinancialData = false, GeneratedById = userId,
                GeneratedByNameSnapshot = access.Name, GeneratedAt = Now
            };
            db.ReportSnapshots.Add(snapshot);
            if (access.IsAdmin)
                foreach (var project in projects)
                    db.Set<Task12AuditLog>().Add(new Task12AuditLog
                    {
                        ProjectId = project.ProjectId, Action = "ProgressSnapshotCreated", ActorId = userId,
                        ActorNameSnapshot = access.Name, Reason = input.Reason!.Trim(), CreatedAt = Now
                    });
            return (true, null);
        }, ct);
        return result.Succeeded ? (snapshot!.Id, null) : (null, result.Error);
    }

    public async Task<(ProgressSnapshotRead? Data, string? Error)> GetAsync(int id, string userId,
        CancellationToken ct = default)
    {
        if (db.Database.CurrentTransaction is not null) return await GetCoreAsync(id, userId, ct);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var result = await GetCoreAsync(id, userId, ct);
        await transaction.CommitAsync(ct);
        return result;
    }

    public async Task<(ProgressSnapshotRead? Data, string? Error)> GetForExportAsync(int id, string userId,
        CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var access = await Task12Access.LoadAsync(db, userId, ct);
        var (snapshot, error) = await GetCoreAsync(id, userId, ct);
        if (access is null || snapshot is null) return (null, error ?? "Không có quyền xuất báo cáo.");
        if (!snapshot.CanExport)
            return (null, "Không có quyền xuất báo cáo này.");
        await transaction.CommitAsync(ct);
        return (snapshot, null);
    }

    private async Task<(ProgressSnapshotRead? Data, string? Error)> GetCoreAsync(int id, string userId,
        CancellationToken ct)
    {
        var access = await Task12Access.LoadAsync(db, userId, ct);
        var snapshot = await db.ReportSnapshots.AsNoTracking().SingleOrDefaultAsync(x =>
            x.Id == id && x.ReportType == ProjectReportType.Progress.ToString(), ct);
        if (access is null || snapshot is null) return (null, "Không có quyền xem báo cáo đã chốt.");
        var payload = ReadPayload(snapshot);
        if (payload is null) return (null, "Dữ liệu báo cáo đã chốt không hợp lệ.");
        if (payload.Projects.Any(x => !access.CanViewProject(x.ProjectId)))
            return (null, "Phạm vi dự án hiện tại không bao gồm toàn bộ báo cáo đã chốt.");
        var publishedClient = access.IsClient && snapshot.PublishedToClientAt.HasValue;
        var rows = payload.Projects.SelectMany(x => x.Report.Tasks.Select(task => (x.ProjectId, task.Id))).ToArray();
        var ids = rows.Select(x => x.Id).Distinct().ToArray();
        if (publishedClient)
        {
            var current = await db.Tasks.AsNoTracking().Where(x => ids.Contains(x.Id))
                .Select(x => new { x.Id, x.ProjectId }).ToArrayAsync(ct);
            var currentPairs = current.Select(x => (x.ProjectId, x.Id)).ToHashSet();
            if (rows.Any(x => !currentPairs.Contains(x)))
                return (null, "Phạm vi hiện tại không bao gồm toàn bộ công việc trong báo cáo đã chốt.");
        }
        else
        {
            if (!ProgressReportService.CanViewLive(access)) return (null, "Báo cáo chưa được công bố.");
            var visible = await progress.VisibleTasks(db.Tasks.AsNoTracking(), access, userId)
                .Where(x => ids.Contains(x.Id)).Select(x => new { x.Id, x.ProjectId }).ToArrayAsync(ct);
            var visiblePairs = visible.Select(x => (x.ProjectId, x.Id)).ToHashSet();
            if (rows.Any(x => !visiblePairs.Contains(x)))
                return (null, "Quyền hiện tại không bao gồm toàn bộ công việc trong báo cáo đã chốt.");
        }
        return (new ProgressSnapshotRead(snapshot.Id, snapshot.PeriodStartUtc, snapshot.PeriodEndUtc,
            snapshot.GeneratedAt, snapshot.GeneratedByNameSnapshot, snapshot.PublishedToClientAt, snapshot.RowVersion,
            access.Has(RoleNames.ProjectDirector) && snapshot.GeneratedById != userId &&
            !snapshot.PublishedToClientAt.HasValue && payload.Projects.All(x => access.CanWrite(x.ProjectId)),
            access.IsManager || access.Has(RoleNames.SiteManager) || access.Has(RoleNames.SupervisingEngineer) ||
            access.Has(RoleNames.MaterialsStaff) || access.IsClient && snapshot.PublishedToClientAt.HasValue,
            payload), null);
    }

    public Task<(bool Succeeded, string? Error)> PublishAsync(int id, Guid rowVersion, string userId,
        string? reason, CancellationToken ct = default) =>
        Task12Transaction.RunAsync(db, logger, async () =>
        {
            var access = await Task12Access.LoadAsync(db, userId, ct);
            var snapshot = await db.ReportSnapshots.SingleOrDefaultAsync(x =>
                x.Id == id && x.ReportType == ProjectReportType.Progress.ToString(), ct);
            var payload = snapshot is null ? null : ReadPayload(snapshot);
            if (access is null || snapshot is null || payload is null || !access.Has(RoleNames.ProjectDirector) ||
                snapshot.GeneratedById == userId || snapshot.PublishedToClientAt.HasValue ||
                payload.Projects.Any(x => !access.CanWrite(x.ProjectId)) ||
                reason?.Length > 1000 ||
                access.IsAdmin && (string.IsNullOrWhiteSpace(reason) || reason.Length > 1000))
                return (false, "Không có quyền công bố độc lập hoặc báo cáo không hợp lệ.");
            if (snapshot.RowVersion != rowVersion) return (false, Task12Rules.Conflict);
            snapshot.PublishedToClientAt = Now;
            snapshot.PublishedToClientById = userId;
            snapshot.PublicationReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
            if (access.IsAdmin)
                foreach (var project in payload.Projects)
                    db.Set<Task12AuditLog>().Add(new Task12AuditLog
                    {
                        ProjectId = project.ProjectId, Action = "ProgressSnapshotPublished", ActorId = userId,
                        ActorNameSnapshot = access.Name, Reason = reason!.Trim(), CreatedAt = Now
                    });
            return (true, null);
        }, ct);

    private ProgressSnapshotPayload? ReadPayload(ReportSnapshot snapshot)
    {
        try
        {
            var payload = JsonSerializer.Deserialize<ProgressSnapshotPayload>(snapshot.PayloadJson);
            var filter = JsonSerializer.Deserialize<ProgressSnapshotFilterMetadata>(snapshot.FilterCriteriaJson);
            if (payload?.Projects is null || payload.Projects.Count == 0 ||
                payload.Projects.Any(x => x is null || x.Report?.Tasks is null ||
                    string.IsNullOrWhiteSpace(x.Report.ProjectCode) ||
                    x.ProjectId <= 0 || x.Report.Tasks.Any(task => task is null || task.Id <= 0)) ||
                payload.Projects.Select(x => x.ProjectId).Distinct().Count() != payload.Projects.Count ||
                snapshot.IncludesFinancialData || snapshot.PeriodStartUtc >= snapshot.PeriodEndUtc ||
                filter?.ProjectIds is null || !filter.ProjectIds.OrderBy(x => x)
                    .SequenceEqual(payload.Projects.Select(x => x.ProjectId).OrderBy(x => x)) ||
                (payload.Projects.Count == 1
                    ? snapshot.ProjectId != payload.Projects[0].ProjectId
                    : snapshot.ProjectId.HasValue))
            {
                logger.LogError("Payload báo cáo tiến độ {Id} không hợp lệ.", snapshot.Id);
                return null;
            }
            return payload;
        }
        catch (JsonException ex)
        {
            logger.LogError(ex, "Không đọc được payload báo cáo tiến độ {Id}.", snapshot.Id);
            return null;
        }
    }

    private sealed record ProgressSnapshotFilterMetadata(IReadOnlyList<int> ProjectIds);
}
