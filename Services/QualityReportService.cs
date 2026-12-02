using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Helpers;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace ConstructionProjectManagement.Services;

public sealed class QualityReportService(ApplicationDbContext db, TimeProvider clock)
{
    public async Task<(QualityReportViewModel? Data, string? Error)> GetAsync(
        QualityReportFilter filter, string userId, CancellationToken ct = default)
    {
        if (db.Database.CurrentTransaction is not null)
            return await GetCoreAsync(filter, userId, ct);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var result = await GetCoreAsync(filter, userId, ct);
        await transaction.CommitAsync(ct);
        return result;
    }

    private async Task<(QualityReportViewModel? Data, string? Error)> GetCoreAsync(
        QualityReportFilter filter, string userId, CancellationToken ct)
    {
        var access = await Task12Access.LoadAsync(db, userId, ct);
        if (access is null || !ProgressReportService.CanViewLive(access) || !access.CanViewProject(filter.ProjectId))
            return (null, "Không có quyền xem báo cáo chất lượng trong dự án này.");
        if (filter.StartDate == default || filter.EndDate == default || filter.StartDate.Date == DateTime.MinValue.Date ||
            filter.StartDate.Date > filter.EndDate.Date || filter.EndDate.Date == DateTime.MaxValue.Date)
            return (null, "Kỳ báo cáo không hợp lệ.");

        var roles = access.Scope.Roles.Where(x => x != RoleNames.ClientRepresentative).ToArray();
        var quality = await QualityAccess.LoadAsync(db, userId, roles, ct);
        if (quality is null || !quality.ProjectIds.Contains(filter.ProjectId))
            return (null, "Không có quyền xem dữ liệu chất lượng trong dự án này.");
        var startUtc = Task12Rules.DateToUtc(filter.StartDate);
        var endUtc = Task12Rules.DateToUtc(filter.EndDate.Date.AddDays(1));
        var project = await db.Projects.AsNoTracking().SingleAsync(x => x.Id == filter.ProjectId, ct);

        var incidents = quality.Incidents(db.Incidents.AsNoTracking()).Where(x => x.ProjectId == project.Id);
        var inspections = quality.Inspections(db.InspectionRequests.AsNoTracking()).Where(x => x.ProjectId == project.Id);
        if (!quality.IsManager)
        {
            var materials = access.Has(RoleNames.MaterialsStaff);
            var worker = access.Has(RoleNames.Worker);
            incidents = incidents.Where(x =>
                materials && x.Category == IncidentCategory.Materials ||
                worker && x.Task != null && x.Task.ProjectId == x.ProjectId &&
                    x.Task.Assignments.Any(assignment => assignment.UserId == userId));
            inspections = inspections.Where(x =>
                materials && x.IsMaterialsRelated ||
                worker && x.Task.Assignments.Any(assignment => assignment.UserId == userId));
        }
        var incidentRows = await incidents.Where(x => (x.OccurredAt ?? x.CreatedAt) >= startUtc &&
                (x.OccurredAt ?? x.CreatedAt) < endUtc)
            .OrderBy(x => x.OccurredAt ?? x.CreatedAt).ThenBy(x => x.Id)
            .Select(x => new QualityIncidentRow(x.Id, x.Title, x.OccurredAt ?? x.CreatedAt, x.Status, x.RowVersion))
            .ToArrayAsync(ct);
        var rfiRows = await quality.Rfis(db.RfiRequests.AsNoTracking())
            .Where(x => x.ProjectId == project.Id && x.CreatedAt >= startUtc && x.CreatedAt < endUtc)
            .OrderBy(x => x.CreatedAt).ThenBy(x => x.Id)
            .Select(x => new QualityRfiRow(x.Id, x.Subject, x.CreatedAt, x.Status, x.RowVersion)).ToArrayAsync(ct);
        var periodInspections = await inspections.Where(x => x.RequestedAt >= startUtc && x.RequestedAt < endUtc)
            .OrderBy(x => x.RequestedAt).ThenBy(x => x.Id)
            .Select(x => new { x.Id, x.TaskId, x.Task.Title, x.RequestedAt, x.Result, x.RowVersion }).ToArrayAsync(ct);
        var taskIds = periodInspections.Select(x => x.TaskId).Distinct().ToArray();
        var latestIds = (await db.InspectionRequests.AsNoTracking()
            .Where(x => x.ProjectId == project.Id && taskIds.Contains(x.TaskId))
            .OrderByDescending(x => x.RequestedAt).ThenByDescending(x => x.Id)
            .Select(x => new { x.TaskId, x.Id }).ToArrayAsync(ct))
            .GroupBy(x => x.TaskId).ToDictionary(x => x.Key, x => x.First().Id);
        var ids = latestIds.Values.ToArray();
        var visibleLatest = (await inspections.Where(x => ids.Contains(x.Id))
            .Select(x => new { x.Id, x.RequestedAt, x.Result, x.RowVersion }).ToArrayAsync(ct))
            .ToDictionary(x => x.Id, x => new QualityInspectionRow(x.Id, x.RequestedAt, x.Result, x.RowVersion));

        return (new QualityReportViewModel
        {
            ProjectCode = project.ProjectCode,
            RetrievedAtUtc = clock.GetUtcNow().UtcDateTime,
            Incidents = incidentRows,
            Rfis = rfiRows,
            Inspections = periodInspections.GroupBy(x => x.TaskId).Select(group =>
            {
                var visible = visibleLatest.TryGetValue(latestIds[group.Key], out var latest);
                return new QualityInspectionGroup(group.Key, group.First().Title, visible, latest,
                    group.Select(x => new QualityInspectionRow(x.Id, x.RequestedAt, x.Result, x.RowVersion)).ToArray());
            }).ToArray()
        }, null);
    }
}
