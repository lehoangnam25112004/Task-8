using System.ComponentModel.DataAnnotations;

namespace ConstructionProjectManagement.Models;

public class PunchListItem
{
    public int Id { get; set; }
    public int? IncidentId { get; set; }
    public Incident? Incident { get; set; }
    public int? InspectionRequestId { get; set; }
    public InspectionRequest? InspectionRequest { get; set; }
    [MaxLength(4000)] public required string Description { get; set; }
    public string? AssignedToId { get; set; }
    public ApplicationUser? AssignedTo { get; set; }
    public DateTime? DueDate { get; set; }
    public PunchListStatus Status { get; set; }
    [MaxLength(4000)] public string? Resolution { get; set; }
    [MaxLength(4000)] public string? VerificationNote { get; set; }
    public string? VerifiedById { get; set; }
    public ApplicationUser? VerifiedBy { get; set; }
    public DateTime? VerifiedAt { get; set; }
    public ICollection<PunchListHistory> History { get; set; } = [];
}
