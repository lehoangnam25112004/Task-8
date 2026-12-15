using System.ComponentModel.DataAnnotations;

namespace ConstructionProjectManagement.Models;

public enum MaterialRequestStatus
{
    [Display(Name = "Chờ duyệt")] Pending,
    [Display(Name = "Đã duyệt")] Approved,
    [Display(Name = "Bị từ chối")] Rejected,
    [Display(Name = "Đã xuất")] Issued
}
