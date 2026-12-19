using System.Globalization;
using ConstructionProjectManagement.Models;
using TaskStatus = ConstructionProjectManagement.Models.TaskStatus;

namespace ConstructionProjectManagement.Helpers;

public static class UiDisplay
{
    private static readonly CultureInfo Vietnamese = CultureInfo.GetCultureInfo("vi-VN");
    private const string VietnameseLetters = "ăâđêôơưĂÂĐÊÔƠƯáàảãạấầẩẫậắằẳẵặéèẻẽẹếềểễệíìỉĩịóòỏõọốồổỗộớờởỡợúùủũụứừửữựýỳỷỹỵÁÀẢÃẠẤẦẨẪẬẮẰẲẴẶÉÈẺẼẸẾỀỂỄỆÍÌỈĨỊÓÒỎÕỌỐỒỔỖỘỚỜỞỠỢÚÙỦŨỤỨỪỬỮỰÝỲỶỸỴ";

    public static IReadOnlyDictionary<string, string> Actions { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["Created"] = "Tạo mới", ["Updated"] = "Cập nhật", ["Deleted"] = "Xóa",
        ["Archived"] = "Lưu trữ", ["Restored"] = "Khôi phục", ["Cancelled"] = "Hủy",
        ["Approved"] = "Phê duyệt", ["Rejected"] = "Từ chối", ["Submitted"] = "Gửi duyệt",
        ["Resubmitted"] = "Gửi duyệt lại", ["Reviewed"] = "Kiểm tra",
        ["ApprovedStep1"] = "Thông qua cấp 1", ["ApprovedFinal"] = "Phê duyệt cuối",
        ["Confirmed"] = "Xác nhận", ["Reopened"] = "Mở lại", ["Deactivated"] = "Ngừng hoạt động",
        ["Submit"] = "Gửi nghiệm thu", ["Accept"] = "Nghiệm thu", ["Reject"] = "Từ chối",
        ["Responded"] = "Phản hồi", ["Accepted"] = "Nghiệm thu",
        ["DocumentLinked"] = "Liên kết hồ sơ", ["InspectionLinked"] = "Liên kết nghiệm thu",
        ["ChecklistChecked"] = "Kiểm tra danh sách kiểm tra",
        ["Assign"] = "Phân công", ["Resolve"] = "Khắc phục", ["Close"] = "Đóng",
        ["Reopen"] = "Mở lại", ["Clarify"] = "Làm rõ", ["RequestRevision"] = "Yêu cầu chỉnh sửa",
        ["Confirm"] = "Xác nhận", ["ApproveLock"] = "Phê duyệt và khóa",
        ["StatusChanged"] = "Đổi trạng thái", ["ProgressUpdated"] = "Cập nhật tiến độ",
        ["MetadataUpdated"] = "Cập nhật thông tin", ["ScheduleUpdated"] = "Điều chỉnh kế hoạch",
        ["AssigneeChanged"] = "Thay đổi người phụ trách", ["WbsChanged"] = "Thay đổi hạng mục công việc",
        ["ParentChanged"] = "Thay đổi công việc cha", ["DependencyAdded"] = "Thêm phụ thuộc",
        ["DependencyRemoved"] = "Xóa phụ thuộc", ["CommentAdded"] = "Thêm bình luận",
        ["CommentUpdated"] = "Sửa bình luận", ["CommentEdited"] = "Sửa bình luận",
        ["CommentDeleted"] = "Xóa bình luận", ["BlockerResolved"] = "Giải quyết vướng mắc",
        ["VersionUploaded"] = "Tải phiên bản mới", ["Uploaded"] = "Tải lên",
        ["Downloaded"] = "Tải xuống", ["Previewed"] = "Xem trước",
        ["LockAcquired"] = "Khóa chỉnh sửa", ["LockReleased"] = "Nhả khóa chỉnh sửa",
        ["AmendmentCreated"] = "Tạo phụ lục", ["AmendmentApproved"] = "Phê duyệt phụ lục",
        ["AttachmentLinked"] = "Liên kết minh chứng", ["AttachmentUnlinked"] = "Gỡ liên kết minh chứng",
        ["RevisionRequested"] = "Yêu cầu chỉnh sửa", ["ApprovedLocked"] = "Phê duyệt và khóa",
        ["Assigned"] = "Phân công", ["Returned"] = "Thu hồi", ["Transferred"] = "Điều chuyển",
        ["MaintenanceLogged"] = "Ghi nhận bảo trì", ["CategoryChanged"] = "Thay đổi danh mục",
        ["MemberAdded"] = "Thêm thành viên", ["MemberRemoved"] = "Xóa thành viên",
        ["RoleAssigned"] = "Phân công vai trò", ["RoleEnded"] = "Kết thúc vai trò",
        ["CreateMaterial"] = "Tạo vật tư", ["UpdateMaterial"] = "Cập nhật vật tư",
        ["ToggleMaterialActive"] = "Thay đổi trạng thái vật tư", ["ToggleCategoryActive"] = "Thay đổi trạng thái danh mục",
        ["OpeningReceipt"] = "Nhập tồn đầu kỳ", ["AdjustStock"] = "Điều chỉnh tồn kho",
        ["CreateRequest"] = "Tạo phiếu yêu cầu", ["UpdateRequest"] = "Cập nhật phiếu yêu cầu",
        ["ApproveRequest"] = "Phê duyệt phiếu yêu cầu", ["RejectRequest"] = "Từ chối phiếu yêu cầu",
        ["IssueRequest"] = "Xuất vật tư", ["CurrencySet"] = "Thiết lập loại tiền",
        ["BudgetProposed"] = "Đề xuất dự toán", ["BudgetUpdated"] = "Cập nhật dự toán",
        ["BudgetApproved"] = "Phê duyệt dự toán", ["ExpenseCreated"] = "Ghi nhận chi phí",
        ["ExpenseUpdated"] = "Cập nhật chi phí", ["ExpenseSubmitted"] = "Gửi duyệt chi phí",
        ["ExpenseConfirmed"] = "Xác nhận chi phí", ["ExpenseRejected"] = "Từ chối chi phí",
        ["CorrectionCreated"] = "Tạo điều chỉnh", ["SupplementCreated"] = "Tạo biên bản bổ sung",
        ["AcceptanceAssigned"] = "Phân công nghiệm thu", ["PunchUpdated"] = "Cập nhật tồn tại",
        ["CostSnapshotCreated"] = "Chốt báo cáo chi phí", ["CostSnapshotPublished"] = "Công bố báo cáo chi phí",
        ["ProgressSnapshotCreated"] = "Chốt báo cáo tiến độ", ["ProgressSnapshotPublished"] = "Công bố báo cáo tiến độ",
        ["QualitySnapshotCreated"] = "Chốt báo cáo chất lượng", ["QualitySnapshotPublished"] = "Công bố báo cáo chất lượng",
        ["ResourceSnapshotCreated"] = "Chốt báo cáo nguồn lực", ["ResourceSnapshotPublished"] = "Công bố báo cáo nguồn lực",
        ["ProjectArchived"] = "Lưu trữ dự án"
    };

    public static IReadOnlyDictionary<string, string> Fields { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["PercentComplete"] = "Tiến độ hoàn thành", ["Status"] = "Trạng thái", ["Priority"] = "Mức ưu tiên",
        ["Title"] = "Tiêu đề", ["Name"] = "Tên", ["Description"] = "Mô tả",
        ["StartDate"] = "Ngày bắt đầu", ["EndDate"] = "Ngày kết thúc",
        ["PlannedStartDate"] = "Ngày bắt đầu kế hoạch", ["PlannedEndDate"] = "Ngày kết thúc kế hoạch",
        ["ActualStartDate"] = "Ngày bắt đầu thực tế", ["ActualEndDate"] = "Ngày kết thúc thực tế",
        ["ExpectedEndDate"] = "Ngày kết thúc dự kiến", ["EffectiveDate"] = "Ngày hiệu lực",
        ["ExpiryDate"] = "Ngày hết hạn", ["ExpirationDate"] = "Ngày hết hạn", ["NewExpirationDate"] = "Ngày hết hạn mới",
        ["AssignedTo"] = "Người phụ trách", ["AssignedToId"] = "Người phụ trách", ["UserId"] = "Nhân sự",
        ["ProjectManagerId"] = "Quản lý dự án", ["ProjectId"] = "Dự án", ["TaskId"] = "Công việc",
        ["WorkItemId"] = "Hạng mục công việc", ["ParentTaskId"] = "Công việc cha",
        ["PredecessorTaskId"] = "Công việc tiền nhiệm", ["DepartmentId"] = "Phòng ban", ["EmployeeId"] = "Nhân viên",
        ["TeamId"] = "Đội thi công", ["MemberId"] = "Thành viên", ["ProjectRoleId"] = "Vai trò dự án",
        ["Role"] = "Vai trò", ["RoleCode"] = "Vai trò", ["RoleName"] = "Vai trò", ["ActorRole"] = "Vai trò người thực hiện",
        ["Value"] = "Giá trị", ["Amount"] = "Số tiền", ["ContractValue"] = "Giá trị hợp đồng",
        ["ValueAdjustment"] = "Giá trị điều chỉnh", ["Budget"] = "Ngân sách", ["Cost"] = "Chi phí",
        ["CurrencyCode"] = "Mã tiền tệ", ["Quantity"] = "Số lượng", ["Unit"] = "Đơn vị",
        ["CurrentStock"] = "Tồn kho", ["Stock"] = "Tồn kho", ["QuantityRequested"] = "Số lượng yêu cầu",
        ["QuantityIssued"] = "Số lượng đã xuất", ["Category"] = "Danh mục", ["CategoryId"] = "Danh mục",
        ["IsActive"] = "Tình trạng hoạt động", ["IsArchived"] = "Tình trạng lưu trữ",
        ["IsBlocker"] = "Tình trạng vướng mắc", ["RequiresInspection"] = "Yêu cầu nghiệm thu",
        ["IsCurrent"] = "Phiên bản hiện tại", ["IsConfirmed"] = "Tình trạng xác nhận",
        ["Reason"] = "Lý do", ["ArchiveReason"] = "Lý do lưu trữ", ["RejectionReason"] = "Lý do từ chối",
        ["CancelReason"] = "Lý do hủy", ["DelayReason"] = "Lý do chậm", ["Note"] = "Ghi chú", ["Notes"] = "Ghi chú",
        ["Content"] = "Nội dung", ["Comment"] = "Bình luận", ["CommentOrReason"] = "Nhận xét / Lý do",
        ["ChangeDescription"] = "Nội dung thay đổi", ["VersionNumber"] = "Số phiên bản",
        ["ApprovalStatus"] = "Trạng thái phê duyệt", ["Action"] = "Thao tác",
        ["OldValue"] = "Giá trị trước", ["NewValue"] = "Giá trị sau", ["Detail"] = "Chi tiết",
        ["CreatedAt"] = "Thời gian tạo", ["UpdatedAt"] = "Thời gian cập nhật",
        ["PerformedAt"] = "Thời gian thực hiện", ["UploadedAt"] = "Thời gian tải lên",
        ["FullName"] = "Họ tên", ["UserName"] = "Tên đăng nhập", ["Password"] = "Mật khẩu",
        ["ConfirmPassword"] = "Xác nhận mật khẩu", ["Email"] = "Thư điện tử", ["PhoneNumber"] = "Số điện thoại",
        ["File"] = "Tệp", ["FileName"] = "Tên tệp", ["OriginalFileName"] = "Tên tệp gốc",
        ["StoredFileName"] = "Tên tệp lưu trữ", ["FileSize"] = "Dung lượng tệp",
        ["Items"] = "Danh sách", ["Lines"] = "Các dòng chi tiết", ["MaterialId"] = "Vật tư",
        ["EquipmentId"] = "Thiết bị", ["DocumentId"] = "Tài liệu", ["ContractId"] = "Hợp đồng",
        ["MaterialCode"] = "Mã vật tư", ["EquipmentCode"] = "Mã thiết bị", ["DocumentCode"] = "Mã tài liệu",
        ["ProjectCode"] = "Mã dự án", ["ContractNumber"] = "Số hợp đồng",
        ["ReceiverName"] = "Người nhận", ["DocumentReference"] = "Chứng từ", ["HandoverNote"] = "Ghi chú bàn giao",
        ["Material"] = "Vật tư", ["MaterialRequest"] = "Phiếu yêu cầu vật tư",
        ["Employee"] = "Nhân viên", ["Department"] = "Phòng ban", ["ConstructionTeam"] = "Đội thi công",
        ["TeamMember"] = "Thành viên đội", ["Version"] = "Phiên bản", ["Record"] = "Bản ghi",
        ["MaterialCategory"] = "Nhóm vật tư", ["HandoverCondition"] = "Tình trạng bàn giao",
        ["ReturnCondition"] = "Tình trạng thu hồi", ["MaintenanceType"] = "Loại bảo trì",
        ["ClientName"] = "Tên khách hàng", ["ClientPartyId"] = "Bên khách hàng", ["ContractorPartyId"] = "Bên nhà thầu",
        ["ContractType"] = "Loại hợp đồng", ["Currency"] = "Loại tiền", ["EmployeeCode"] = "Mã nhân viên",
        ["HireDate"] = "Ngày vào làm", ["Location"] = "Địa điểm", ["ParentWorkItemId"] = "Hạng mục cha",
        ["Phone"] = "Số điện thoại", ["Position"] = "Chức danh", ["ProgressPercentage"] = "Tiến độ hoàn thành",
        ["ProjectManagerChangeReason"] = "Lý do thay đổi quản lý dự án", ["ProjectPhaseId"] = "Giai đoạn dự án",
        ["ScheduleReason"] = "Lý do điều chỉnh kế hoạch", ["ScopeOfWork"] = "Phạm vi công việc",
        ["SequenceOrder"] = "Thứ tự", ["SignedDate"] = "Ngày ký", ["WbsCode"] = "Mã hạng mục công việc",
        ["OldPassword"] = "Mật khẩu hiện tại", ["NewPassword"] = "Mật khẩu mới",
        ["NewEmail"] = "Thư điện tử mới", ["TwoFactorCode"] = "Mã xác thực hai bước",
        ["RecoveryCode"] = "Mã khôi phục", ["RememberMachine"] = "Ghi nhớ trình duyệt",
        ["RememberMe"] = "Ghi nhớ đăng nhập", ["Code"] = "Mã"
    };

    private static readonly IReadOnlyDictionary<string, string> Roles = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["Admin"] = "Quản trị viên", ["User"] = "Người dùng",
        ["Project Director"] = "Giám đốc dự án", ["ProjectDirector"] = "Giám đốc dự án",
        ["Project Manager"] = "Quản lý dự án", ["ProjectManager"] = "Quản lý dự án", ["PROJECT_MANAGER"] = "Quản lý dự án",
        ["Deputy Project Manager"] = "Phó quản lý dự án", ["DEPUTY_PROJECT_MANAGER"] = "Phó quản lý dự án",
        ["Site Manager"] = "Chỉ huy công trường", ["SiteManager"] = "Chỉ huy công trường", ["SITE_MANAGER"] = "Chỉ huy công trường",
        ["Supervising Engineer"] = "Kỹ sư giám sát", ["SupervisingEngineer"] = "Kỹ sư giám sát", ["SUPERVISING_ENGINEER"] = "Kỹ sư giám sát",
        ["Worker"] = "Công nhân", ["Materials Staff"] = "Nhân viên vật tư", ["MaterialsStaff"] = "Nhân viên vật tư",
        ["Client Representative"] = "Đại diện khách hàng", ["ClientRepresentative"] = "Đại diện khách hàng"
    };

    private static readonly IReadOnlyDictionary<string, string> Labels = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["Pending"] = "Chờ xử lý", ["Draft"] = "Bản nháp", ["InProgress"] = "Đang thực hiện",
        ["Completed"] = "Hoàn thành", ["Cancelled"] = "Đã hủy", ["OnHold"] = "Tạm dừng", ["Paused"] = "Tạm dừng",
        ["PendingInspection"] = "Chờ nghiệm thu", ["PendingReview"] = "Chờ kiểm tra cấp 1",
        ["PendingApproval"] = "Chờ phê duyệt", ["Approved"] = "Đã phê duyệt", ["Rejected"] = "Bị từ chối",
        ["Submitted"] = "Đã gửi duyệt", ["Resubmitted"] = "Đã gửi duyệt lại", ["Reviewed"] = "Đã kiểm tra",
        ["ApprovedStep1"] = "Đã thông qua cấp 1", ["ApprovedFinal"] = "Đã phê duyệt cuối",
        ["Confirmed"] = "Đã xác nhận", ["Archived"] = "Đã lưu trữ", ["Restored"] = "Đã khôi phục",
        ["Open"] = "Đang mở", ["Closed"] = "Đã đóng", ["Resolved"] = "Đã xử lý", ["Verified"] = "Đã xác minh",
        ["Answered"] = "Đã phản hồi", ["Accepted"] = "Đã nghiệm thu", ["Passed"] = "Đạt", ["Failed"] = "Không đạt",
        ["Issued"] = "Đã xuất", ["Planning"] = "Đang lập kế hoạch", ["Suspended"] = "Tạm ngừng",
        ["Terminated"] = "Chấm dứt", ["Liquidated"] = "Đã thanh lý", ["RevisionRequired"] = "Cần chỉnh sửa",
        ["NeedsRework"] = "Cần làm lại", ["Available"] = "Sẵn sàng", ["Assigned"] = "Đã phân công",
        ["InUse"] = "Đang sử dụng", ["Maintenance"] = "Đang bảo trì", ["NeedsMaintenance"] = "Cần bảo trì",
        ["Good"] = "Tốt", ["Damaged"] = "Hư hỏng", ["Lost"] = "Thất lạc", ["MissingParts"] = "Thiếu phụ kiện",
        ["Decommissioned"] = "Ngừng sử dụng", ["NotApplicable"] = "Không áp dụng",
        ["Low"] = "Thấp", ["Medium"] = "Trung bình", ["Normal"] = "Bình thường", ["High"] = "Cao", ["Urgent"] = "Khẩn cấp",
        ["Technical"] = "Kỹ thuật", ["Safety"] = "An toàn", ["Minutes"] = "Biên bản", ["Other"] = "Khác",
        ["Contract"] = "Hợp đồng", ["General"] = "Chung", ["Legacy"] = "Dữ liệu cũ",
        ["InternalHandover"] = "Bàn giao nội bộ", ["ClientHandover"] = "Bàn giao khách hàng",
        ["Preventive"] = "Bảo trì định kỳ", ["Corrective"] = "Sửa chữa", ["Inspection"] = "Kiểm tra",
        ["Repair"] = "Sửa chữa", ["Routine"] = "Bảo trì thường xuyên", ["Emergency"] = "Bảo trì khẩn cấp",
        ["Labor"] = "Nhân công", ["Materials"] = "Vật tư", ["Equipment"] = "Thiết bị",
        ["Subcontractor"] = "Nhà thầu phụ", ["SiteOverhead"] = "Chi phí công trường",
        ["Contingency"] = "Dự phòng", ["Site"] = "Công trường", ["Increase"] = "Tăng", ["Decrease"] = "Giảm",
        ["Progress"] = "Tiến độ", ["Quality"] = "Chất lượng", ["Handover"] = "Bàn giao", ["Resources"] = "Nguồn lực",
        ["TransferMinute"] = "Biên bản bàn giao", ["AsBuiltDrawing"] = "Bản vẽ hoàn công",
        ["OperationManual"] = "Hướng dẫn vận hành", ["MaintenanceManual"] = "Hướng dẫn bảo trì",
        ["AcceptanceMinute"] = "Biên bản nghiệm thu", ["ScopeCancellationMinute"] = "Biên bản hủy phạm vi",
        ["MaterialHandover"] = "Bàn giao vật tư"
    };

    internal static bool HasVietnamese(string value) => value.Any(character => VietnameseLetters.Contains(character));
    public static string Action(string? value) => string.IsNullOrWhiteSpace(value) ? "Chưa ghi nhận thao tác" :
        Actions.TryGetValue(value.Trim(), out var label) ? label : HasVietnamese(value) ? value : "Thao tác khác";
    public static string Field(string? value) => string.IsNullOrWhiteSpace(value) ? "Thông tin" :
        Fields.TryGetValue(value.Trim(), out var label) ? label : HasVietnamese(value) ? value : "Thông tin khác";
    public static string Role(string? value) => string.IsNullOrWhiteSpace(value) ? "Chưa ghi nhận vai trò" :
        Roles.TryGetValue(value.Trim(), out var label) ? label : HasVietnamese(value) ? value : "Vai trò khác";
    public static string RoleList(IEnumerable<string> values) => string.Join(", ", values.Select(Role).Distinct());
    public static string RoleList(string? value) => RoleList((value ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
    public static string Status(string? value) => string.IsNullOrWhiteSpace(value) ? "Chưa ghi nhận trạng thái" :
        Labels.TryGetValue(value.Trim(), out var label) ? label : HasVietnamese(value) ? value : "Trạng thái khác";
    public static string Category(string? value) => string.IsNullOrWhiteSpace(value) ? "Chưa ghi nhận danh mục" :
        Labels.TryGetValue(value.Trim(), out var label) ? label : value;
    public static string DocumentRole(string? value) => string.IsNullOrWhiteSpace(value) ? "Chưa ghi nhận loại hồ sơ" :
        Labels.TryGetValue(value.Trim(), out var label) ? label : HasVietnamese(value) ? value : "Loại hồ sơ khác";

    public static string ChangeValue(string? field, string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "Chưa ghi nhận";
        if (field is "PercentComplete" or "ProgressPercentage")
        {
            var raw = value.Trim().TrimEnd('%');
            var culture = raw.Contains(',') ? Vietnamese : CultureInfo.InvariantCulture;
            return decimal.TryParse(raw, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, culture, out var percent)
                ? percent.ToString("0.##", Vietnamese) + "%" : "Tiến độ chưa xác định";
        }
        if (field is "Status" && Enum.TryParse<TaskStatus>(value, out var status) && Enum.IsDefined(status))
            return status.DisplayName();
        if (field is "Priority" && Enum.TryParse<TaskPriority>(value, out var priority) && Enum.IsDefined(priority))
            return priority.DisplayName();
        if (field is "Status" or "ApprovalStatus" or "Priority") return Status(value);
        if (field is "Role" or "RoleCode" or "RoleName" or "ActorRole") return RoleList(value);
        if (field is "IsActive" or "IsArchived" or "IsBlocker" or "RequiresInspection" or "IsCurrent" or "IsConfirmed")
            return bool.TryParse(value, out var boolean) ? boolean ? "Có" : "Không" : "Chưa xác định";
        if (field?.EndsWith("Date", StringComparison.Ordinal) == true &&
            DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var date))
            return date.ToString("dd/MM/yyyy", Vietnamese);
        return value;
    }

    public static string ChangeDetail(string? field, string? before, string? after, string? reason = null)
    {
        var detail = string.IsNullOrWhiteSpace(field) && string.IsNullOrWhiteSpace(before) && string.IsNullOrWhiteSpace(after)
            ? "" : $"{Field(field)}: {ChangeValue(field, before)} → {ChangeValue(field, after)}";
        return string.IsNullOrWhiteSpace(reason) ? string.IsNullOrEmpty(detail) ? "Không có chi tiết bổ sung." : detail
            : string.IsNullOrEmpty(detail) ? reason : $"{detail}. Lý do: {reason}";
    }
}
