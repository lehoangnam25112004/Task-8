using System.ComponentModel.DataAnnotations;

namespace ConstructionProjectManagement.Models;

public class RfiHistory
{
    public int Id { get; set; }
    public int RfiRequestId { get; set; }
    public RfiRequest RfiRequest { get; set; } = null!;
    public RfiStatus FromStatus { get; set; }
    public RfiStatus ToStatus { get; set; }
    [MaxLength(50)] public required string ActionType { get; set; }
    [MaxLength(6000)] public string? Note { get; set; }
    public required string ChangedById { get; set; }
    public ApplicationUser ChangedBy { get; set; } = null!;
    [MaxLength(200)] public required string ActorDisplayName { get; set; }
    public DateTime ChangedAt { get; set; } = DateTime.UtcNow;
}
