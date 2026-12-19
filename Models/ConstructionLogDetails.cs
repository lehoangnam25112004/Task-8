using System.ComponentModel.DataAnnotations;

namespace ConstructionProjectManagement.Models;

public enum ConstructionLogStatus
{
    [Display(Name = "Nháp")] Draft,
    [Display(Name = "Chờ kiểm tra")] Submitted,
    [Display(Name = "Cần chỉnh sửa")] RevisionRequired,
    [Display(Name = "Đã xác nhận")] Confirmed,
    [Display(Name = "Đã khóa")] Locked
}

public enum LogWorkflowAction
{
    [Display(Name = "Gửi kiểm tra")] Submit,
    [Display(Name = "Yêu cầu chỉnh sửa")] RequestRevision,
    [Display(Name = "Xác nhận")] Confirm,
    [Display(Name = "Phê duyệt và khóa")] ApproveLock,
    [Display(Name = "Mở lại")] Reopen
}

public sealed class ConstructionLogActivity
{
    public int Id { get; set; }
    public int ConstructionLogId { get; set; }
    public ConstructionLog ConstructionLog { get; set; } = null!;
    public int? TaskId { get; set; }
    public Task? Task { get; set; }
    public int? WorkItemId { get; set; }
    public WorkItem? WorkItem { get; set; }
    [Required, MaxLength(1000)] public string ActivityDescription { get; set; } = string.Empty;
    [MaxLength(200)] public string? LocationDetail { get; set; }
    public TimeSpan? StartTime { get; set; }
    public TimeSpan? EndTime { get; set; }
    public decimal? PlannedQuantity { get; set; }
    public decimal? ActualQuantity { get; set; }
    [MaxLength(50)] public string? Unit { get; set; }
    [Required, MaxLength(30)] public string ExecutionStatus { get; set; } = "InProgress";
    [MaxLength(500)] public string? Notes { get; set; }
}

public sealed class ConstructionLogWorkforce
{
    public int Id { get; set; }
    public int ConstructionLogId { get; set; }
    public ConstructionLog ConstructionLog { get; set; } = null!;
    public int? ConstructionTeamId { get; set; }
    public ConstructionTeam? ConstructionTeam { get; set; }
    public int? EmployeeId { get; set; }
    public Employee? Employee { get; set; }
    [MaxLength(200)] public string? EmployeeNameSnapshot { get; set; }
    [Required, MaxLength(100)] public string RoleOrTrade { get; set; } = string.Empty;
    public int Headcount { get; set; } = 1;
    public int AbsentCount { get; set; }
    [MaxLength(300)] public string? Notes { get; set; }
}

public sealed class ConstructionLogEquipment
{
    public int Id { get; set; }
    public int ConstructionLogId { get; set; }
    public ConstructionLog ConstructionLog { get; set; } = null!;
    public int EquipmentId { get; set; }
    public Equipment Equipment { get; set; } = null!;
    public int? EquipmentAssignmentId { get; set; }
    public EquipmentAssignment? EquipmentAssignment { get; set; }
    [MaxLength(200)] public string? EquipmentNameSnapshot { get; set; }
    public decimal OperatingHours { get; set; }
    public decimal DowntimeHours { get; set; }
    [Required, MaxLength(50)] public string ConditionStatus { get; set; } = "Hoạt động tốt";
    [MaxLength(500)] public string? StopReason { get; set; }
}

public sealed class ConstructionLogMaterial
{
    public int Id { get; set; }
    public int ConstructionLogId { get; set; }
    public ConstructionLog ConstructionLog { get; set; } = null!;
    public int? MaterialId { get; set; }
    public Material? Material { get; set; }
    public int? MaterialTransactionId { get; set; }
    public MaterialTransaction? MaterialTransaction { get; set; }
    [Required, MaxLength(200)] public string MaterialNameSnapshot { get; set; } = string.Empty;
    public decimal QuantityUsed { get; set; }
    [Required, MaxLength(50)] public string Unit { get; set; } = string.Empty;
    [Required, MaxLength(50)] public string UsageType { get; set; } = "Tiêu thụ thi công";
    [MaxLength(500)] public string? Notes { get; set; }
}

public sealed class ConstructionLogAttachment
{
    public int Id { get; set; }
    public int ConstructionLogId { get; set; }
    public ConstructionLog ConstructionLog { get; set; } = null!;
    public int? ProjectDocumentId { get; set; }
    public ProjectDocument? ProjectDocument { get; set; }
    [Required, MaxLength(260)] public string FileName { get; set; } = string.Empty;
    [Required, MaxLength(500)] public string StorageName { get; set; } = string.Empty;
    [Required, MaxLength(100)] public string ContentType { get; set; } = string.Empty;
    public long FileSize { get; set; }
    [MaxLength(300)] public string? Caption { get; set; }
    public DateTime? CapturedAt { get; set; }
    [Required] public string UploadedById { get; set; } = string.Empty;
    public ApplicationUser UploadedBy { get; set; } = null!;
    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;
}

public sealed class ConstructionLogHistory
{
    public int Id { get; set; }
    public int ConstructionLogId { get; set; }
    public ConstructionLog ConstructionLog { get; set; } = null!;
    [Required] public string ActorId { get; set; } = string.Empty;
    public ApplicationUser Actor { get; set; } = null!;
    [Required, MaxLength(200)] public string ActorNameSnapshot { get; set; } = string.Empty;
    [Required, MaxLength(50)] public string Action { get; set; } = string.Empty;
    public ConstructionLogStatus? FromStatus { get; set; }
    public ConstructionLogStatus? ToStatus { get; set; }
    [MaxLength(1000)] public string? Reason { get; set; }
    [Required, MaxLength(1000)] public string SummaryVietnamese { get; set; } = string.Empty;
    public string? SnapshotJson { get; set; }
    public DateTime OccurredAt { get; set; } = DateTime.UtcNow;
}
