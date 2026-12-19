using System.ComponentModel.DataAnnotations;

namespace ConstructionProjectManagement.Models;

public enum IncidentCategory
{
    [Display(Name = "Khác")] Other = 0,
    [Display(Name = "Kỹ thuật")] Technical = 1,
    [Display(Name = "Chất lượng")] Quality = 2,
    [Display(Name = "An toàn")] Safety = 3,
    [Display(Name = "Suýt xảy ra tai nạn")] NearMiss = 4,
    [Display(Name = "Vật tư / kho")] Materials = 5,
    [Display(Name = "Thiết bị")] Equipment = 6,
    [Display(Name = "Tiến độ")] Schedule = 7,
    [Display(Name = "Môi trường")] Environment = 8
}

public enum IncidentSeverity
{
    [Display(Name = "Thấp")] Low = 0,
    [Display(Name = "Trung bình")] Medium = 1,
    [Display(Name = "Cao")] High = 2,
    [Display(Name = "Nghiêm trọng")] Critical = 3
}

public enum PunchListStatus
{
    [Display(Name = "Đang mở")] Open = 0,
    [Display(Name = "Đang xử lý")] InProgress = 1,
    [Display(Name = "Đã khắc phục")] Resolved = 2,
    [Display(Name = "Đã xác minh")] Verified = 3
}

public enum QualityRecordKind { [Display(Name = "Sự cố")] Incident = 0, [Display(Name = "Yêu cầu làm rõ")] Rfi = 1, [Display(Name = "Kiểm tra")] Inspection = 2 }
public enum IncidentActionType { [Display(Name = "Phân công")] Assign = 0, [Display(Name = "Khắc phục")] Resolve = 1, [Display(Name = "Đóng")] Close = 2, [Display(Name = "Mở lại")] Reopen = 3 }
public enum RfiActionType { [Display(Name = "Phân công")] Assign = 0, [Display(Name = "Làm rõ")] Clarify = 1, [Display(Name = "Đóng")] Close = 2 }
