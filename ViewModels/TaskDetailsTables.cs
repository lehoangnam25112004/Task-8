using System.Diagnostics.CodeAnalysis;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.Helpers;
using Microsoft.AspNetCore.Http;
using TaskStatus = ConstructionProjectManagement.Models.TaskStatus;

namespace ConstructionProjectManagement.ViewModels;

public sealed class TaskDetailsTables
{
    public required PagedTableViewModel<TaskDependency> Dependencies { get; init; }
    public required PagedTableViewModel<TaskProgressHistory> History { get; init; }
    public required PagedTableViewModel<TaskAuditLog> Audit { get; init; }
    public required PagedTableViewModel<TaskComment> Comments { get; init; }

    public static bool TryCreate(TaskDetailsViewModel model, IQueryCollection query,
        [NotNullWhen(true)] out TaskDetailsTables? result)
    {
        TableFilter Filter(string name, string label, IEnumerable<TableFilterOption> options, string all) =>
            new(name, label, query[name].ToString(), [new("", all), .. options]);
        static IEnumerable<TableFilterOption> People(IEnumerable<ApplicationUser> users) =>
            users.DistinctBy(user => user.Id).OrderBy(user => user.FullName)
                .Select(user => new TableFilterOption(user.Id, user.FullName ?? user.UserName ?? user.Id));
        var statuses = Enum.GetValues<TaskStatus>().Select(value => new TableFilterOption(value.ToString(), value.DisplayName())).ToArray();
        var priorities = Enum.GetValues<TaskPriority>().Select(value => new TableFilterOption(value.ToString(), value.DisplayName())).ToArray();
        var dependencyStatus = query["dependencyStatus"].ToString();
        var dependencyPriority = query["dependencyPriority"].ToString();
        var historyStatus = query["historyStatus"].ToString();
        var historyUser = query["historyUser"].ToString();
        var auditAction = query["auditAction"].ToString();
        var auditUser = query["auditUser"].ToString();
        var commentBlocker = query["commentBlocker"].ToString();
        var commentUser = query["commentUser"].ToString();
        if ((!string.IsNullOrEmpty(dependencyStatus) && !statuses.Any(option => option.Value == dependencyStatus)) ||
            (!string.IsNullOrEmpty(dependencyPriority) && !priorities.Any(option => option.Value == dependencyPriority)) ||
            (!string.IsNullOrEmpty(historyStatus) && !statuses.Any(option => option.Value == historyStatus)) ||
            (commentBlocker is not ("" or "blocker" or "normal")))
        {
            result = null;
            return false;
        }

        var dependencyFilters = new[] {
            Filter("dependencyStatus", "Trạng thái tiền nhiệm", statuses, "Tất cả trạng thái"),
            Filter("dependencyPriority", "Ưu tiên tiền nhiệm", priorities, "Tất cả ưu tiên") };
        var historyFilters = new[] {
            Filter("historyStatus", "Trạng thái tiến độ", statuses, "Tất cả trạng thái"),
            Filter("historyUser", "Người cập nhật", People(model.History.Select(item => item.UpdatedBy)), "Tất cả người cập nhật") };
        var auditFilters = new[] {
            Filter("auditAction", "Thao tác", model.Audit.Select(item => item.Action).Distinct().OrderBy(item => item)
                .Select(item => new TableFilterOption(item, UiDisplay.Action(item))), "Tất cả thao tác"),
            Filter("auditUser", "Người thay đổi", People(model.Audit.Select(item => item.PerformedBy)), "Tất cả người thực hiện") };
        var commentFilters = new[] {
            Filter("commentBlocker", "Tình trạng vướng mắc", [new("blocker", "Đang vướng mắc"), new("normal", "Không vướng mắc")], "Tất cả trao đổi"),
            Filter("commentUser", "Người bình luận", People(model.Comments.Select(item => item.Author)), "Tất cả người bình luận") };

        if (!PagedTableViewModel<TaskDependency>.TryFromQuery(model.Dependencies.Where(item =>
                (dependencyStatus == "" || item.PredecessorTask.Status.ToString() == dependencyStatus) &&
                (dependencyPriority == "" || item.PredecessorTask.Priority.ToString() == dependencyPriority)),
                query, "dependency", "task-dependencies", item => [item.PredecessorTask.Title, item.PredecessorTask.Status.DisplayName(),
                    item.PredecessorTask.Priority.DisplayName()], out var dependencies, dependencyFilters) ||
            !PagedTableViewModel<TaskProgressHistory>.TryFromQuery(model.History.Where(item =>
                (historyStatus == "" || item.NewStatus.ToString() == historyStatus) &&
                (historyUser == "" || item.UpdatedById == historyUser)),
                query, "history", "task-history", item => [item.UpdatedBy.FullName, item.PreviousStatus.DisplayName(),
                    item.NewStatus.DisplayName(), item.Note, item.DelayReason], out var history, historyFilters) ||
            !PagedTableViewModel<TaskAuditLog>.TryFromQuery(model.Audit.Where(item =>
                (auditAction == "" || item.Action == auditAction) && (auditUser == "" || item.PerformedById == auditUser)),
                query, "audit", "task-audit", item => [item.PerformedBy.FullName, item.Action, item.FieldName,
                    item.OldValue, item.NewValue, item.Reason, UiDisplay.Action(item.Action),
                    UiDisplay.ChangeDetail(item.FieldName, item.OldValue, item.NewValue, item.Reason)], out var audit, auditFilters) ||
            !PagedTableViewModel<TaskComment>.TryFromQuery(model.Comments.Where(item =>
                (commentBlocker == "" || item.IsBlocker == (commentBlocker == "blocker")) &&
                (commentUser == "" || item.AuthorId == commentUser)),
                query, "comment", "task-comments", item => [item.Author.FullName, item.Content], out var comments, commentFilters))
        {
            result = null;
            return false;
        }
        result = new() { Dependencies = dependencies, History = history, Audit = audit, Comments = comments };
        return true;
    }
}
