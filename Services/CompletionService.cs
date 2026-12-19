using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.Services.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TaskStatus = ConstructionProjectManagement.Models.TaskStatus;

namespace ConstructionProjectManagement.Services;

public sealed class CompletionService(ApplicationDbContext dbContext, ILogger<CompletionService>? logger = null,
    TimeProvider? clock = null) : ICompletionService
{
    public async Task<IReadOnlyCollection<Models.Task>?> GetOpenTasksAsync(
        string userId, IReadOnlyCollection<string> roles, CancellationToken cancellationToken = default)
    {
        var access = await TaskAccess.LoadAsync(dbContext, userId, roles, cancellationToken);
        if (access is null) return null;
        var projectIds = access.ProjectIds;
        return await dbContext.Tasks.AsNoTracking().Include(task => task.Project)
            .Where(task => projectIds.Contains(task.ProjectId) &&
                task.Status != TaskStatus.Completed && task.Status != TaskStatus.Cancelled)
            .OrderBy(task => task.PlannedEndDate).Take(100).ToListAsync(cancellationToken);
    }

    public async Task<(bool Succeeded, string? Error)> ArchiveProjectAsync(
        int projectId, string userId, string? reason, CancellationToken cancellationToken = default) =>
        await Task12Transaction.RunAsync(dbContext, logger ?? NullLogger<CompletionService>.Instance, async () =>
        {
            var access = await Task12Access.LoadAsync(dbContext, userId, cancellationToken);
            if (access is null || !access.IsManager || !access.CanWrite(projectId))
                return (false, "Không có quyền lưu trữ dự án trong phạm vi hoặc dự án đã đóng.");
            if (reason?.Length > 1000 || access.IsAdmin && !ProjectCostService.HasReason(reason))
                return (false, "Quản trị viên phải ghi lý do ngoại lệ; lý do không quá 1000 ký tự.");
            var project = await dbContext.Projects.SingleAsync(x => x.Id == projectId, cancellationToken);
            var handover = await dbContext.ProjectHandovers.AnyAsync(x => x.ProjectId == projectId &&
                ((x.Status == HandoverStatus.Accepted && x.HandoverType == HandoverType.ClientHandover && x.WorkItemId == null) ||
                 (x.Status == null && x.IsConfirmed)), cancellationToken);
            if (!handover) return (false, "Dự án cần bàn giao khách hàng toàn dự án đã tiếp nhận hoặc bàn giao cũ đã xác nhận.");
            if (await dbContext.Tasks.AnyAsync(x => x.ProjectId == projectId &&
                x.Status != TaskStatus.Completed && x.Status != TaskStatus.Cancelled, cancellationToken))
                return (false, "Dự án còn công việc chưa hoàn thành hoặc hủy.");
            var qualityError = await HandoverGate.OpenQualityAsync(dbContext, projectId, [], true, cancellationToken);
            if (qualityError is not null) return (false, qualityError);
            var now = (clock ?? TimeProvider.System).GetUtcNow().UtcDateTime;
            project.IsArchived = true;
            project.Status = ProjectStatus.Completed;
            project.UpdatedAt = now;
            dbContext.Set<Task12AuditLog>().Add(new Task12AuditLog
            {
                ProjectId = projectId, Action = "ProjectArchived", ActorId = userId,
                ActorNameSnapshot = access.Name, Reason = reason?.Trim(), CreatedAt = now
            });
            return (true, null);
        }, cancellationToken);
}
