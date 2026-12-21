using System.ComponentModel.DataAnnotations;
using ConstructionProjectManagement.Models;
using Microsoft.AspNetCore.Http;

namespace ConstructionProjectManagement.ViewModels;

public sealed class ConstructionLogEditViewModel
{
    public int Id { get; set; }
    [Required] public int ProjectId { get; set; }
    [DataType(DataType.Date)] public DateTime LogDate { get; set; } = DateTime.Today;
    [Required(ErrorMessage = "Vui lòng nhập điều kiện thời tiết.")] public string Weather { get; set; } = string.Empty;
    public string? WeatherCondition { get; set; }
    public string ShiftName { get; set; } = "Ca ngày";
    public string? SiteArea { get; set; }
    public string? Workforce { get; set; }
    [Required(ErrorMessage = "Vui lòng nhập công việc đã thực hiện.")] public string WorkPerformed { get; set; } = string.Empty;
    public string? MaterialsUsed { get; set; }
    public string? EquipmentUsed { get; set; }
    public int? EquipmentId { get; set; }
    public string? Issues { get; set; }
    public string? LateReason { get; set; }
    public int RowVersion { get; set; } = 1;
    public IFormFile? Attachment { get; set; }
    public List<IFormFile> EvidenceFiles { get; set; } = [];
    public List<string?> EvidenceCaptions { get; set; } = [];
    public List<int> ProjectDocumentIds { get; set; } = [];
    public List<int> RemovedAttachmentIds { get; set; } = [];
    public bool RemoveLegacyAttachment { get; set; }
    public List<ConstructionLogActivityInputViewModel> Activities { get; set; } = [];
    public List<ConstructionLogWorkforceInputViewModel> Workforces { get; set; } = [];
    public List<ConstructionLogEquipmentInputViewModel> Equipments { get; set; } = [];
    public List<ConstructionLogMaterialInputViewModel> Materials { get; set; } = [];
}

public sealed record ConstructionLogEquipmentOption(
    int EquipmentId, int ProjectId, string Code, string Name, int AssignmentId = 0);

public sealed class ConstructionLogIndexViewModel
{
    public required IReadOnlyCollection<ConstructionLog> Logs { get; init; }
    public required IReadOnlyCollection<Project> Projects { get; init; }
}

public sealed class ConstructionLogActivityInputViewModel
{
    public int? TaskId { get; set; }
    public int? WorkItemId { get; set; }
    public string? ActivityDescription { get; set; }
    public string? LocationDetail { get; set; }
    public TimeSpan? StartTime { get; set; }
    public TimeSpan? EndTime { get; set; }
    public decimal? PlannedQuantity { get; set; }
    public decimal? ActualQuantity { get; set; }
    public string? Unit { get; set; }
    public string ExecutionStatus { get; set; } = "InProgress";
    public string? Notes { get; set; }
}

public sealed class ConstructionLogWorkforceInputViewModel
{
    public int? ConstructionTeamId { get; set; }
    public int? EmployeeId { get; set; }
    public string? EmployeeNameSnapshot { get; set; }
    public string? RoleOrTrade { get; set; }
    public int Headcount { get; set; } = 1;
    public int AbsentCount { get; set; }
    public string? Notes { get; set; }
}

public sealed class ConstructionLogEquipmentInputViewModel
{
    public int EquipmentId { get; set; }
    public int? EquipmentAssignmentId { get; set; }
    public string? EquipmentNameSnapshot { get; set; }
    public decimal OperatingHours { get; set; }
    public decimal DowntimeHours { get; set; }
    public string ConditionStatus { get; set; } = "Hoạt động tốt";
    public string? StopReason { get; set; }
}

public sealed class ConstructionLogMaterialInputViewModel
{
    public int? Id { get; set; }
    public int? MaterialId { get; set; }
    public int? MaterialTransactionId { get; set; }
    public string? MaterialNameSnapshot { get; set; }
    public decimal QuantityUsed { get; set; }
    public string? Unit { get; set; }
    public string UsageType { get; set; } = "Tiêu thụ thi công";
    public string? Notes { get; set; }
}

public sealed class ConstructionLogFilterViewModel
{
    public int? ProjectId { get; set; }
    [DataType(DataType.Date)] public DateTime? FromDate { get; set; }
    [DataType(DataType.Date)] public DateTime? ToDate { get; set; }
    public ConstructionLogStatus? Status { get; set; }
    public string? ShiftName { get; set; }
    public string? Search { get; set; }
    [Range(1, int.MaxValue)] public int Page { get; set; } = 1;
}

public sealed class ConstructionLogPageViewModel
{
    public required IReadOnlyCollection<ConstructionLog> Logs { get; init; }
    public required IReadOnlyCollection<Project> Projects { get; init; }
    public required ConstructionLogFilterViewModel Filter { get; init; }
    public int TotalCount { get; init; }
    public int PageSize { get; init; } = 20;
    public IReadOnlySet<int> EditableLogIds { get; init; } = new HashSet<int>();
    public bool CanCreate { get; init; }
    public int TotalPages => Math.Max(1, (int)Math.Ceiling((double)TotalCount / PageSize));
}

public sealed class ConstructionLogDetailsViewModel
{
    public required ConstructionLog Log { get; init; }
    public required ConstructionLogDetailsTables Tables { get; init; }
    public bool CanEdit { get; init; }
    public bool CanSubmit { get; init; }
    public bool CanRequestRevision { get; init; }
    public bool CanConfirm { get; init; }
    public bool CanApproveLock { get; init; }
    public bool CanReopen { get; init; }
    public bool CanPrint { get; init; }
    public bool IsClientRepresentative { get; init; }
}

public sealed record ConstructionLogSaveResult(bool Succeeded, string? Error = null, string? Warning = null);

public sealed record ConstructionLogFileResult(string Path, string FileName, string ContentType);

public sealed record ConstructionLogSelectOption(
    int Id, string Label, string? Unit = null, int ProjectId = 0);
