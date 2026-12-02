using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Helpers;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace ConstructionProjectManagement.Services;

public sealed class DashboardService(ApplicationDbContext dbContext)
{
    public async Task<DashboardViewModel> GetSummaryAsync(
        TaskAccess access,
        CancellationToken cancellationToken = default)
    {
        var accessibleIds = access.ProjectIds;
        var projects = dbContext.Projects.Where(project => !project.IsArchived && accessibleIds.Contains(project.Id));

        var projectIds = await projects.Select(project => project.Id)
            .ToListAsync(cancellationToken);
        var tasks = dbContext.Tasks.Where(task => projectIds.Contains(task.ProjectId));
        var workerOnly = access.Roles.Contains(RoleNames.Worker) &&
            !access.Roles.Any(role => role != RoleNames.Worker && RoleNames.All.Contains(role));
        if (workerOnly)
            tasks = tasks.Where(task => task.Assignments.Any(assignment => assignment.UserId == access.UserId));
        var client = access.Roles.Contains(RoleNames.ClientRepresentative);
        var admin = access.Roles.Contains(RoleNames.Admin) && !client;
        var canSeeMoney = !client && (admin || access.Roles.Contains(RoleNames.ProjectDirector) ||
            access.Roles.Contains(RoleNames.ProjectManager));
        IReadOnlyCollection<DashboardCurrencyTotal>? totals = null;
        if (canSeeMoney)
        {
            var expenses = await dbContext.ProjectExpenses.AsNoTracking().Where(expense =>
                projectIds.Contains(expense.ProjectId) && !expense.IsDeleted && expense.Status != ExpenseStatus.Rejected)
                .ToListAsync(cancellationToken);
            totals = expenses.GroupBy(expense => expense.CurrencyCode)
                .Select(group => new DashboardCurrencyTotal(group.Key, group.Sum(Task12Rules.SignedAmount)))
                .OrderBy(item => item.CurrencyCode).ToArray();
        }
        var quality = QualityAccess.ForScope(access);
        var incidents = quality.Incidents(dbContext.Incidents).Where(item => projectIds.Contains(item.ProjectId));
        var rfis = quality.Rfis(dbContext.RfiRequests).Where(item => projectIds.Contains(item.ProjectId));
        var now = DateTime.UtcNow;
        return new DashboardViewModel
        {
            ActiveUserCount = admin
                ? await dbContext.Users.CountAsync(user => user.IsActive, cancellationToken)
                : await dbContext.Users.CountAsync(user => user.IsActive &&
                    (dbContext.ProjectMembers.Any(member => projectIds.Contains(member.ProjectId) &&
                        member.UserId == user.Id && member.IsActive) ||
                     dbContext.Projects.Any(project => projectIds.Contains(project.Id) && project.ProjectManagerId == user.Id)),
                    cancellationToken),
            ProjectCount = projectIds.Count,
            ActiveProjectCount = await projects.CountAsync(
                project => project.Status == ConstructionProjectManagement.Models.ProjectStatus.InProgress, cancellationToken),
            CompletedProjectCount = await dbContext.Projects.CountAsync(
                project =>                 projectIds.Contains(project.Id) && project.Status == ConstructionProjectManagement.Models.ProjectStatus.Completed,
                cancellationToken),
            OpenTaskCount = await tasks.CountAsync(
                task => task.Status != ConstructionProjectManagement.Models.TaskStatus.Completed &&
                        task.Status != ConstructionProjectManagement.Models.TaskStatus.Cancelled, cancellationToken),
            OverdueTaskCount = await tasks.CountAsync(
                task => task.PlannedEndDate < now &&
                        task.Status != ConstructionProjectManagement.Models.TaskStatus.Completed &&
                        task.Status != ConstructionProjectManagement.Models.TaskStatus.Cancelled, cancellationToken),
            PendingMaterialRequestCount = await dbContext.MaterialRequests.CountAsync(
                request => projectIds.Contains(request.ProjectId) &&
                           (!workerOnly || request.TaskId.HasValue && tasks.Any(task => task.Id == request.TaskId)) &&
                           request.Status == ConstructionProjectManagement.Models.MaterialRequestStatus.Pending, cancellationToken),
            PendingInspectionCount = await quality.Inspections(dbContext.InspectionRequests).CountAsync(
                inspection => projectIds.Contains(inspection.ProjectId) &&
                              inspection.Result == ConstructionProjectManagement.Models.InspectionResult.Pending, cancellationToken),
            OpenIncidentCount = await incidents.CountAsync(item =>
                item.Status != ConstructionProjectManagement.Models.IncidentStatus.Resolved &&
                item.Status != ConstructionProjectManagement.Models.IncidentStatus.Closed, cancellationToken),
            OpenRfiCount = await rfis.CountAsync(item => item.Status != ConstructionProjectManagement.Models.RfiStatus.Closed, cancellationToken),
            OverdueQualityCount = await incidents.CountAsync(item => item.DueAt < now &&
                item.Status != ConstructionProjectManagement.Models.IncidentStatus.Resolved &&
                item.Status != ConstructionProjectManagement.Models.IncidentStatus.Closed, cancellationToken) +
                await rfis.CountAsync(item => item.DueAt < now && item.Status != ConstructionProjectManagement.Models.RfiStatus.Closed, cancellationToken),
            RecordedExpenseByCurrency = totals
        };
    }
}
