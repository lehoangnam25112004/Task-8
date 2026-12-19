using System.ComponentModel.DataAnnotations;
using System.Reflection;

namespace ConstructionProjectManagement.Models;

public static class EnumDisplayExtensions
{
    public static string DisplayName(this Enum value) =>
        value.GetType().GetField(value.ToString())?.GetCustomAttribute<DisplayAttribute>()?.GetName()
        ?? Helpers.UiDisplay.Status(value.ToString());

    public static string StatusBadgeClass(this Enum value) => value.ToString() switch
    {
        "InProgress" or "InUse" or "Assigned" or "Open" => "text-bg-primary",
        "Completed" or "Approved" or "Confirmed" or "Accepted" or "Passed" or "Resolved"
            or "Verified" or "Closed" or "Answered" or "Issued" or "Liquidated" or "Available" or "Good" => "text-bg-success",
        "Pending" or "PendingInspection" or "PendingReview" or "PendingApproval" or "Submitted"
            or "OnHold" or "Suspended" or "Planning" or "RevisionRequired" or "NeedsRework"
            or "Maintenance" or "NeedsMaintenance" => "text-bg-warning",
        "Cancelled" or "Terminated" or "Rejected" or "Failed" or "Damaged" or "Lost" or "MissingParts" => "text-bg-danger",
        _ => "text-bg-secondary"
    };

    public static string ExecutionStatusName(this string status) => status switch
    {
        "InProgress" => "Đang thực hiện",
        "Completed" => "Hoàn thành",
        "Paused" => "Tạm dừng",
        _ => Helpers.UiDisplay.Status(status)
    };

    public static string ExecutionStatusBadgeClass(this string status) => status switch
    {
        "InProgress" => "text-bg-primary",
        "Completed" => "text-bg-success",
        "Paused" => "text-bg-warning",
        _ => "text-bg-secondary"
    };
}
