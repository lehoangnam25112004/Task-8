using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Models;
using Microsoft.EntityFrameworkCore;
using TaskEntity = ConstructionProjectManagement.Models.Task;
using TaskStatus = ConstructionProjectManagement.Models.TaskStatus;

namespace ConstructionProjectManagement.Services;

internal sealed record HandoverScope(int[] WorkItemIds, TaskEntity[] Tasks);

internal sealed class HandoverGate(ApplicationDbContext db, ProjectCostService costs)
{
    public async Task<HandoverScope> ResolveAsync(int projectId, int? workItemId, CancellationToken ct)
    {
        var workItems = await db.WorkItems.AsNoTracking().Where(x => x.ProjectId == projectId)
            .Select(x => new { x.Id, x.ParentWorkItemId }).ToListAsync(ct);
        var workIds = workItemId.HasValue ? new HashSet<int> { workItemId.Value } : workItems.Select(x => x.Id).ToHashSet();
        while (workItems.Where(x => x.ParentWorkItemId.HasValue && workIds.Contains(x.ParentWorkItemId.Value))
                   .Count(x => workIds.Add(x.Id)) > 0) { }
        var tasks = await db.Tasks.AsNoTracking().Where(x => x.ProjectId == projectId).ToArrayAsync(ct);
        var taskIds = tasks.Where(x => !workItemId.HasValue || x.WorkItemId.HasValue && workIds.Contains(x.WorkItemId.Value))
            .Select(x => x.Id).ToHashSet();
        while (tasks.Where(x => x.ParentTaskId.HasValue && taskIds.Contains(x.ParentTaskId.Value))
                   .Count(x => taskIds.Add(x.Id)) > 0) { }
        return new HandoverScope(workIds.ToArray(), tasks.Where(x => taskIds.Contains(x.Id)).ToArray());
    }

    public async Task<string?> DuplicateAsync(ProjectHandover item, HandoverScope scope, CancellationToken ct)
    {
        var accepted = await db.ProjectHandovers.AsNoTracking().Where(x =>
            x.ProjectId == item.ProjectId && x.HandoverType == item.HandoverType &&
            x.Status == HandoverStatus.Accepted && x.Id != item.Id).ToListAsync(ct);
        foreach (var previous in accepted)
        {
            if (item.SupplementOfHandoverId.HasValue &&
                (previous.Id == item.SupplementOfHandoverId || previous.SupplementOfHandoverId == item.SupplementOfHandoverId))
                continue;
            if (!item.WorkItemId.HasValue || !previous.WorkItemId.HasValue)
                return "Phạm vi đã có bàn giao cùng loại được tiếp nhận; hãy lập biên bản bổ sung.";
            var oldScope = await ResolveAsync(previous.ProjectId, previous.WorkItemId, ct);
            if (scope.WorkItemIds.Intersect(oldScope.WorkItemIds).Any() ||
                scope.Tasks.Select(x => x.Id).Intersect(oldScope.Tasks.Select(x => x.Id)).Any())
                return "Phạm vi hạng mục/công việc trùng bàn giao cùng loại đã tiếp nhận.";
        }
        return null;
    }

    public static async Task<string?> OpenQualityAsync(ApplicationDbContext db, int projectId, int[] taskIds, bool wholeProject, CancellationToken ct)
    {
        var incidentIds = db.Incidents.Where(x => x.ProjectId == projectId &&
            (wholeProject || x.TaskId == null || taskIds.Contains(x.TaskId.Value))).Select(x => x.Id);
        if (await db.Incidents.AnyAsync(x => incidentIds.Contains(x.Id) &&
            x.Status != IncidentStatus.Resolved && x.Status != IncidentStatus.Closed, ct))
            return "Phạm vi còn sự cố chưa xử lý xong.";
        if (await db.RfiRequests.AnyAsync(x => x.ProjectId == projectId && x.Status != RfiStatus.Closed &&
            (wholeProject || x.TaskId == null && !x.TaskLinks.Any() ||
             x.TaskId.HasValue && taskIds.Contains(x.TaskId.Value) || x.TaskLinks.Any(link => taskIds.Contains(link.TaskId))), ct))
            return "Phạm vi còn RFI chưa đóng.";
        var inspectionIds = db.InspectionRequests.Where(x => x.ProjectId == projectId &&
            (wholeProject || taskIds.Contains(x.TaskId))).Select(x => x.Id);
        if (await db.InspectionRequests.AnyAsync(x => inspectionIds.Contains(x.Id) && x.Result == InspectionResult.Pending, ct))
            return "Phạm vi còn kiểm tra chờ xử lý, kể cả lần kiểm tra lịch sử.";
        if (await db.PunchListItems.AnyAsync(x => x.Status != PunchListStatus.Verified &&
            (x.IncidentId.HasValue && incidentIds.Contains(x.IncidentId.Value) ||
             x.InspectionRequestId.HasValue && inspectionIds.Contains(x.InspectionRequestId.Value)), ct))
            return "Phạm vi còn tồn tại khắc phục chưa được xác minh.";
        return null;
    }

    public async Task<string?> ValidateAsync(ProjectHandover item, Task12Access receiver, CancellationToken ct)
    {
        var scope = await ResolveAsync(item.ProjectId, item.WorkItemId, ct);
        var duplicate = await DuplicateAsync(item, scope, ct);
        if (duplicate is not null) return duplicate;
        if (scope.Tasks.Any(x => x.Status is not (TaskStatus.Completed or TaskStatus.Cancelled)))
            return "Tất cả công việc trong phạm vi phải hoàn thành hoặc đã hủy.";
        var qualityError = await OpenQualityAsync(db, item.ProjectId, scope.Tasks.Select(x => x.Id).ToArray(), !item.WorkItemId.HasValue, ct);
        if (qualityError is not null) return qualityError;
        var approvedLinks = new List<HandoverDocumentLink>();
        foreach (var link in item.Documents)
        {
            var version = await costs.VisibleVersionAsync(link.DocumentVersionId, item.ProjectId, receiver, ct);
            if (version is null || version.DocumentId != link.ProjectDocumentId)
                return "Hồ sơ phải còn được phê duyệt, cùng dự án và bên nhận có quyền xem tại thời điểm tiếp nhận.";
            approvedLinks.Add(link);
        }
        if (!scope.Tasks.Any(x => x.Status == TaskStatus.Completed) &&
            !approvedLinks.Any(x => x.DocumentRole == "ScopeCancellationMinute"))
            return "Phạm vi không có sản phẩm hoàn thành phải có biên bản hủy phạm vi đã phê duyệt.";
        if (item.Checklist.Count == 0 || item.Checklist.Any(x => x.IsMandatory &&
            (x.CheckStatus == ChecklistCheckStatus.Pending || !ProjectCostService.HasReason(x.EvidenceNote))))
            return "Chưa hoàn tất danh sách kiểm tra bắt buộc hoặc thiếu minh chứng/lý do không áp dụng.";
        foreach (var check in item.Checklist.Where(x => x.IsMandatory && x.CheckStatus == ChecklistCheckStatus.Passed &&
                     !string.IsNullOrWhiteSpace(x.RequiredDocumentRole)))
            if (!approvedLinks.Any(x => x.DocumentRole == check.RequiredDocumentRole))
                return $"Thiếu tài liệu đã phê duyệt cho mục kiểm tra: {check.ItemTitle}.";
        foreach (var task in scope.Tasks.Where(x => x.RequiresInspection && x.Status != TaskStatus.Cancelled))
        {
            var latest = await db.InspectionRequests.AsNoTracking().Where(x => x.TaskId == task.Id && x.ProjectId == item.ProjectId)
                .OrderByDescending(x => x.RequestedAt).ThenByDescending(x => x.Id).FirstOrDefaultAsync(ct);
            if (latest is null || latest.Result != InspectionResult.Passed || !latest.AcceptedAt.HasValue ||
                latest.AcceptedById == null || !latest.AcceptanceDocumentVersionId.HasValue)
                return "Công việc cần kiểm tra chưa có kết quả đạt ở lần kiểm tra mới nhất và nghiệm thu chính thức.";
            var version = await costs.VisibleVersionAsync(latest.AcceptanceDocumentVersionId.Value, item.ProjectId, receiver, ct);
            if (version is null) return "Biên bản nghiệm thu không còn được phê duyệt hoặc bên nhận không có quyền xem.";
        }
        return null;
    }
}
