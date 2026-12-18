using System.ComponentModel.DataAnnotations;
using ConstructionProjectManagement.Models;

namespace ConstructionProjectManagement.ViewModels;

public sealed class QualityReportFilter
{
    [Range(1, int.MaxValue)] public int ProjectId { get; set; }
    [DataType(DataType.Date)] public DateTime StartDate { get; set; }
    [DataType(DataType.Date)] public DateTime EndDate { get; set; }
}

public sealed record QualityIncidentRow(int Id, string Title, DateTime OccurredAtUtc, IncidentStatus Status, Guid RowVersion);
public sealed record QualityRfiRow(int Id, string Subject, DateTime CreatedAtUtc, RfiStatus Status, Guid RowVersion);
public sealed record QualityInspectionRow(int Id, DateTime RequestedAtUtc, InspectionResult Result, Guid RowVersion);
public sealed record QualityInspectionGroup(int TaskId, string TaskTitle, bool LatestVisible,
    QualityInspectionRow? Latest, IReadOnlyList<QualityInspectionRow> History);
public sealed record QualityInspectionTableRow(int TaskId, string TaskTitle, bool LatestVisible,
    QualityInspectionRow? Latest, QualityInspectionRow History);

public sealed class QualityReportViewModel
{
    public string ProjectCode { get; init; } = string.Empty;
    public DateTime RetrievedAtUtc { get; init; }
    public IReadOnlyList<QualityIncidentRow> Incidents { get; init; } = [];
    public IReadOnlyList<QualityRfiRow> Rfis { get; init; } = [];
    public IReadOnlyList<QualityInspectionGroup> Inspections { get; init; } = [];
}
