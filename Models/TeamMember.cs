using System.ComponentModel.DataAnnotations;

namespace ConstructionProjectManagement.Models;

public class TeamMember
{
    public int Id { get; set; }

    public int TeamId { get; set; }

    public ConstructionTeam Team { get; set; } = null!;

    public int EmployeeId { get; set; }

    public Employee Employee { get; set; } = null!;
    [MaxLength(50)]
    public string? RoleInTeam { get; set; }
    public DateTime JoinedAt { get; set; } = DateTime.UtcNow;
    public DateTime? LeftAt { get; set; }
    public bool IsActive { get; set; } = true;
}
