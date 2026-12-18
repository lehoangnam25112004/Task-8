using System.Globalization;
using ConstructionProjectManagement.ViewModels;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace ConstructionProjectManagement.Helpers;

public static class LiveReportListBuilder
{
    public static async Task<LiveReportListViewModel> BuildAsync<T>(
        IReadOnlyList<SelectListItem> projects, int? projectId, DateTime start, DateTime end,
        string? keyword, int page, Func<int, Task<(T? Data, string? Error)>> load,
        Func<T, (int First, int Second)> counts) where T : class
    {
        int ProjectId(SelectListItem project) => int.Parse(project.Value!, CultureInfo.InvariantCulture);
        var selected = projects.Where(project => !projectId.HasValue || ProjectId(project) == projectId.Value);
        var projectPage = PagedTableViewModel<SelectListItem>.FromVisible(selected, keyword, page,
            project => [project.Text], resetFilterNames: ["listProjectId", "StartDate", "EndDate"]);
        var rows = new List<LiveReportListRow>();
        foreach (var project in projectPage.Items)
        {
            var id = ProjectId(project);
            var (report, error) = await load(id);
            if (report is null && string.IsNullOrWhiteSpace(error))
                throw new InvalidOperationException("Không thể tải dữ liệu báo cáo dự án.");
            var summary = report is null ? ((int?)null, (int?)null) : counts(report);
            rows.Add(new LiveReportListRow(id, project.Text, summary.Item1, summary.Item2, error));
        }
        return new LiveReportListViewModel(start, end, projectId, projects,
            new PagedTableViewModel<LiveReportListRow> { Items = rows, Pagination = projectPage.Pagination });
    }
}
