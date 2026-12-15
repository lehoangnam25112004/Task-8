using System.ComponentModel.DataAnnotations;

namespace ConstructionProjectManagement.Models;

public enum ContractType
{
    Construction,
    DesignConsulting,
    SupervisionConsulting,
    Survey,
    ProjectManagement,
    MaterialSupply,
    TestingInspection,
    Maintenance,
    Other
}

public enum ContractPartyRole
{
    Client,
    Contractor,
    Consultant,
    Supplier,
    Other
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
