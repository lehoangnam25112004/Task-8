using System.Text.Json.Serialization;
using ConstructionProjectManagement.Models;

namespace ConstructionProjectManagement.ViewModels;

public sealed record ExpenseHistoryReadViewModel(string Action, string? FromStatus, string? ToStatus,
    string ActorName, DateTime CreatedAt, string? Reason,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? Amount);

public sealed class ExpenseReadViewModel
{
    public int Id { get; init; }
    public int ProjectId { get; init; }
    public string? ExpenseCode { get; init; }
    public string? ProjectCode { get; init; }
    public string? ProjectName { get; init; }
    public string DisplayProject => string.IsNullOrWhiteSpace(ProjectName)
        ? $"Dự án #{ProjectId}"
        : string.IsNullOrWhiteSpace(ProjectCode) ? ProjectName : $"{ProjectCode} - {ProjectName}";
    public string DisplayExpenseCode
    {
        get
        {
            if (string.IsNullOrWhiteSpace(ExpenseCode)) return "Dữ liệu cũ";
            var prefix = $"CP-{ProjectId}-";
            return ExpenseCode.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) &&
                Guid.TryParseExact(ExpenseCode[prefix.Length..], "N", out _)
                ? $"CP-CU-{Id:D6}" : ExpenseCode;
        }
    }
    public string Category { get; init; } = string.Empty;
    public ExpenseCategory? CategoryType { get; init; }
    public ExpenseDiscipline? Discipline { get; init; }
    public string Description { get; init; } = string.Empty;
    public ExpenseStatus? Status { get; init; }
    public bool IsLegacy => !Status.HasValue;
    public DateTime ExpenseDate { get; init; }
    public string CurrencyCode { get; init; } = string.Empty;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Amount { get; init; }
    public int? WorkItemId { get; init; }
    public int? TaskId { get; init; }
    public int? CorrectionOfExpenseId { get; init; }
    public CorrectionDirection? CorrectionDirection { get; init; }
    public string RecordedById { get; init; } = string.Empty;
    public Guid RowVersion { get; init; }
    public bool CanEdit { get; init; }
    public bool CanSubmit { get; init; }
    public bool CanConfirm { get; init; }
    public bool CanCreateCorrection { get; init; }
    public List<ExpenseHistoryReadViewModel> History { get; init; } = [];
}

public sealed record BudgetAllocationReadViewModel(int WorkItemId, ExpenseCategory CategoryType, string? Notes,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? AllocatedAmount);

public sealed record BudgetHistoryReadViewModel(string Action, string ActorName, DateTime CreatedAt, string? Reason);

public sealed class BudgetReadViewModel
{
    public int Id { get; init; }
    public int ProjectId { get; init; }
    public string? ProjectCode { get; init; }
    public string? ProjectName { get; init; }
    public string DisplayProject => string.IsNullOrWhiteSpace(ProjectName)
        ? $"Dự án #{ProjectId}"
        : string.IsNullOrWhiteSpace(ProjectCode) ? ProjectName : $"{ProjectCode} - {ProjectName}";
    public int VersionNo { get; init; }
    public string CurrencyCode { get; init; } = string.Empty;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? TotalBudgetAmount { get; init; }
    public DateTime EffectiveDate { get; init; }
    public BudgetVersionStatus Status { get; init; }
    public string ChangeReason { get; init; } = string.Empty;
    public string CreatedById { get; init; } = string.Empty;
    public string? ApprovedById { get; init; }
    public DateTime? ApprovedAt { get; init; }
    public Guid RowVersion { get; init; }
    public bool CanEdit { get; init; }
    public bool CanApprove { get; init; }
    public List<BudgetAllocationReadViewModel> Allocations { get; init; } = [];
}

public sealed record Task12DocumentReference(int DocumentId, int VersionId, string Role)
{
    public string? Title { get; init; }
    public int? VersionNumber { get; init; }
}
public sealed record Task12TaskReference(int Id, string Title);
public sealed record HandoverInspectionReference(int Id, string? Code, string TaskTitle, DateTime? AcceptedAt);
public sealed record HandoverDocumentOption(int Id, int DocumentId, string Code, string Title, int VersionNumber, string FileName);
public sealed record HandoverHistoryReadViewModel(string Action, string? FromStatus, string? ToStatus,
    string ActorName, DateTime CreatedAt, string? Reason);
public sealed record HandoverChecklistReadViewModel(int Id, string Title, ChecklistDomain Domain, bool IsMandatory,
    ChecklistCheckStatus Status, string? EvidenceNote, string? DocumentRole, bool CanCheck);

public sealed class HandoverReadViewModel
{
    public int Id { get; init; }
    public int ProjectId { get; init; }
    public string ProjectCode { get; init; } = string.Empty;
    public string ProjectName { get; init; } = string.Empty;
    public string DisplayProject => string.IsNullOrWhiteSpace(ProjectCode) ? ProjectName : $"{ProjectCode} - {ProjectName}";
    public string? HandoverCode { get; init; }
    public static string FormatHandoverCode(int id) => $"BG-{id:D6}";
    public string DisplayHandoverCode => FormatHandoverCode(Id);
    public string Title { get; init; } = string.Empty;
    public string? Notes { get; init; }
    public HandoverType HandoverType { get; init; }
    public HandoverStatus? Status { get; init; }
    public bool IsLegacy => !Status.HasValue;
    public bool IsConfirmed { get; init; }
    public int? WorkItemId { get; init; }
    public DateTime HandoverDate { get; init; }
    public string ReceivedByName { get; init; } = string.Empty;
    public string? AssignedReceiverId { get; init; }
    public int? SupplementOfHandoverId { get; init; }
    public Guid RowVersion { get; init; }
    public bool CanEdit { get; init; }
    public bool CanSubmit { get; init; }
    public bool CanAccept { get; init; }
    public bool CanAttach { get; init; }
    public bool CanPrint { get; init; }
    public bool CanSupplement { get; init; }
    public List<HandoverItemInput> Items { get; init; } = [];
    public List<HandoverChecklistReadViewModel> Checklist { get; init; } = [];
    public List<Task12TaskReference> AssignedTasks { get; init; } = [];
    public List<Task12DocumentReference> Documents { get; init; } = [];
    public List<HandoverInspectionReference> Inspections { get; init; } = [];
    public List<HandoverDocumentOption> AvailableDocuments { get; init; } = [];
    public List<HandoverInspectionReference> AvailableInspections { get; init; } = [];
    public List<HandoverHistoryReadViewModel> History { get; init; } = [];
}
