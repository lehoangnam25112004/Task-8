using System.ComponentModel.DataAnnotations;

namespace ConstructionProjectManagement.Models;

public class IncidentHistory
{
    public int Id { get; set; }
    public int IncidentId { get; set; }
    public Incident Incident { get; set; } = null!;
    public IncidentStatus FromStatus { get; set; }
    public IncidentStatus ToStatus { get; set; }
    [MaxLength(50)] public required string ActionType { get; set; }
    [MaxLength(6000)] public string? Note { get; set; }
    public required string ChangedById { get; set; }
    public ApplicationUser ChangedBy { get; set; } = null!;
    [MaxLength(200)] public required string ActorDisplayName { get; set; }
    public DateTime ChangedAt { get; set; } = DateTime.UtcNow;
}
