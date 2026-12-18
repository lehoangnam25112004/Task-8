using System.ComponentModel.DataAnnotations;
using ConstructionProjectManagement.Models;

namespace ConstructionProjectManagement.ViewModels;

public sealed class CostReportFilter
{
    [Range(1, int.MaxValue)] public int ProjectId { get; set; }
    [DataType(DataType.Date)] public DateTime StartDate { get; set; }
    [DataType(DataType.Date)] public DateTime EndDate { get; set; }
}

public sealed record CostReportProject(int Id, string Code, string Name);
public sealed record CostReportListRow(CostReportProject Project, CostReportViewModel? Report, string? Error);
public sealed record CostReportListViewModel(DateTime StartDate, DateTime EndDate, int? ProjectId,
    IReadOnlyList<Microsoft.AspNetCore.Mvc.Rendering.SelectListItem> Projects, PagedTableViewModel<CostReportListRow> Page);

public sealed record CostReportRow(int Id, string Category, string Description, DateTime ExpenseDate,
    ExpenseStatus? Status, decimal Amount, int? WorkItemId, int? TaskId);

public sealed record CostReportCategory(string Category, decimal Recorded, decimal Confirmed);

public sealed record CostReportMaintenance(int Id, string EquipmentCode, string EquipmentName,
    string MaintenanceType, DateTime PerformedAt, decimal Cost);

public sealed record CostReportWorkItem(int Id, int? ParentId, string Code, string Name,
    decimal DirectRecorded, decimal SubtreeRecorded, decimal DirectConfirmed, decimal SubtreeConfirmed,
    decimal SubtreeBudget);

public sealed class CostReportViewModel
{
    public int ProjectId { get; init; }
    public string ProjectCode { get; init; } = string.Empty;
    public string CurrencyCode { get; init; } = string.Empty;
    public DateTime StartDate { get; init; }
    public DateTime EndDate { get; init; }
    public DateTime RetrievedAtUtc { get; init; }
    public int? BaselineVersion { get; init; }
    public decimal? Baseline { get; init; }
    public decimal RecordedInPeriod { get; init; }
    public decimal ConfirmedInPeriod { get; init; }
    public decimal ConfirmedToCutoff { get; init; }
    public decimal? Variance => Baseline.HasValue ? ConfirmedToCutoff - Baseline.Value : null;
    public decimal? VariancePercent => Baseline is > 0 ? Variance / Baseline.Value * 100 : null;
    public decimal UnallocatedRecorded { get; init; }
    public decimal UnallocatedConfirmed { get; init; }
    public IReadOnlyList<CostReportCategory> Categories { get; init; } = [];
    public IReadOnlyList<CostReportMaintenance> Maintenance { get; init; } = [];
    public IReadOnlyList<CostReportWorkItem> WorkItems { get; init; } = [];
    public IReadOnlyList<CostReportRow> Expenses { get; init; } = [];
}
