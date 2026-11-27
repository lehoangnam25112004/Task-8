using System.ComponentModel.DataAnnotations;

namespace ConstructionProjectManagement.Models;

public class Equipment
{
    public int Id { get; set; }

    [MaxLength(50)]
    public required string EquipmentCode { get; set; }

    [MaxLength(200)]
    public required string Name { get; set; }

    [MaxLength(100)]
    public string? Category { get; set; }

    [MaxLength(150)]
    public string? BrandModel { get; set; }

    [MaxLength(100)]
    public string? SerialNumber { get; set; }

    public EquipmentStatus Status { get; set; } = EquipmentStatus.Available;

    public DateTime? PurchaseDate { get; set; }

    [MaxLength(1000)]
    public string? Notes { get; set; }

    public bool IsActive { get; set; } = true;

    public Guid ConcurrencyStamp { get; set; } = Guid.NewGuid();

    public DateTime? CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAt { get; set; }

    public ICollection<EquipmentAssignment> Assignments { get; set; } = [];

    public ICollection<EquipmentMaintenanceLog> MaintenanceLogs { get; set; } = [];

    public ICollection<EquipmentAuditLog> AuditLogs { get; set; } = [];
}
