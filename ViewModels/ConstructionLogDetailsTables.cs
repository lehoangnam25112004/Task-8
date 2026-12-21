using System.Diagnostics.CodeAnalysis;
using ConstructionProjectManagement.Models;
using Microsoft.AspNetCore.Http;

namespace ConstructionProjectManagement.ViewModels;

public sealed record ConstructionLogEvidenceItem(ConstructionLogAttachment? Attachment, string FileName)
{
    public string Type => Attachment?.ProjectDocumentId is not null ? "document" : "upload";
    public string Extension => Path.GetExtension(FileName).ToLowerInvariant();
    public string Format => Extension switch
    {
        ".jpg" or ".jpeg" or ".png" or ".webp" => "image",
        ".pdf" => "pdf",
        ".xls" or ".xlsx" => "excel",
        ".ppt" or ".pptx" => "powerpoint",
        _ => "other"
    };
}

public sealed class ConstructionLogDetailsTables
{
    public required PagedTableViewModel<ConstructionLogActivity> Activities { get; init; }
    public required PagedTableViewModel<ConstructionLogWorkforce> Workforces { get; init; }
    public required PagedTableViewModel<ConstructionLogEquipment> Equipment { get; init; }
    public required PagedTableViewModel<ConstructionLogMaterial> Materials { get; init; }
    public required PagedTableViewModel<ConstructionLogEvidenceItem> Evidence { get; init; }
    public required IReadOnlyList<ConstructionLogEvidenceItem> AllEvidence { get; init; }
    public required PagedTableViewModel<ConstructionLogHistory> Audit { get; init; }

    public static string AuditActionName(string action) => action switch
    {
        "Created" => "Tạo bản nháp",
        "Updated" => "Cập nhật bản nháp",
        "AttachmentUnlinked" => "Gỡ liên kết minh chứng",
        "Submitted" => "Gửi kiểm tra",
        "RevisionRequested" => "Yêu cầu chỉnh sửa",
        "Confirmed" => "Xác nhận hiện trường",
        "ApprovedLocked" => "Phê duyệt và khóa",
        "Reopened" => "Mở lại",
        _ => Helpers.UiDisplay.Action(action)
    };

    public static bool TryCreate(ConstructionLog log, IQueryCollection query,
        [NotNullWhen(true)] out ConstructionLogDetailsTables? result)
    {
        TableFilter Filter(string name, string label, IEnumerable<TableFilterOption> values, string all)
        {
            var selected = query[name].ToString();
            var options = values.Where(option => !string.IsNullOrEmpty(option.Value))
                .DistinctBy(option => option.Value).OrderBy(option => option.Label).ToList();
            if (selected.Length > 0 && options.All(option => option.Value != selected))
                options.Add(new(selected, selected));
            return new(name, label, selected, [new("", all), .. options]);
        }

        var activityStatus = query["activityStatus"].ToString();
        var activityWbs = query["activityWbs"].ToString();
        var workforceKind = query["workforceKind"].ToString();
        var workforceTeam = query["workforceTeam"].ToString();
        var workforceRole = query["workforceRole"].ToString();
        var equipmentCondition = query["equipmentCondition"].ToString();
        var equipmentCategory = query["equipmentCategory"].ToString();
        var materialUsage = query["materialUsage"].ToString();
        var evidenceType = query["evidenceType"].ToString();
        var evidenceFormat = query["evidenceFormat"].ToString();
        var auditAction = query["auditAction"].ToString();
        var auditActor = query["auditActor"].ToString();
        if (workforceKind is not ("" or "team" or "employee" or "snapshot") ||
            evidenceType is not ("" or "upload" or "document") ||
            evidenceFormat is not ("" or "image" or "pdf" or "excel" or "powerpoint" or "other"))
        {
            result = null;
            return false;
        }

        var evidence = new List<ConstructionLogEvidenceItem>();
        if (!string.IsNullOrWhiteSpace(log.AttachmentStorageName))
            evidence.Add(new(null, log.AttachmentFileName ?? "Minh chứng cũ"));
        evidence.AddRange(log.Attachments.OrderBy(item => item.Id)
            .Select(item => new ConstructionLogEvidenceItem(item, item.FileName)));

        var activityFilters = new[] { Filter("activityStatus", "Trạng thái công việc",
            log.Activities.Select(row => new TableFilterOption(row.ExecutionStatus, row.ExecutionStatus.ExecutionStatusName())),
            "Tất cả trạng thái"),
            Filter("activityWbs", "Hạng mục WBS ghi nhận",
                log.Activities.Where(row => row.WorkItem is not null)
                    .Select(row => new TableFilterOption(row.WorkItem!.Id.ToString(), $"{row.WorkItem.WbsCode} - {row.WorkItem.Name}")),
                "Tất cả hạng mục") };
        var workforceFilters = new[] { Filter("workforceKind", "Loại nhân lực",
            [new("team", "Tổ đội"), new("employee", "Nhân sự"), new("snapshot", "Ghi nhận khác")],
            "Tất cả loại nhân lực"),
            Filter("workforceTeam", "Tổ đội", log.Workforces.Where(row => row.ConstructionTeam is not null)
                .Select(row => new TableFilterOption(row.ConstructionTeam!.Id.ToString(), row.ConstructionTeam.Name)),
                "Tất cả tổ đội"),
            Filter("workforceRole", "Vai trò / Chức danh",
                log.Workforces.Select(row => new TableFilterOption(row.RoleOrTrade, row.RoleOrTrade)),
                "Tất cả chức danh") };
        var equipmentFilters = new[] { Filter("equipmentCondition", "Tình trạng thiết bị",
            log.Equipments.Select(row => new TableFilterOption(row.ConditionStatus, row.ConditionStatus)),
            "Tất cả tình trạng"),
            Filter("equipmentCategory", "Loại thiết bị",
                log.Equipments.Where(row => !string.IsNullOrWhiteSpace(row.Equipment.Category))
                    .Select(row => new TableFilterOption(row.Equipment.Category!, row.Equipment.Category!)),
                "Tất cả loại thiết bị") };
        var materialFilters = new[] { Filter("materialUsage", "Loại ghi nhận vật tư",
            log.Materials.Select(row => new TableFilterOption(row.UsageType, row.UsageType)),
            "Tất cả loại ghi nhận") };
        var evidenceFilters = new[] { Filter("evidenceType", "Loại minh chứng",
            [new("upload", "Tệp tải trực tiếp"), new("document", "Tài liệu liên kết")],
            "Tất cả minh chứng"),
            new TableFilter("evidenceFormat", "Định dạng tệp", evidenceFormat,
            [new("", "Tất cả định dạng"), new("image", "Hình ảnh (JPG, PNG, WEBP)"),
                new("pdf", "PDF (.pdf)"), new("excel", "Excel (.xls, .xlsx)"),
                new("powerpoint", "PowerPoint (.ppt, .pptx)"), new("other", "Word / Khác")]) };
        var auditFilters = new[] { Filter("auditAction", "Thao tác kiểm toán",
            log.Histories.Select(row => new TableFilterOption(row.Action, AuditActionName(row.Action))),
            "Tất cả thao tác"),
            Filter("auditActor", "Người thực hiện",
                log.Histories.Select(row => new TableFilterOption(row.ActorId,
                    string.IsNullOrWhiteSpace(row.ActorNameSnapshot) ? row.ActorId : row.ActorNameSnapshot)),
                "Tất cả người thực hiện") };

        if (!PagedTableViewModel<ConstructionLogActivity>.TryFromQuery(
                log.Activities.Where(row => (activityStatus == "" || row.ExecutionStatus == activityStatus) &&
                    (activityWbs == "" || row.WorkItemId?.ToString() == activityWbs)),
                query, "activity", "log-activities", row => [row.Task?.Title, row.WorkItem?.WbsCode,
                    row.ActivityDescription, row.LocationDetail, row.ActualQuantity?.ToString(), row.Unit,
                    row.ExecutionStatus, row.ExecutionStatus.ExecutionStatusName()], out var activities, activityFilters) ||
            !PagedTableViewModel<ConstructionLogWorkforce>.TryFromQuery(
                log.Workforces.Where(row => (workforceKind == "" ||
                    workforceKind == "team" && row.ConstructionTeamId.HasValue ||
                    workforceKind == "employee" && row.EmployeeId.HasValue ||
                    workforceKind == "snapshot" && !row.ConstructionTeamId.HasValue && !row.EmployeeId.HasValue) &&
                    (workforceTeam == "" || row.ConstructionTeamId?.ToString() == workforceTeam) &&
                    (workforceRole == "" || row.RoleOrTrade == workforceRole)),
                query, "workforce", "log-workforces", row => [row.EmployeeNameSnapshot, row.ConstructionTeam?.Name,
                    row.Employee?.User.FullName, row.RoleOrTrade, row.Headcount.ToString(), row.AbsentCount.ToString(),
                    row.Notes], out var workforces, workforceFilters) ||
            !PagedTableViewModel<ConstructionLogEquipment>.TryFromQuery(
                log.Equipments.Where(row => (equipmentCondition == "" || row.ConditionStatus == equipmentCondition) &&
                    (equipmentCategory == "" || row.Equipment.Category == equipmentCategory)),
                query, "equipment", "log-equipment", row => [row.Equipment.EquipmentCode, row.Equipment.Name,
                    row.OperatingHours.ToString(), row.DowntimeHours.ToString(), row.ConditionStatus, row.StopReason],
                out var equipment, equipmentFilters) ||
            !PagedTableViewModel<ConstructionLogMaterial>.TryFromQuery(
                log.Materials.Where(row => materialUsage == "" || row.UsageType == materialUsage),
                query, "material", "log-materials", row => [row.Material?.MaterialCode, row.Material?.Name,
                    row.MaterialNameSnapshot, row.QuantityUsed.ToString(), row.Unit, row.UsageType, row.Notes],
                out var materials, materialFilters) ||
            !PagedTableViewModel<ConstructionLogEvidenceItem>.TryFromQuery(
                evidence.Where(row => (evidenceType == "" || row.Type == evidenceType) &&
                    (evidenceFormat == "" || row.Format == evidenceFormat)),
                query, "evidence", "log-evidence", row => [row.FileName, row.Attachment?.Caption,
                    row.Attachment?.ContentType], out var evidencePage, evidenceFilters) ||
            !PagedTableViewModel<ConstructionLogHistory>.TryFromQuery(
                log.Histories.Where(row => (auditAction == "" || row.Action == auditAction) &&
                        (auditActor == "" || row.ActorId == auditActor))
                    .OrderByDescending(row => row.OccurredAt).ThenByDescending(row => row.Id),
                query, "audit", "log-audit", row => [row.SummaryVietnamese, row.ActorNameSnapshot,
                    row.Action, AuditActionName(row.Action), row.Reason], out var audit, auditFilters))
        {
            result = null;
            return false;
        }

        result = new()
        {
            Activities = activities, Workforces = workforces, Equipment = equipment, Materials = materials,
            Evidence = evidencePage, AllEvidence = evidence, Audit = audit
        };
        return true;
    }
}
