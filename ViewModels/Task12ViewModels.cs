using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using ConstructionProjectManagement.Models;

namespace ConstructionProjectManagement.ViewModels;

public sealed class ExpenseFormViewModel
{
    public int? Id { get; set; }
    [Range(1, int.MaxValue)] public int ProjectId { get; set; }
    public ExpenseCategory CategoryType { get; set; } = ExpenseCategory.Other;
    public ExpenseDiscipline Discipline { get; set; }
    [Required, MaxLength(300)] public string Description { get; set; } = string.Empty;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Amount { get; set; }
    [Required, MaxLength(10)] public string CurrencyCode { get; set; } = "VND";
    public int? WorkItemId { get; set; }
    public int? TaskId { get; set; }
    [DataType(DataType.Date)] public DateTime ExpenseDate { get; set; }
    public int? CorrectionOfExpenseId { get; set; }
    public CorrectionDirection? CorrectionDirection { get; set; }
    [MaxLength(1000)] public string? Reason { get; set; }
    public Guid RowVersion { get; set; }
    public List<int> DocumentVersionIds { get; set; } = [];
}

public sealed class BudgetFormViewModel
{
    public int? Id { get; set; }
    [Range(1, int.MaxValue)] public int ProjectId { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? TotalBudgetAmount { get; set; }
    [Required, MaxLength(10)] public string CurrencyCode { get; set; } = "VND";
    [DataType(DataType.Date)] public DateTime EffectiveDate { get; set; }
    [Required, MaxLength(1000)] public string ChangeReason { get; set; } = string.Empty;
    public Guid RowVersion { get; set; }
    public List<BudgetAllocationInput> Allocations { get; set; } = [];
}

public sealed class BudgetAllocationInput
{
    [Range(1, int.MaxValue)] public int WorkItemId { get; set; }
    public ExpenseCategory CategoryType { get; set; }
    public decimal? AllocatedAmount { get; set; }
    [MaxLength(500)] public string? Notes { get; set; }
}

public sealed class ChecklistDefinition
{
    [Required, MaxLength(300)] public string Title { get; set; } = string.Empty;
    public bool IsMandatory { get; set; } = true;
    public ChecklistDomain Domain { get; set; }
    [MaxLength(50)] public string? DocumentRole { get; set; }
}

public sealed class TemplateFormViewModel
{
    [Range(1, int.MaxValue)] public int ProjectId { get; set; }
    public HandoverType HandoverType { get; set; }
    [Required, MaxLength(1000)] public string Reason { get; set; } = string.Empty;
    public List<ChecklistDefinition> Items { get; set; } = [];
}

public sealed class HandoverFormViewModel
{
    public int? Id { get; set; }
    [Range(1, int.MaxValue)] public int ProjectId { get; set; }
    public HandoverType HandoverType { get; set; }
    public int? WorkItemId { get; set; }
    [Required, MaxLength(200)] public string Title { get; set; } = string.Empty;
    [MaxLength(4000)] public string? Notes { get; set; }
    [Required, MaxLength(200)] public string ReceivedByName { get; set; } = string.Empty;
    public string? AssignedReceiverId { get; set; }
    [DataType(DataType.Date)] public DateTime HandoverDate { get; set; }
    public int? SupplementOfHandoverId { get; set; }
    [MaxLength(1000)] public string? Reason { get; set; }
    public Guid RowVersion { get; set; }
    public List<HandoverItemInput> Items { get; set; } = [];
}

public sealed class HandoverItemInput
{
    public int? WorkItemId { get; set; }
    public int? TaskId { get; set; }
    [Required, MaxLength(500)] public string ItemDescription { get; set; } = string.Empty;
    [MaxLength(50)] public string? Unit { get; set; }
    public decimal? DeliveredQuantity { get; set; }
    [MaxLength(1000)] public string? Notes { get; set; }
}

public sealed class Task12ActionViewModel
{
    public Guid RowVersion { get; set; }
    [MaxLength(1000)] public string? Reason { get; set; }
}

public sealed class ChecklistInput
{
    public int Id { get; set; }
    public ChecklistCheckStatus CheckStatus { get; set; }
    [MaxLength(1000)] public string? EvidenceNote { get; set; }
}
