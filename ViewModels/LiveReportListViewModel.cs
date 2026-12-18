using Microsoft.AspNetCore.Mvc.Rendering;

namespace ConstructionProjectManagement.ViewModels;

public sealed record LiveReportListRow(int ProjectId, string Project, int? FirstCount, int? SecondCount, string? Error);

public sealed record LiveReportListViewModel(
    DateTime StartDate, DateTime EndDate, int? ProjectId, IReadOnlyList<SelectListItem> Projects,
    PagedTableViewModel<LiveReportListRow> Page);
