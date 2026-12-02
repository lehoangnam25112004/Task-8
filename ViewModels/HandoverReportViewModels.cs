using System.ComponentModel.DataAnnotations;

namespace ConstructionProjectManagement.ViewModels;

public sealed class HandoverReportFilter
{
    [Range(1, int.MaxValue)] public int ProjectId { get; set; }
    [DataType(DataType.Date)] public DateTime StartDate { get; set; }
    [DataType(DataType.Date)] public DateTime EndDate { get; set; }
}

public sealed class HandoverReportViewModel
{
    public string ProjectCode { get; init; } = string.Empty;
    public DateTime RetrievedAtUtc { get; init; }
    public IReadOnlyList<HandoverReadViewModel> Handovers { get; init; } = [];
}
