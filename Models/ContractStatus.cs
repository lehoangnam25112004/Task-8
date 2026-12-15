using System.ComponentModel.DataAnnotations;

namespace ConstructionProjectManagement.Models;

public enum ContractStatus
{
    [Display(Name = "Nháp")] Draft,
    [Display(Name = "Chờ phê duyệt")] PendingApproval,
    [Display(Name = "Đang thực hiện")] InProgress,
    [Display(Name = "Tạm dừng")] Suspended,
    [Display(Name = "Hoàn thành")] Completed,
    [Display(Name = "Đã chấm dứt")] Terminated,
    [Display(Name = "Đã thanh lý")] Liquidated
}
