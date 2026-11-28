using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Models;
using Microsoft.EntityFrameworkCore;
using TaskEntity = ConstructionProjectManagement.Models.Task;
using TaskStatus = ConstructionProjectManagement.Models.TaskStatus;

namespace ConstructionProjectManagement.Services;

public static class InspectionWorkflow
{
    public static async Task<string?> ValidateNewAsync(ApplicationDbContext db, TaskEntity task,
        bool requiresInspection, CancellationToken cancellationToken)
    {
        if (!requiresInspection || task.Status is TaskStatus.Completed or TaskStatus.Cancelled)
            return "Công việc không hợp lệ hoặc không yêu cầu nghiệm thu.";
        return await db.InspectionRequests.AnyAsync(item =>
            item.TaskId == task.Id && item.Result == InspectionResult.Pending, cancellationToken)
            ? "Công việc đã có yêu cầu nghiệm thu đang chờ xử lý." : null;
    }

    public static async Task<InspectionRequest> StageAsync(ApplicationDbContext db, TaskEntity task,
        string userId, CancellationToken cancellationToken)
    {
        var actor = await db.Users.AsNoTracking().SingleAsync(item => item.Id == userId, cancellationToken);
        var request = new InspectionRequest
        {
            ProjectId = task.ProjectId, TaskId = task.Id, RequestedById = userId,
            InspectionCode = $"INS-{Guid.NewGuid():N}",
            History = [new InspectionHistory
            {
                Result = InspectionResult.Pending, ToResult = InspectionResult.Pending,
                ActionType = "Created", Notes = "Tạo yêu cầu kiểm tra.",
                InspectedById = userId, ActorDisplayName = ActorName(actor)
            }]
        };
        db.InspectionRequests.Add(request);
        return request;
    }

    public static string ActorName(ApplicationUser user) =>
        !string.IsNullOrWhiteSpace(user.FullName) ? user.FullName :
        user.UserName ?? user.Email ?? user.Id;
}
