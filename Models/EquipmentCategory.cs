using System.ComponentModel.DataAnnotations;

namespace ConstructionProjectManagement.Models;

public sealed class EquipmentCategory
{
    public int Id { get; set; }
    [MaxLength(100)] public string Name { get; set; } = string.Empty;
    [MaxLength(100)] public string NormalizedName { get; set; } = string.Empty;
    [MaxLength(500)] public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
    [MaxLength(36)] public string ConcurrencyStamp { get; set; } = Guid.NewGuid().ToString();
}
