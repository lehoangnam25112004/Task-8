using System.Text.Json;
using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Helpers;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace ConstructionProjectManagement.Services;

public sealed class CostSnapshotService(ApplicationDbContext db, CostReportService reports,
    TimeProvider clock, ILogger<CostSnapshotService> logger)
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
            var projects = new List<CostSnapshotProject>();
            foreach (var projectId in input.ProjectIds.OrderBy(x => x))
            {
                var (report, error) = await reports.GetForSnapshotAsync(new CostReportFilter
                {
                    ProjectId = projectId, StartDate = input.StartDate, EndDate = input.EndDate
                }, userId, ct);
                if (report is null) return (false, error);
                var end = input.EndDate.Date.AddDays(1);
                var cutoff = Task12Rules.DateToUtc(end);
                var budget = await db.ProjectBudgetVersions.AsNoTracking().Where(x =>
                    x.ProjectId == projectId && x.ApprovedAt != null &&
                    x.Status != BudgetVersionStatus.Draft && x.EffectiveDate < cutoff)
                    .OrderByDescending(x => x.EffectiveDate).ThenByDescending(x => x.VersionNo).FirstOrDefaultAsync(ct);
                var expenses = await db.ProjectExpenses.AsNoTracking().Include(x => x.Task).Where(x =>
                    x.ProjectId == projectId && !x.IsDeleted && x.Status != ExpenseStatus.Rejected).ToArrayAsync(ct);
                var confirmed = expenses.Where(x => x.Status == ExpenseStatus.Confirmed &&
                    Task12Rules.ExpenseLocalDate(x) < end).ToArray();
                var internalExpenses = expenses.Where(x =>
                    Task12Rules.ExpenseLocalDate(x) >= input.StartDate.Date && Task12Rules.ExpenseLocalDate(x) < end ||
                    x.Status == ExpenseStatus.Confirmed && Task12Rules.ExpenseLocalDate(x) < end).ToArray();
                static CostSnapshotExpenseSource Source(ProjectExpense x) => new(x.Id, x.TaskId, x.WorkItemId, x.Task?.WorkItemId, x.RowVersion);
                var sources = new CostSnapshotSources(budget?.Id, budget?.RowVersion,
                    internalExpenses.Select(Source).ToArray(), confirmed.Select(Source).ToArray(),
                    report.WorkItems.Select(x => x.Id).ToArray(), report.Maintenance.Select(x => x.Id).ToArray());
                var client = new CostSnapshotClientReport(report.ProjectCode, report.CurrencyCode,
                    report.RetrievedAtUtc, report.ConfirmedToCutoff, report.Baseline, report.Variance);
                projects.Add(new CostSnapshotProject(projectId, report, client, sources));
            }
            snapshot = new ReportSnapshot
            {
                ProjectId = projects.Count == 1 ? projects[0].ProjectId : null,
                ReportType = ProjectReportType.Cost.ToString(),
                PeriodStartUtc = Task12Rules.DateToUtc(input.StartDate),
                PeriodEndUtc = Task12Rules.DateToUtc(input.EndDate.Date.AddDays(1)),
                FilterCriteriaJson = JsonSerializer.Serialize(new { ProjectIds = projects.Select(x => x.ProjectId).ToArray() }),
                PayloadJson = JsonSerializer.Serialize(new CostSnapshotPayload(projects)),
                IncludesFinancialData = true, GeneratedById = userId,
                GeneratedByNameSnapshot = access.Name, GeneratedAt = clock.GetUtcNow().UtcDateTime
            };
            db.ReportSnapshots.Add(snapshot);
            if (access.IsAdmin)
                foreach (var project in projects)
                    db.Set<Task12AuditLog>().Add(new Task12AuditLog
                    {
                        ProjectId = project.ProjectId, Action = "CostSnapshotCreated", ActorId = userId,
                        ActorNameSnapshot = access.Name, Reason = input.Reason!.Trim(), CreatedAt = snapshot.GeneratedAt
                    });
            return (true, null);
        }, ct);
        return result.Succeeded ? (snapshot!.Id, null) : (null, result.Error);
    }

    public Task<(CostSnapshotRead? Data, string? Error)> GetAsync(int id, string userId, CancellationToken ct = default) =>
        ReadAsync(id, userId, false, false, ct);
    public Task<(CostSnapshotRead? Data, string? Error)> GetClientPreviewAsync(int id, string userId, CancellationToken ct = default) =>
        ReadAsync(id, userId, true, false, ct);
    public Task<(CostSnapshotRead? Data, string? Error)> GetForExportAsync(int id, string userId, CancellationToken ct = default) =>
        ReadAsync(id, userId, false, true, ct);

    private async Task<(CostSnapshotRead? Data, string? Error)> ReadAsync(int id, string userId,
        bool preview, bool export, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is not null) return await GetCoreAsync(id, userId, preview, export, ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var result = await GetCoreAsync(id, userId, preview, export, ct);
        await tx.CommitAsync(ct);
        return result;
    }

    private async Task<(CostSnapshotRead? Data, string? Error)> GetCoreAsync(int id, string userId,
        bool preview, bool export, CancellationToken ct)
    {
        var access = await Task12Access.LoadAsync(db, userId, ct);
        var snapshot = await db.ReportSnapshots.AsNoTracking().SingleOrDefaultAsync(x =>
            x.Id == id && x.ReportType == ProjectReportType.Cost.ToString(), ct);
        if (access is null || snapshot is null) return (null, "Không có quyền xem báo cáo đã chốt.");
        var payload = ReadPayload(snapshot);
        if (payload is null) return (null, "Dữ liệu báo cáo đã chốt không hợp lệ.");
        if (payload.Projects.Any(x => !access.CanViewProject(x.ProjectId)))
            return (null, "Phạm vi dự án hiện tại không bao gồm toàn bộ báo cáo đã chốt.");
        if (preview && !access.Has(RoleNames.ProjectDirector))
            return (null, "Không có quyền xem trước bản công bố.");
        var client = preview || access.IsClient && snapshot.PublishedToClientAt.HasValue;
        if (!client && !access.IsManager) return (null, "Báo cáo chưa được công bố.");
        var canExport = !preview && (access.IsManager || access.IsClient && snapshot.PublishedToClientAt.HasValue);
        if (export && !canExport) return (null, "Không có quyền xuất báo cáo này.");
        foreach (var project in payload.Projects)
            if (!await CanReadAllAsync(project, access, client, ct))
                return (null, "Quyền hiện tại không bao gồm toàn bộ dữ liệu trong báo cáo đã chốt.");
        var selected = payload.Projects.Select(x => new CostSnapshotProjectRead(x.ProjectId, x.Client.ProjectCode,
            !client && access.CanSeeMoney ? x.Internal : null, client ? x.Client : null)).ToArray();
        return (new CostSnapshotRead(snapshot.Id, snapshot.PeriodStartUtc, snapshot.PeriodEndUtc,
            snapshot.GeneratedAt, snapshot.GeneratedByNameSnapshot, snapshot.PublishedToClientAt, snapshot.RowVersion,
            access.Has(RoleNames.ProjectDirector) && snapshot.GeneratedById != userId &&
            !snapshot.PublishedToClientAt.HasValue && payload.Projects.All(x => access.CanWrite(x.ProjectId)),
            canExport, selected), null);
    }

    private async Task<bool> CanReadAllAsync(CostSnapshotProject project, Task12Access access, bool client, CancellationToken ct)
    {
        var sources = project.Sources;
        var expected = client ? sources.ConfirmedExpenses : sources.InternalExpenses;
        var ids = expected.Select(x => x.Id).ToArray();
        var current = await db.ProjectExpenses.AsNoTracking().Include(x => x.Task).Where(x =>
            x.ProjectId == project.ProjectId && ids.Contains(x.Id)).ToArrayAsync(ct);
        var byId = current.ToDictionary(x => x.Id);
        if (expected.Any(x => !byId.TryGetValue(x.Id, out var expense) || expense.IsDeleted ||
            expense.TaskId != x.TaskId || expense.WorkItemId != x.WorkItemId || expense.Task?.WorkItemId != x.TaskWorkItemId ||
            (client ? expense.Status != ExpenseStatus.Confirmed : !access.CanViewExpense(expense))))
            return false;
        var taskIds = expected.Where(x => x.TaskId.HasValue).Select(x => x.TaskId!.Value).Distinct().ToArray();
        if (await db.Tasks.AsNoTracking().CountAsync(x => x.ProjectId == project.ProjectId && taskIds.Contains(x.Id), ct) != taskIds.Length)
            return false;
        var workIds = client ? expected.Select(x => x.WorkItemId ?? x.TaskWorkItemId)
                .Where(x => x.HasValue).Select(x => x!.Value).Distinct().ToArray()
            : sources.WorkItemIds.ToArray();
        if (await db.WorkItems.AsNoTracking().CountAsync(x => x.ProjectId == project.ProjectId && workIds.Contains(x.Id), ct) != workIds.Length)
            return false;
        if (sources.BudgetId.HasValue && !await db.ProjectBudgetVersions.AsNoTracking().AnyAsync(x =>
            x.Id == sources.BudgetId && x.ProjectId == project.ProjectId && x.ApprovedAt != null &&
            x.Status != BudgetVersionStatus.Draft, ct)) return false;
        if (!client && await db.EquipmentMaintenanceLogs.AsNoTracking().CountAsync(x =>
            x.ProjectId == project.ProjectId && sources.MaintenanceIds.Contains(x.Id), ct) != sources.MaintenanceIds.Count)
            return false;
        return true;
    }

    public Task<(bool Succeeded, string? Error)> PublishAsync(int id, Guid rowVersion, string userId,
        string? reason, CancellationToken ct = default) =>
        Task12Transaction.RunAsync(db, logger, async () =>
        {
            var access = await Task12Access.LoadAsync(db, userId, ct);
            var snapshot = await db.ReportSnapshots.SingleOrDefaultAsync(x =>
                x.Id == id && x.ReportType == ProjectReportType.Cost.ToString(), ct);
            var payload = snapshot is null ? null : ReadPayload(snapshot);
            if (access is null || snapshot is null || payload is null || !access.Has(RoleNames.ProjectDirector) ||
                snapshot.GeneratedById == userId || snapshot.PublishedToClientAt.HasValue ||
                payload.Projects.Any(x => !access.CanWrite(x.ProjectId)) || reason?.Length > 1000 ||
                access.IsAdmin && string.IsNullOrWhiteSpace(reason))
                return (false, "Không có quyền công bố độc lập hoặc báo cáo không hợp lệ.");
            if (snapshot.RowVersion != rowVersion) return (false, Task12Rules.Conflict);
            foreach (var project in payload.Projects)
                if (!await CanReadAllAsync(project, access, true, ct))
                    return (false, "Không thể công bố vì quyền hoặc dữ liệu nguồn đã thay đổi.");
            snapshot.PublishedToClientAt = clock.GetUtcNow().UtcDateTime;
            snapshot.PublishedToClientById = userId;
            snapshot.PublicationReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
            if (access.IsAdmin)
                foreach (var project in payload.Projects)
                    db.Set<Task12AuditLog>().Add(new Task12AuditLog
                    {
                        ProjectId = project.ProjectId, Action = "CostSnapshotPublished", ActorId = userId,
                        ActorNameSnapshot = access.Name, Reason = reason!.Trim(), CreatedAt = snapshot.PublishedToClientAt.Value
                    });
            return (true, null);
        }, ct);

    private CostSnapshotPayload? ReadPayload(ReportSnapshot snapshot)
    {
        try
        {
            var payload = JsonSerializer.Deserialize<CostSnapshotPayload>(snapshot.PayloadJson);
            var filter = JsonSerializer.Deserialize<FilterMetadata>(snapshot.FilterCriteriaJson);
            if (payload?.Projects is null || payload.Projects.Count == 0 || !snapshot.IncludesFinancialData ||
                snapshot.PeriodStartUtc >= snapshot.PeriodEndUtc ||
                payload.Projects.Any(x => !ValidProject(x)) ||
                payload.Projects.Select(x => x.ProjectId).Distinct().Count() != payload.Projects.Count ||
                filter?.ProjectIds is null || !filter.ProjectIds.OrderBy(x => x)
                    .SequenceEqual(payload.Projects.Select(x => x.ProjectId).OrderBy(x => x)) ||
                (payload.Projects.Count == 1 ? snapshot.ProjectId != payload.Projects[0].ProjectId : snapshot.ProjectId.HasValue))
            {
                logger.LogError("Payload báo cáo chi phí {Id} không hợp lệ.", snapshot.Id);
                return null;
            }
            return payload;
        }
        catch (JsonException ex)
        {
            logger.LogError(ex, "Không đọc được payload báo cáo chi phí {Id}.", snapshot.Id);
            return null;
        }
    }

    private static bool ValidProject(CostSnapshotProject? project)
    {
        if (project is null || project.ProjectId <= 0 || project.Internal is null || project.Client is null ||
            project.Sources is null) return false;
        var report = project.Internal;
        var client = project.Client;
        var sources = project.Sources;
        if (report.ProjectId != project.ProjectId || string.IsNullOrWhiteSpace(client.ProjectCode) ||
            report.ProjectCode != client.ProjectCode || report.CurrencyCode != client.CurrencyCode ||
            report.RetrievedAtUtc != client.RetrievedAtUtc || report.ConfirmedToCutoff != client.ConfirmedToCutoff ||
            report.Baseline != client.Baseline || report.Variance != client.Variance ||
            report.Categories is null || report.WorkItems is null || report.Maintenance is null || report.Expenses is null ||
            sources.InternalExpenses is null || sources.ConfirmedExpenses is null ||
            sources.WorkItemIds is null || sources.MaintenanceIds is null ||
            report.Categories.Any(x => x is null) || report.WorkItems.Any(x => x is null || x.Id <= 0) ||
            report.Maintenance.Any(x => x is null || x.Id <= 0) || report.Expenses.Any(x => x is null || x.Id <= 0) ||
            sources.InternalExpenses.Any(x => x is null || x.Id <= 0) ||
            sources.ConfirmedExpenses.Any(x => x is null || x.Id <= 0) ||
            sources.BudgetId.HasValue != report.Baseline.HasValue ||
            sources.BudgetId.HasValue != sources.BudgetVersion.HasValue) return false;
        var internalIds = sources.InternalExpenses.Select(x => x.Id).ToHashSet();
        var confirmedIds = sources.ConfirmedExpenses.Select(x => x.Id).ToHashSet();
        var sourceSet = sources.InternalExpenses.ToHashSet();
        var workIds = sources.WorkItemIds.ToHashSet();
        var maintenanceIds = sources.MaintenanceIds.ToHashSet();
        return internalIds.Count == sources.InternalExpenses.Count && confirmedIds.Count == sources.ConfirmedExpenses.Count &&
            workIds.Count == sources.WorkItemIds.Count && maintenanceIds.Count == sources.MaintenanceIds.Count &&
            sources.ConfirmedExpenses.All(sourceSet.Contains) &&
            report.WorkItems.Count == workIds.Count && report.WorkItems.All(x => workIds.Contains(x.Id)) &&
            report.Maintenance.Count == maintenanceIds.Count && report.Maintenance.All(x => maintenanceIds.Contains(x.Id)) &&
            report.Expenses.All(x => internalIds.Contains(x.Id));
    }

    private sealed record FilterMetadata(IReadOnlyList<int> ProjectIds);
}
