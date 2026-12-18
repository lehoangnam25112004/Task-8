using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Helpers;
using ConstructionProjectManagement.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace ConstructionProjectManagement.Services;

public sealed class HandoverReportService(ApplicationDbContext db, ProjectHandoverService handovers, TimeProvider clock)
{
    public Task<(HandoverReportViewModel? Data, string? Error)> GetAsync(
        HandoverReportFilter filter, string userId, CancellationToken ct = default) =>
        ExecuteAsync(filter, userId, false, ct);

    public Task<(HandoverReportViewModel? Data, string? Error)> GetAllAsync(
        DateTime startDate, DateTime endDate, string userId, CancellationToken ct = default) =>
        ExecuteAsync(new HandoverReportFilter { StartDate = startDate, EndDate = endDate }, userId, true, ct);

    private async Task<(HandoverReportViewModel? Data, string? Error)> ExecuteAsync(
        HandoverReportFilter filter, string userId, bool allProjects, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is not null) return await GetCoreAsync(filter, userId, allProjects, ct);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var result = await GetCoreAsync(filter, userId, allProjects, ct);
        await transaction.CommitAsync(ct);
        return result;
    }

    private async Task<(HandoverReportViewModel? Data, string? Error)> GetCoreAsync(
        HandoverReportFilter filter, string userId, bool allProjects, CancellationToken ct)
    {
        var access = await Task12Access.LoadAsync(db, userId, ct);
        if (access is null || !ProgressReportService.CanViewLive(access) ||
            !allProjects && !access.CanViewProject(filter.ProjectId))
            return (null, "Không có quyền xem báo cáo bàn giao trong dự án này.");
        if (filter.StartDate == default || filter.EndDate == default || filter.StartDate.Date == DateTime.MinValue.Date ||
            filter.StartDate.Date > filter.EndDate.Date || filter.EndDate.Date == DateTime.MaxValue.Date)
            return (null, "Kỳ báo cáo không hợp lệ.");
        var start = filter.StartDate.Date;
        var end = filter.EndDate.Date.AddDays(1);
        var startUtc = Task12Rules.DateToUtc(start);
        var endUtc = Task12Rules.DateToUtc(end);
        var projectIds = allProjects ? access.ProjectIds : [filter.ProjectId];
        var projectCode = allProjects ? string.Empty :
            await db.Projects.AsNoTracking().Where(x => x.Id == filter.ProjectId).Select(x => x.ProjectCode).SingleAsync(ct);
        var entries = await db.ProjectHandovers.AsNoTracking().Include(x => x.Checklist)
            .Where(x => projectIds.Contains(x.ProjectId) &&
                (x.Status == null && x.HandoverDate >= start && x.HandoverDate < end ||
                 x.Status != null && x.HandoverDate >= startUtc && x.HandoverDate < endUtc))
            .OrderBy(x => x.HandoverDate).ThenBy(x => x.Id).ToArrayAsync(ct);
        var result = new List<HandoverReadViewModel>();
        var internalAccess = access.WithoutClientRole();
        foreach (var entry in entries)
        {
            if (!await handovers.CanViewAsync(entry, internalAccess, ct)) continue;
            var (read, error) = await handovers.GetForReportAsync(entry.Id, access, ct);
            if (read is null) return (null, error ?? "Không thể đọc hồ sơ bàn giao.");
            result.Add(read);
        }
        return (new HandoverReportViewModel
        {
            ProjectCode = projectCode,
            RetrievedAtUtc = clock.GetUtcNow().UtcDateTime,
            Handovers = result
        }, null);
    }
}
