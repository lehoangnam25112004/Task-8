using System.ComponentModel.DataAnnotations;

namespace ConstructionProjectManagement.Models;

public class ConstructionLog
{
    public int Id { get; set; }
    public int ProjectId { get; set; }
    public Project Project { get; set; } = null!;
    public DateTime LogDate { get; set; }
    public required string CreatedById { get; set; }
    public ApplicationUser CreatedBy { get; set; } = null!;
    [MaxLength(100)] public string? Weather { get; set; }
    [MaxLength(2000)] public string? Workforce { get; set; }
    [MaxLength(4000)] public string? WorkPerformed { get; set; }
    [MaxLength(4000)] public string? MaterialsUsed { get; set; }
    [MaxLength(4000)] public string? EquipmentUsed { get; set; }
    public int? EquipmentId { get; set; }
    public Equipment? Equipment { get; set; }
    [MaxLength(4000)] public string? Issues { get; set; }
    [MaxLength(260)] public string? AttachmentFileName { get; set; }
    [MaxLength(500)] public string? AttachmentStorageName { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [MaxLength(50)] public string? LogCode { get; set; }
    [MaxLength(200)] public string? SiteArea { get; set; }
    [MaxLength(50)] public string ShiftName { get; set; } = "Ca ngày";
    [MaxLength(50)] public string? WeatherCondition { get; set; }
    public ConstructionLogStatus Status { get; set; } = ConstructionLogStatus.Draft;
    public bool IsLateEntry { get; set; }
    [MaxLength(500)] public string? LateReason { get; set; }
    public string? UpdatedById { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public string? ConfirmedById { get; set; }
    public DateTime? ConfirmedAt { get; set; }
    public string? ApprovedById { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public int RowVersion { get; set; } = 1;

    public ICollection<ConstructionLogActivity> Activities { get; set; } = [];
    public ICollection<ConstructionLogWorkforce> Workforces { get; set; } = [];
    public ICollection<ConstructionLogEquipment> Equipments { get; set; } = [];
    public ICollection<ConstructionLogMaterial> Materials { get; set; } = [];
    public ICollection<ConstructionLogAttachment> Attachments { get; set; } = [];
    public ICollection<ConstructionLogHistory> Histories { get; set; } = [];
}
