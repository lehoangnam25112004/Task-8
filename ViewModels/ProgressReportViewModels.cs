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
    Guid SourceVersion);

public sealed class ProgressReportViewModel
{
    public string ProjectCode { get; init; } = string.Empty;
    public DateTime RetrievedAtUtc { get; init; }
    public IReadOnlyList<ProgressReportRow> Tasks { get; init; } = [];
}
