using System.ComponentModel.DataAnnotations;

namespace ConstructionProjectManagement.Models;

public class PunchListHistory
{
    public int Id { get; set; }
    public int PunchListItemId { get; set; }
    public PunchListItem PunchListItem { get; set; } = null!;
    public PunchListStatus FromStatus { get; set; }
    public PunchListStatus ToStatus { get; set; }
    [MaxLength(50)] public required string ActionType { get; set; }
    [MaxLength(4000)] public string? Note { get; set; }
    public required string ChangedById { get; set; }
    public ApplicationUser ChangedBy { get; set; } = null!;
    [MaxLength(200)] public required string ActorDisplayName { get; set; }
    public DateTime ChangedAt { get; set; } = DateTime.UtcNow;
}
