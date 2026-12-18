using System.ComponentModel.DataAnnotations;
using ConstructionProjectManagement.Models;
using TaskStatus = ConstructionProjectManagement.Models.TaskStatus;

namespace ConstructionProjectManagement.ViewModels;

public sealed class ProgressReportFilter
{
    [Range(1, int.MaxValue)] public int ProjectId { get; set; }
    [DataType(DataType.Date)] public DateTime StartDate { get; set; }
    [DataType(DataType.Date)] public DateTime EndDate { get; set; }
}

public sealed record ProgressReportRow(int Id, string Title, string? WbsCode, DateTime PlannedStart,
    DateTime PlannedEnd, DateTime? ActualStart, DateTime? ActualEnd, TaskStatus Status, decimal PercentComplete,
    Guid SourceVersion)
{
    public IEnumerable<string?> SearchFields() =>
        [WbsCode, Title, Status.ToString(), Status.DisplayName(), PlannedStart.ToString("dd/MM/yyyy"), PlannedEnd.ToString("dd/MM/yyyy"),
            ActualStart?.ToString("yyyy-MM-dd HH:mm:ss"), ActualEnd?.ToString("yyyy-MM-dd HH:mm:ss"),
            ActualStart?.ToString("dd/MM/yyyy"), ActualEnd?.ToString("dd/MM/yyyy"), PercentComplete.ToString()];
}

public sealed record ProgressSnapshotTableRow(int ProjectId, string ProjectCode, string? ProjectName, ProgressReportRow Task);

public sealed class ProgressReportViewModel
{
    public string ProjectCode { get; init; } = string.Empty;
    public DateTime RetrievedAtUtc { get; init; }
    public IReadOnlyList<ProgressReportRow> Tasks { get; init; } = [];
}
