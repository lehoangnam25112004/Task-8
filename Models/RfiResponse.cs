using System.ComponentModel.DataAnnotations;

namespace ConstructionProjectManagement.Models;

public class RfiResponse
{
    public int Id { get; set; }
    public int RfiRequestId { get; set; }
    public RfiRequest RfiRequest { get; set; } = null!;
    public int RevisionNo { get; set; }
    [MaxLength(4000)] public required string ResponseText { get; set; }
    public string? RespondedById { get; set; }
    public ApplicationUser? RespondedBy { get; set; }
    [MaxLength(200)] public required string ActorDisplayName { get; set; }
    public DateTime? RespondedAt { get; set; } = DateTime.UtcNow;
    public bool IsAccepted { get; set; }
    public bool IsLegacy { get; set; }
}
