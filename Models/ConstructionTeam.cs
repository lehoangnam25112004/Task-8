using System.ComponentModel.DataAnnotations;

namespace ConstructionProjectManagement.Models;

public class ConstructionTeam
{
    public int Id { get; set; }

    [MaxLength(100)]
    public required string Name { get; set; }

    [MaxLength(500)]
    public string? Description { get; set; }

    [MaxLength(200)]
    public string NormalizedName { get; set; } = string.Empty;
    public int? ProjectId { get; set; }
    public Project? Project { get; set; }
    public int? LeaderId { get; set; }
    public Employee? Leader { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<TeamMember> Members { get; set; } = [];
}
