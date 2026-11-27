using System.ComponentModel.DataAnnotations;

namespace ConstructionProjectManagement.Models;

public enum EquipmentCondition
{
    [Display(Name = "Tốt")] Good = 0,
    [Display(Name = "Cần bảo trì")] NeedsMaintenance = 1,
    [Display(Name = "Hỏng")] Damaged = 2,
    [Display(Name = "Thiếu phụ kiện")] MissingParts = 3
}
