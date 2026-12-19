using System.ComponentModel.DataAnnotations;

namespace ConstructionProjectManagement.Models;

public enum MaterialTransactionType
{
    [Display(Name = "Nhập kho")] Receipt,
    [Display(Name = "Xuất kho")] Issue,
    [Display(Name = "Điều chỉnh tồn kho")] Adjustment
}
