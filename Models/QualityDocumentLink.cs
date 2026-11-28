using System.ComponentModel.DataAnnotations;

namespace ConstructionProjectManagement.Models;

public class QualityDocumentLink
{
    public int Id { get; set; }
    public int? IncidentId { get; set; }
    public Incident? Incident { get; set; }
    public int? RfiRequestId { get; set; }
    public RfiRequest? RfiRequest { get; set; }
    public int? InspectionRequestId { get; set; }
    public InspectionRequest? InspectionRequest { get; set; }
    public int ProjectDocumentId { get; set; }
    public ProjectDocument ProjectDocument { get; set; } = null!;
    public int DocumentVersionId { get; set; }
    public DocumentVersion DocumentVersion { get; set; } = null!;
    public required string LinkedById { get; set; }
    public ApplicationUser LinkedBy { get; set; } = null!;
    [MaxLength(1000)] public string? Note { get; set; }
    public DateTime LinkedAt { get; set; } = DateTime.UtcNow;
}
