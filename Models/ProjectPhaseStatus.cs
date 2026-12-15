using System.ComponentModel.DataAnnotations;

namespace ConstructionProjectManagement.Models;

public enum ProjectPhaseStatus
{
    [Display(Name = "Chưa bắt đầu")] NotStarted = 0,
    [Display(Name = "Đang thực hiện")] InProgress = 1,
    [Display(Name = "Hoàn thành")] Completed = 2,
    [Display(Name = "Đã lưu trữ")] Archived = 3
}
