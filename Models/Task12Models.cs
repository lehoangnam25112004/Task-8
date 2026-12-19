using System.ComponentModel.DataAnnotations;

namespace ConstructionProjectManagement.Models;

public enum ExpenseCategory { [Display(Name = "Nhân công")] Labor, [Display(Name = "Vật tư")] Materials, [Display(Name = "Thiết bị")] Equipment, [Display(Name = "Nhà thầu phụ")] Subcontractor, [Display(Name = "Chi phí công trường")] SiteOverhead, [Display(Name = "Dự phòng")] Contingency, [Display(Name = "Khác")] Other }
public enum ExpenseDiscipline { [Display(Name = "Chung")] General, [Display(Name = "Công trường")] Site, [Display(Name = "Kỹ thuật")] Technical, [Display(Name = "Vật tư")] Materials }
public enum ExpenseStatus { [Display(Name = "Nháp")] Draft = 0, [Display(Name = "Chờ xác nhận")] Submitted = 1, [Display(Name = "Đã xác nhận")] Confirmed = 2, [Display(Name = "Bị từ chối")] Rejected = 3 }
public enum CorrectionDirection { [Display(Name = "Tăng")] Increase, [Display(Name = "Giảm")] Decrease }
public enum BudgetVersionStatus { [Display(Name = "Nháp")] Draft, [Display(Name = "Đã phê duyệt")] Approved, [Display(Name = "Đã thay thế")] Superseded }
public enum HandoverType { [Display(Name = "Bàn giao nội bộ")] InternalHandover = 0, [Display(Name = "Bàn giao khách hàng")] ClientHandover = 1 }
public enum HandoverStatus { [Display(Name = "Nháp")] Draft = 0, [Display(Name = "Chờ nghiệm thu")] Submitted = 1, [Display(Name = "Đã nghiệm thu")] Accepted = 2, [Display(Name = "Bị từ chối")] Rejected = 3 }
public enum ChecklistDomain { [Display(Name = "Chung")] General, [Display(Name = "Công trường")] Site, [Display(Name = "Kỹ thuật")] Technical, [Display(Name = "Vật tư")] Materials }
public enum ChecklistCheckStatus { [Display(Name = "Chờ kiểm tra")] Pending, [Display(Name = "Đạt")] Passed, [Display(Name = "Không áp dụng")] NotApplicable }
public enum ProjectReportType { [Display(Name = "Chi phí")] Cost, [Display(Name = "Tiến độ")] Progress, [Display(Name = "Chất lượng")] Quality, [Display(Name = "Bàn giao")] Handover, [Display(Name = "Nguồn lực")] Resources }

public sealed class Task12AuditLog
{
    public int Id { get; set; }
    public int ProjectId { get; set; }
    public Project Project { get; set; } = null!;
    public int? BudgetVersionId { get; set; }
    public ProjectBudgetVersion? BudgetVersion { get; set; }
    [Required, MaxLength(50)] public string Action { get; set; } = string.Empty;
    public required string ActorId { get; set; }
    [Required, MaxLength(200)] public string ActorNameSnapshot { get; set; } = string.Empty;
    [MaxLength(1000)] public string? Reason { get; set; }
    public DateTime CreatedAt { get; set; }
}

public sealed class ProjectBudgetVersion
{
    public int Id { get; set; }
    public int ProjectId { get; set; }
    public Project Project { get; set; } = null!;
    public int VersionNo { get; set; }
    [MaxLength(10)] public string CurrencyCode { get; set; } = "VND";
    public decimal TotalBudgetAmount { get; set; }
    public DateTime EffectiveDate { get; set; }
    public BudgetVersionStatus Status { get; set; }
    [Required, MaxLength(1000)] public string ChangeReason { get; set; } = string.Empty;
    public required string CreatedById { get; set; }
    public ApplicationUser CreatedBy { get; set; } = null!;
    public DateTime CreatedAt { get; set; }
    public string? ApprovedById { get; set; }
    public ApplicationUser? ApprovedBy { get; set; }
    public DateTime? ApprovedAt { get; set; }
    [ConcurrencyCheck] public Guid RowVersion { get; set; } = Guid.NewGuid();
    public ICollection<ProjectBudgetAllocation> Allocations { get; set; } = [];
}

public sealed class ProjectBudgetAllocation
{
    public int Id { get; set; }
    public int BudgetVersionId { get; set; }
    public ProjectBudgetVersion BudgetVersion { get; set; } = null!;
    public int WorkItemId { get; set; }
    public WorkItem WorkItem { get; set; } = null!;
    public ExpenseCategory CategoryType { get; set; }
    public decimal AllocatedAmount { get; set; }
    [MaxLength(500)] public string? Notes { get; set; }
}

public sealed class ExpenseDocumentLink
{
    public int Id { get; set; }
    public int ProjectExpenseId { get; set; }
    public ProjectExpense ProjectExpense { get; set; } = null!;
    public int ProjectDocumentId { get; set; }
    public ProjectDocument ProjectDocument { get; set; } = null!;
    public int DocumentVersionId { get; set; }
    public DocumentVersion DocumentVersion { get; set; } = null!;
    public required string LinkedById { get; set; }
    public DateTime LinkedAt { get; set; }
}

public sealed class ExpenseHistory
{
    public int Id { get; set; }
    public int ProjectExpenseId { get; set; }
    public ProjectExpense ProjectExpense { get; set; } = null!;
    [Required, MaxLength(50)] public string ActionType { get; set; } = string.Empty;
    [MaxLength(50)] public string? FromStatus { get; set; }
    [MaxLength(50)] public string? ToStatus { get; set; }
    public decimal AmountSnapshot { get; set; }
    [MaxLength(1000)] public string? Reason { get; set; }
    public required string ActorId { get; set; }
    [Required, MaxLength(200)] public string ActorNameSnapshot { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}

public sealed class ChecklistTemplateVersion
{
    public int Id { get; set; }
    public int ProjectId { get; set; }
    public Project Project { get; set; } = null!;
    public HandoverType HandoverType { get; set; }
    public int VersionNo { get; set; }
    [Required, MaxLength(20000)] public string DefinitionJson { get; set; } = string.Empty;
    public required string PublishedById { get; set; }
    public DateTime PublishedAt { get; set; }
    [Required, MaxLength(1000)] public string Reason { get; set; } = string.Empty;
}

public sealed class HandoverItem
{
    public int Id { get; set; }
    public int ProjectHandoverId { get; set; }
    public ProjectHandover ProjectHandover { get; set; } = null!;
    public int? WorkItemId { get; set; }
    public WorkItem? WorkItem { get; set; }
    public int? TaskId { get; set; }
    public Task? Task { get; set; }
    [Required, MaxLength(500)] public string ItemDescription { get; set; } = string.Empty;
    [MaxLength(50)] public string? Unit { get; set; }
    public decimal? DeliveredQuantity { get; set; }
    [MaxLength(1000)] public string? Notes { get; set; }
}

public sealed class HandoverChecklistItem
{
    public int Id { get; set; }
    public int ProjectHandoverId { get; set; }
    public ProjectHandover ProjectHandover { get; set; } = null!;
    public int SortOrder { get; set; }
    [Required, MaxLength(300)] public string ItemTitle { get; set; } = string.Empty;
    public bool IsMandatory { get; set; }
    public ChecklistDomain Domain { get; set; }
    [MaxLength(50)] public string? RequiredDocumentRole { get; set; }
    public ChecklistCheckStatus CheckStatus { get; set; }
    [MaxLength(1000)] public string? EvidenceNote { get; set; }
    public string? CheckedById { get; set; }
    public ApplicationUser? CheckedBy { get; set; }
    public DateTime? CheckedAt { get; set; }
}

public sealed class HandoverDocumentLink
{
    public int Id { get; set; }
    public int ProjectHandoverId { get; set; }
    public ProjectHandover ProjectHandover { get; set; } = null!;
    public int ProjectDocumentId { get; set; }
    public ProjectDocument ProjectDocument { get; set; } = null!;
    public int DocumentVersionId { get; set; }
    public DocumentVersion DocumentVersion { get; set; } = null!;
    [Required, MaxLength(50)] public string DocumentRole { get; set; } = string.Empty;
    public required string LinkedById { get; set; }
    public DateTime LinkedAt { get; set; }
}

public sealed class HandoverInspectionLink
{
    public int Id { get; set; }
    public int ProjectHandoverId { get; set; }
    public ProjectHandover ProjectHandover { get; set; } = null!;
    public int InspectionRequestId { get; set; }
    public InspectionRequest InspectionRequest { get; set; } = null!;
    public required string LinkedById { get; set; }
    public DateTime LinkedAt { get; set; }
}

public sealed class HandoverHistory
{
    public int Id { get; set; }
    public int ProjectHandoverId { get; set; }
    public ProjectHandover ProjectHandover { get; set; } = null!;
    [Required, MaxLength(50)] public string ActionType { get; set; } = string.Empty;
    [MaxLength(50)] public string? FromStatus { get; set; }
    [MaxLength(50)] public string? ToStatus { get; set; }
    [MaxLength(1000)] public string? Reason { get; set; }
    public required string ActorId { get; set; }
    [Required, MaxLength(200)] public string ActorNameSnapshot { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}

public sealed class ReportSnapshot
{
    public int Id { get; set; }
    public int? ProjectId { get; set; }
    public Project? Project { get; set; }
    [Required, MaxLength(50)] public string ReportType { get; set; } = string.Empty;
    public DateTime PeriodStartUtc { get; set; }
    public DateTime PeriodEndUtc { get; set; }
    public required string FilterCriteriaJson { get; set; }
    public required string PayloadJson { get; set; }
    public bool IncludesFinancialData { get; set; }
    public required string GeneratedById { get; set; }
    public ApplicationUser GeneratedBy { get; set; } = null!;
    [Required, MaxLength(200)] public string GeneratedByNameSnapshot { get; set; } = string.Empty;
    public DateTime GeneratedAt { get; set; }
    public string? PublishedToClientById { get; set; }
    public ApplicationUser? PublishedToClientBy { get; set; }
    public DateTime? PublishedToClientAt { get; set; }
    [MaxLength(1000)] public string? PublicationReason { get; set; }
    [ConcurrencyCheck] public Guid RowVersion { get; set; } = Guid.NewGuid();
}
