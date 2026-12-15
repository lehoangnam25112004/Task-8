using System.ComponentModel.DataAnnotations;

namespace ConstructionProjectManagement.Models;

public enum WbsItemStatus
{
    [Display(Name = "Chưa bắt đầu")] NotStarted = 0,
    [Display(Name = "Đang thực hiện")] InProgress = 1,
    [Display(Name = "Hoàn thành")] Completed = 2,
    [Display(Name = "Tạm hoãn")] OnHold = 3,
    [Display(Name = "Đã lưu trữ")] Archived = 4
}
