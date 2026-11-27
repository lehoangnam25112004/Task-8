using System.ComponentModel.DataAnnotations;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.Services;

namespace ConstructionProjectManagement.ViewModels;

public sealed class EquipmentEditViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập mã thiết bị."), StringLength(50)]
    public string EquipmentCode { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập tên thiết bị."), StringLength(200)]
    public string Name { get; set; } = string.Empty;

    [StringLength(100)] public string? Category { get; set; }

    [StringLength(150)] public string? BrandModel { get; set; }

    [StringLength(100)] public string? SerialNumber { get; set; }

    [DataType(DataType.Date)] public DateTime? PurchaseDate { get; set; }

    public EquipmentStatus Status { get; set; } = EquipmentStatus.Available;

    [StringLength(1000)] public string? Notes { get; set; }

    public bool IsActive { get; set; } = true;

    public Guid ConcurrencyStamp { get; set; }

    public bool NotesOnly { get; set; }
}

public sealed class EquipmentAssignmentViewModel
{
    [Required]
    public int EquipmentId { get; set; }

    [Required]
    public int ProjectId { get; set; }

    public int? TaskId { get; set; }

    [Required]
    public string AssignedToId { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng chọn tình trạng khi bàn giao.")]
    public EquipmentCondition? HandoverCondition { get; set; }

    [StringLength(1000)] public string? Notes { get; set; }
}

public sealed class EquipmentIndexViewModel
{
    public required IReadOnlyCollection<Equipment> Equipment { get; init; }
    public required IReadOnlyCollection<EquipmentAssignment> Assignments { get; init; }
    public bool CanCreate { get; init; }
    public bool CanAssign { get; init; }
    public bool CanManageCatalog { get; init; }
    public IReadOnlySet<int> EditableEquipmentIds { get; init; } = new HashSet<int>();
    public IReadOnlySet<int> MaintenanceEquipmentIds { get; init; } = new HashSet<int>();
    public IReadOnlySet<int> ReturnAssignmentIds { get; init; } = new HashSet<int>();
    public string? CategoryFilter { get; set; }
    public bool ShowUngrouped { get; set; }
    public IEnumerable<Equipment> FilteredEquipment => Equipment.Where(item =>
        EquipmentCategoryCatalog.Matches(item.Category, CategoryFilter, ShowUngrouped));
    public IEnumerable<EquipmentAssignment> FilteredAssignments => Assignments.Where(item =>
        EquipmentCategoryCatalog.Matches(item.Equipment.Category, CategoryFilter, ShowUngrouped));
}

public sealed record EquipmentCategoryGroup(string? Name, int Count);

public sealed class EquipmentGroupsViewModel
{
    public required IReadOnlyList<EquipmentCategoryGroup> Groups { get; init; }
}

public sealed class EquipmentReturnViewModel
{
    public int AssignmentId { get; set; }
    [Required(ErrorMessage = "Vui lòng chọn tình trạng khi thu hồi.")]
    public EquipmentCondition? ReturnCondition { get; set; }
    public bool SendToMaintenance { get; set; }
    [StringLength(1000)] public string? ReturnNotes { get; set; }
}

public sealed class EquipmentMaintenanceViewModel
{
    public int EquipmentId { get; set; }
    public int? ProjectId { get; set; }
    [Required, StringLength(50)] public string MaintenanceType { get; set; } = string.Empty;
    [DataType(DataType.Date)] public DateTime PerformedAt { get; set; } = DateTime.Today;
    [DataType(DataType.Date)] public DateTime? CompletedAt { get; set; }
    public decimal? Cost { get; set; }
    [StringLength(200)] public string? VendorOrAssignee { get; set; }
    [StringLength(1000)] public string? Notes { get; set; }
    public EquipmentStatus StatusAfter { get; set; } = EquipmentStatus.Maintenance;
}

public sealed class EquipmentHistoryViewModel
{
    public required Equipment Equipment { get; init; }
    public required IReadOnlyCollection<EquipmentAssignment> Assignments { get; init; }
    public required IReadOnlyCollection<EquipmentMaintenanceLog> MaintenanceLogs { get; init; }
    public required IReadOnlyCollection<EquipmentAuditLog> AuditLogs { get; init; }
}
