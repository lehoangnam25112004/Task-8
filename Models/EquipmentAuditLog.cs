using System.ComponentModel.DataAnnotations;

namespace ConstructionProjectManagement.Models;

public class EquipmentAuditLog
{
    public int Id { get; set; }
    public int EquipmentId { get; set; }
    public Equipment Equipment { get; set; } = null!;
    [MaxLength(50)] public required string Action { get; set; }
    [MaxLength(500)] public string? OldValue { get; set; }
    [MaxLength(500)] public string? NewValue { get; set; }
    public string? ActorUserId { get; set; }
    public ApplicationUser? ActorUser { get; set; }
    [MaxLength(100)] public string? ActorRole { get; set; }
    public int? ProjectId { get; set; }
    public DateTime OccurredAt { get; set; } = DateTime.UtcNow;
    [MaxLength(1000)] public string? ReasonOrNotes { get; set; }
}
