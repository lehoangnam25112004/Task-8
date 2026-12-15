using System.ComponentModel.DataAnnotations;

namespace ConstructionProjectManagement.Models;

public class Material
{
    public int Id { get; set; }

    [MaxLength(50)]
    public required string MaterialCode { get; set; }

    [MaxLength(200)]
    public required string Name { get; set; }

    [MaxLength(100)]
    public string? Category { get; set; }

    [MaxLength(200)]
    public string NormalizedName { get; set; } = string.Empty;

    [MaxLength(30)]
    public required string Unit { get; set; }

    public decimal CurrentStock { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
    [MaxLength(36)]
    public string ConcurrencyStamp { get; set; } = Guid.NewGuid().ToString();

    public ICollection<MaterialRequestItem> RequestItems { get; set; } = [];

    public ICollection<MaterialTransaction> Transactions { get; set; } = [];
}
