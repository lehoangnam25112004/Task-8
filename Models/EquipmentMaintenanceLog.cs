using System.ComponentModel.DataAnnotations;

namespace ConstructionProjectManagement.Models;

public class EquipmentMaintenanceLog
{
    public int Id { get; set; }
    public int EquipmentId { get; set; }
    public Equipment Equipment { get; set; } = null!;
    public int? ProjectId { get; set; }
    public Project? Project { get; set; }
    [MaxLength(50)] public required string MaintenanceType { get; set; }
    public DateTime PerformedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public decimal? Cost { get; set; }
    [MaxLength(200)] public string? VendorOrAssignee { get; set; }
    [MaxLength(1000)] public string? Notes { get; set; }
    public string? CreatedByUserId { get; set; }
    public ApplicationUser? CreatedByUser { get; set; }
}
