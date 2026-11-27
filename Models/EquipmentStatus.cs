using System.ComponentModel.DataAnnotations;

namespace ConstructionProjectManagement.Models;

public enum EquipmentStatus
{
    [Display(Name = "Sẵn sàng")] Available = 0,
    [Display(Name = "Đang sử dụng")] InUse = 1,
    [Display(Name = "Bảo trì")] Maintenance = 2,
    [Display(Name = "Hỏng")] Damaged = 3,
    [Display(Name = "Mất")] Lost = 4,
    [Display(Name = "Ngừng sử dụng")] Decommissioned = 5
}
