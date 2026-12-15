using System.ComponentModel.DataAnnotations;

namespace ConstructionProjectManagement.Models;

public enum ProjectStatus
{
    [Display(Name = "Nháp")] Draft,
    [Display(Name = "Lập kế hoạch")] Planning,
    [Display(Name = "Đang thực hiện")] InProgress,
    [Display(Name = "Tạm dừng")] OnHold,
    [Display(Name = "Hoàn thành")] Completed,
    [Display(Name = "Đã hủy")] Cancelled
}
