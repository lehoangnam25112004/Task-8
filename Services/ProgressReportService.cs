using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.ViewModels;
using Microsoft.EntityFrameworkCore;
using TaskEntity = ConstructionProjectManagement.Models.Task;

namespace ConstructionProjectManagement.Services;

public sealed class ProgressReportService(ApplicationDbContext db, TimeProvider clock)
{
    public static bool CanViewLive(Task12Access access) =>
        access.Scope.Roles.Any(role => role != RoleNames.ClientRepresentative && RoleNames.All.Contains(role));

    public async Task<(ProgressReportViewModel? Data, string? Error)> GetAsync(
        ProgressReportFilter filter, string userId, CancellationToken ct = default)
    {
        if (db.Database.CurrentTransaction is not null)
            return await GetCoreAsync(filter, userId, ct);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var result = await GetCoreAsync(filter, userId, ct);
        await transaction.CommitAsync(ct);
        return result;
    }

    private async Task<(ProgressReportViewModel? Data, string? Error)> GetCoreAsync(
        ProgressReportFilter filter, string userId, CancellationToken ct)
    {
        var access = await Task12Access.LoadAsync(db, userId, ct);
        if (access is null || !CanViewLive(access) || !access.CanViewProject(filter.ProjectId))
            return (null, "Không có quyền xem báo cáo tiến độ trong dự án này.");
        if (filter.StartDate == default || filter.EndDate == default ||
            filter.StartDate.Date > filter.EndDate.Date || filter.EndDate.Date == DateTime.MaxValue.Date)
            return (null, "Kỳ báo cáo không hợp lệ.");

        var start = filter.StartDate.Date;
        var endExclusive = filter.EndDate.Date.AddDays(1);
        var project = await db.Projects.AsNoTracking().SingleAsync(x => x.Id == filter.ProjectId, ct);
        var query = VisibleTasks(db.Tasks.AsNoTracking(), access, userId).Where(x => x.ProjectId == project.Id &&
            !x.Children.Any() && x.PlannedStartDate < endExclusive && x.PlannedEndDate >= start);
        var tasks = await query.OrderBy(x => x.PlannedStartDate).ThenBy(x => x.Id)
            .Select(x => new ProgressReportRow(x.Id, x.Title, x.WorkItem != null ? x.WorkItem.WbsCode : null,
                x.PlannedStartDate, x.PlannedEndDate, x.ActualStartDate, x.ActualEndDate, x.Status, x.PercentComplete,
                x.ConcurrencyStamp))
            .ToArrayAsync(ct);
        return (new ProgressReportViewModel
        {
            ProjectCode = project.ProjectCode,
            RetrievedAtUtc = clock.GetUtcNow().UtcDateTime,
            Tasks = tasks
        }, null);
    }

    internal IQueryable<TaskEntity> VisibleTasks(IQueryable<TaskEntity> query, Task12Access access, string userId)
    {
        query = query.Where(task => access.ProjectIds.Contains(task.ProjectId));
        var full = access.IsManager || access.Has(RoleNames.SiteManager) || access.Has(RoleNames.SupervisingEngineer);
        if (!full)
        {
            var materials = access.Has(RoleNames.MaterialsStaff);
            var worker = access.Has(RoleNames.Worker);
            query = query.Where(task =>
                worker && task.Assignments.Any(assignment => assignment.UserId == userId) ||
                materials && (db.MaterialRequests.Any(request => request.ProjectId == task.ProjectId && request.TaskId == task.Id) ||
                    db.MaterialTransactions.Any(transaction => transaction.ProjectId == task.ProjectId && transaction.TaskId == task.Id)));
        }
        return query;
    }
}
