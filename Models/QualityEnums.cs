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

public enum QualityRecordKind { Incident = 0, Rfi = 1, Inspection = 2 }
public enum IncidentActionType { Assign = 0, Resolve = 1, Close = 2, Reopen = 3 }
public enum RfiActionType { Assign = 0, Clarify = 1, Close = 2 }
