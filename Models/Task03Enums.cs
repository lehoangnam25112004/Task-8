using System.ComponentModel.DataAnnotations;

namespace ConstructionProjectManagement.Models;

public enum ContractType
{
    [Display(Name = "Thi công xây dựng")] Construction,
    [Display(Name = "Tư vấn thiết kế")] DesignConsulting,
    [Display(Name = "Tư vấn giám sát")] SupervisionConsulting,
    [Display(Name = "Khảo sát")] Survey,
    [Display(Name = "Quản lý dự án")] ProjectManagement,
    [Display(Name = "Cung cấp vật tư")] MaterialSupply,
    [Display(Name = "Thí nghiệm / Kiểm định")] TestingInspection,
    [Display(Name = "Bảo trì")] Maintenance,
    [Display(Name = "Khác")] Other
}

public enum ContractPartyRole
{
    [Display(Name = "Khách hàng")] Client,
    [Display(Name = "Nhà thầu")] Contractor,
    [Display(Name = "Tư vấn")] Consultant,
    [Display(Name = "Nhà cung cấp")] Supplier,
    [Display(Name = "Khác")] Other
}

public enum DocumentApprovalStatus
{
    [Display(Name = "Bản nháp")] Draft,
    [Display(Name = "Chờ kiểm tra cấp 1")] PendingReview,
    [Display(Name = "Chờ phê duyệt")] PendingApproval,
    [Display(Name = "Đã phê duyệt")] Approved,
    [Display(Name = "Bị từ chối")] Rejected
}

public enum AmendmentApprovalStatus
{
    [Display(Name = "Nháp")] Draft,
    [Display(Name = "Chờ kiểm tra")] PendingReview,
    [Display(Name = "Chờ phê duyệt")] PendingApproval,
    [Display(Name = "Đã phê duyệt")] Approved,
    [Display(Name = "Bị từ chối")] Rejected
}
