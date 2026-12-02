using System.ComponentModel.DataAnnotations;

namespace ConstructionProjectManagement.ViewModels;

public sealed class ResourceReportFilter
{
    [Range(1, int.MaxValue)] public int ProjectId { get; set; }
    [DataType(DataType.Date)] public DateTime StartDate { get; set; }
    [DataType(DataType.Date)] public DateTime EndDate { get; set; }
}

public enum ResourceSourceKind { Workforce, Activity, MaterialLog, EquipmentLog, StockTransaction }
public sealed record ResourceQuantityRow(string Source, string Name, string Unit, decimal Quantity, DateTime Date,
    ResourceSourceKind SourceKind = ResourceSourceKind.Workforce, int SourceId = 0, int? LogId = null, int? LogVersion = null,
    int? ScopeTaskId = null, int? ScopeLinkId = null);
public sealed record ResourceQuantityTotal(string Source, string Name, string Unit, decimal Quantity);
public sealed record ResourceEquipmentAssignmentRow(string Equipment, DateTime HandedOverAtUtc, DateTime? ReturnedAtUtc,
    int SourceId = 0, int? ScopeTaskId = null);

public sealed class ResourceReportViewModel
{
    public string ProjectCode { get; init; } = string.Empty;
    public DateTime RetrievedAtUtc { get; init; }
    public IReadOnlyList<ResourceQuantityRow> Rows { get; init; } = [];
    public IReadOnlyList<ResourceQuantityTotal> Totals { get; init; } = [];
    public IReadOnlyList<ResourceEquipmentAssignmentRow> EquipmentAssignments { get; init; } = [];
}
