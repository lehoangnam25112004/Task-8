using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.ViewModels;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace ConstructionProjectManagement.Helpers;

public sealed record ReportProjectLabel(int Id, string Code, string Name);

public static class ReportSnapshotUi
{
    public static TableFilter ProjectFilter<T>(IQueryCollection query, string name, IEnumerable<SnapshotProjectRow<T>> rows) =>
        LiveReportTableFilters.FromRows(query, name, "Dự án", rows, row => row.ProjectId.ToString(),
            row => string.IsNullOrWhiteSpace(row.ProjectName) ? row.ProjectCode : $"{row.ProjectCode} - {row.ProjectName}");

    public static bool ValidFilters(int? projectId, DateTime? start, DateTime? end) =>
        projectId is not <= 0 && start?.Date != DateTime.MinValue.Date &&
        end?.Date != DateTime.MaxValue.Date &&
        (!start.HasValue || !end.HasValue || start.Value.Date <= end.Value.Date);

    public static bool Matches(DateTime snapshotStart, DateTime snapshotEnd, DateTime? start, DateTime? end) =>
        (!start.HasValue || snapshotEnd > Task12Rules.DateToUtc(start.Value.Date)) &&
        (!end.HasValue || snapshotStart < Task12Rules.DateToUtc(end.Value.Date.AddDays(1)));

    public static Task<List<ReportProjectLabel>> ProjectsAsync(ApplicationDbContext db, IEnumerable<int> ids, CancellationToken ct)
    {
        var projectIds = ids.Distinct().ToArray();
        return db.Projects.AsNoTracking().Where(project => projectIds.Contains(project.Id))
            .OrderBy(project => project.ProjectCode)
            .Select(project => new ReportProjectLabel(project.Id, project.ProjectCode, project.Name)).ToListAsync(ct);
    }
}
