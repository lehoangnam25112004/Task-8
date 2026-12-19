using System.ComponentModel.DataAnnotations;

namespace ConstructionProjectManagement.Models;

public enum MaterialAdjustmentKind
{
    [Display(Name = "Nhập bổ sung")] Restock,
    [Display(Name = "Tăng tồn kho")] Increase,
    [Display(Name = "Giảm tồn kho")] Decrease
}
