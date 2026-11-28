using System.ComponentModel.DataAnnotations;

namespace ConstructionProjectManagement.Models;

public class ProjectExpense
{
    public int Id { get; set; }
    public int ProjectId { get; set; }
    public Project Project { get; set; } = null!;
    [MaxLength(100)] public required string Category { get; set; }
    [MaxLength(300)] public required string Description { get; set; }
    public decimal Amount { get; set; }
    public DateTime ExpenseDate { get; set; } = DateTime.Today;
    public required string RecordedById { get; set; }
    public ApplicationUser RecordedBy { get; set; } = null!;

    [MaxLength(50)] public string? ExpenseCode { get; set; }
    public ExpenseCategory? CategoryType { get; set; }
    public ExpenseDiscipline? Discipline { get; set; }
    [MaxLength(10)] public string CurrencyCode { get; set; } = "VND";
    public int? WorkItemId { get; set; }
    public WorkItem? WorkItem { get; set; }
    public int? TaskId { get; set; }
    public Task? Task { get; set; }
    public ExpenseStatus? Status { get; set; }
    public bool IsDeleted { get; set; }
    public int? CorrectionOfExpenseId { get; set; }
    public ProjectExpense? CorrectionOfExpense { get; set; }
    public CorrectionDirection? CorrectionDirection { get; set; }
    public DateTime? SubmittedAt { get; set; }
    public string? ConfirmedById { get; set; }
    public ApplicationUser? ConfirmedBy { get; set; }
    public DateTime? ConfirmedAt { get; set; }
    [MaxLength(1000)] public string? RejectionReason { get; set; }
    public string? UpdatedById { get; set; }
    public DateTime? UpdatedAt { get; set; }
    [ConcurrencyCheck] public Guid RowVersion { get; set; } = Guid.NewGuid();
    public ICollection<ExpenseDocumentLink> Documents { get; set; } = [];
    public ICollection<ExpenseHistory> History { get; set; } = [];
}
