using System.ComponentModel.DataAnnotations;
using ConstructionProjectManagement.Models;

namespace ConstructionProjectManagement.ViewModels;

public sealed class IncidentCreateViewModel
{
    [Range(1, int.MaxValue)] public int ProjectId { get; set; }
    public int? TaskId { get; set; }
    [Required, MaxLength(200)] public string Title { get; set; } = string.Empty;
    [Required, MaxLength(4000)] public string Description { get; set; } = string.Empty;
    public IncidentPriority Priority { get; set; } = IncidentPriority.Medium;
    public string? AssignedToId { get; set; }
    [MaxLength(200)] public string? LocationArea { get; set; }
    public IncidentCategory Category { get; set; } = IncidentCategory.Other;
    public IncidentSeverity Severity { get; set; } = IncidentSeverity.Medium;
    [Required] public DateTime? OccurredAt { get; set; }
    public DateTime? DueAt { get; set; }
    public bool IsInternal { get; set; } = true;
}

public sealed class RfiCreateViewModel
{
    [Range(1, int.MaxValue)] public int ProjectId { get; set; }
    public int? TaskId { get; set; }
    [Required, MaxLength(200)] public string Subject { get; set; } = string.Empty;
    [Required, MaxLength(4000)] public string Question { get; set; } = string.Empty;
    public string? AssignedToId { get; set; }
    [Required] public DateTime? DueAt { get; set; }
    public bool IsMaterialsRelated { get; set; }
    public List<int> TaskIds { get; set; } = [];
}

public sealed class RfiRespondViewModel
{
    [Required, MaxLength(4000)] public string Response { get; set; } = string.Empty;
    [Required] public Guid? RowVersion { get; set; }
}

public sealed class InspectionCreateViewModel
{
    [Range(1, int.MaxValue)] public int TaskId { get; set; }
    [MaxLength(200)] public string? LocationArea { get; set; }
    public DateTime? ScheduledAt { get; set; }
    [MaxLength(4000)] public string? ChecklistSummary { get; set; }
    public bool IsMaterialsRelated { get; set; }
    public string? AssignedAcceptanceToId { get; set; }
}

public sealed class InspectionResultViewModel
{
    public InspectionResult Result { get; set; }
    [MaxLength(4000)] public string? Notes { get; set; }
    [MaxLength(4000)] public string? CorrectiveAction { get; set; }
    public decimal? NewPercentComplete { get; set; }
    [MaxLength(500)] public string? DelayReason { get; set; }
    [Required] public Guid? RowVersion { get; set; }
}

public sealed class IncidentActionViewModel
{
    public IncidentActionType Action { get; set; }
    [Required] public Guid? RowVersion { get; set; }
    public string? AssignedToId { get; set; }
    public DateTime? DueAt { get; set; }
    [MaxLength(4000)] public string? Note { get; set; }
    [MaxLength(4000)] public string? RootCause { get; set; }
}

public sealed class RfiActionViewModel
{
    public RfiActionType Action { get; set; }
    [Required] public Guid? RowVersion { get; set; }
    public string? AssignedToId { get; set; }
    public DateTime? DueAt { get; set; }
    public int? ResponseId { get; set; }
    [MaxLength(4000)] public string? Note { get; set; }
}

public sealed class QualityDocumentLinkViewModel
{
    public QualityRecordKind Kind { get; set; }
    public int RecordId { get; set; }
    [Required] public Guid? RowVersion { get; set; }
    [Range(1, int.MaxValue)] public int DocumentVersionId { get; set; }
    [MaxLength(1000)] public string? Note { get; set; }
}

public sealed class AcceptanceViewModel
{
    [Required] public Guid? RowVersion { get; set; }
    [Range(1, int.MaxValue)] public int DocumentVersionId { get; set; }
    [MaxLength(4000)] public string? Note { get; set; }
}

public sealed class InspectionAssignmentViewModel
{
    [Required] public Guid? RowVersion { get; set; }
    [Required] public string AssignedAcceptanceToId { get; set; } = "";
}

public sealed class PunchListViewModel
{
    public QualityRecordKind Kind { get; set; }
    public int RecordId { get; set; }
    public int? ItemId { get; set; }
    [Required] public Guid? RowVersion { get; set; }
    [MaxLength(4000)] public string? Description { get; set; }
    public string? AssignedToId { get; set; }
    public DateTime? DueDate { get; set; }
    public PunchListStatus Status { get; set; }
    [MaxLength(4000)] public string? Note { get; set; }
}

public sealed class QualitySearchViewModel
{
    public int? ProjectId { get; set; }
    [MaxLength(200)] public string? Keyword { get; set; }
    [EnumDataType(typeof(QualityRecordKind))] public QualityRecordKind? QualityView { get; set; }
    [EnumDataType(typeof(IncidentStatus))] public IncidentStatus? IncidentStatus { get; set; }
    [EnumDataType(typeof(IncidentSeverity))] public IncidentSeverity? IncidentSeverity { get; set; }
    [EnumDataType(typeof(RfiStatus))] public RfiStatus? RfiStatus { get; set; }
    [EnumDataType(typeof(InspectionResult))] public InspectionResult? InspectionResult { get; set; }
    public int IncidentPage { get; set; } = 1;
    public int RfiPage { get; set; } = 1;
    public int InspectionPage { get; set; } = 1;
}

public sealed class QualityDetailsViewModel
{
    public Incident? Incident { get; init; }
    public RfiRequest? Rfi { get; init; }
    public InspectionRequest? Inspection { get; init; }
    public required Services.QualityAccess Access { get; init; }
    public bool IsLatest { get; init; }
    public IReadOnlyCollection<PunchListItem> PunchItems { get; init; } = [];
    public IReadOnlyCollection<QualityDocumentLink> Documents { get; init; } = [];
    public IReadOnlyCollection<DocumentVersion> AvailableVersions { get; init; } = [];
    public IReadOnlyCollection<ApplicationUser> Users { get; init; } = [];
    public int RecordId => Incident?.Id ?? Rfi?.Id ?? Inspection!.Id;
    public QualityRecordKind Kind => Incident is not null ? QualityRecordKind.Incident :
        Rfi is not null ? QualityRecordKind.Rfi : QualityRecordKind.Inspection;
    public Guid RowVersion => Incident?.RowVersion ?? Rfi?.RowVersion ?? Inspection!.RowVersion;
    public bool CanAttachDocuments => Incident is not null ? Access.CanAttach(Incident) :
        Rfi is not null ? Access.CanAttach(Rfi) : Access.CanAttach(Inspection!);
    public bool CanManagePunch => Access.CanManage(Incident?.ProjectId ?? Inspection?.ProjectId ?? 0) &&
        Incident?.Status != IncidentStatus.Closed && Inspection?.AcceptedAt is null && Rfi is null;
}

public sealed class QualityIndexViewModel
{
    public required IReadOnlyCollection<Incident> Incidents { get; init; }
    public required IReadOnlyCollection<RfiRequest> Rfis { get; init; }
    public required IReadOnlyCollection<InspectionRequest> Inspections { get; init; }
    public bool CanManageQuality { get; init; }
    public required IReadOnlySet<int> WritableProjectIds { get; init; }
    public required IReadOnlySet<int> LatestInspectionIds { get; init; }
    public Services.QualityAccess? Access { get; init; }
    public QualitySearchViewModel Search { get; init; } = new();
    public IReadOnlyCollection<Project> Projects { get; init; } = [];
    public int IncidentCount { get; init; }
    public int RfiCount { get; init; }
    public int InspectionCount { get; init; }
    public const int PageSize = 20;
}
