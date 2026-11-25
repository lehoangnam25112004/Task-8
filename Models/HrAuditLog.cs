using System.ComponentModel.DataAnnotations;

namespace ConstructionProjectManagement.Models;

public class HrAuditLog
{
    public int Id { get; set; }
    [MaxLength(50)] public required string EntityType { get; set; }
    public int EntityId { get; set; }
    [MaxLength(50)] public required string Action { get; set; }
    public required string PerformedByUserId { get; set; }
    public ApplicationUser PerformedBy { get; set; } = null!;
    public DateTime PerformedAt { get; set; } = DateTime.UtcNow;
    public required string Detail { get; set; }
}
