using System.Security.Claims;
using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace ConstructionProjectManagement.Services;

public sealed class ConstructionLogAccessService(ApplicationDbContext dbContext) : IConstructionLogAccessService
{
    public async Task<IReadOnlySet<int>> GetAccessibleProjectIdsAsync(
        ClaimsPrincipal user, CancellationToken cancellationToken = default)
    {
        var actor = await LoadActorAsync(user, cancellationToken);
        return actor?.ProjectIds ?? new HashSet<int>();
    }

    public async Task<IReadOnlySet<string>> GetRolesAsync(
        ClaimsPrincipal user, CancellationToken cancellationToken = default)
    {
        var actor = await LoadActorAsync(user, cancellationToken);
        return actor?.Roles ?? new HashSet<string>();
    }

    public async Task<bool> IsActiveUserAsync(
        ClaimsPrincipal user, CancellationToken cancellationToken = default) =>
        await LoadActorAsync(user, cancellationToken) is not null;

    public async Task<bool> CanViewLogAsync(
        ClaimsPrincipal user, ConstructionLog log, CancellationToken cancellationToken = default)
    {
        var actor = await LoadActorAsync(user, cancellationToken);
        if (actor is null || !actor.ProjectIds.Contains(log.ProjectId))
            return false;

        if (actor.Roles.Contains(RoleNames.ClientRepresentative) &&
            log.Status is not (ConstructionLogStatus.Submitted or ConstructionLogStatus.Confirmed or ConstructionLogStatus.Locked))
            return false;

        if (actor.Roles.Contains(RoleNames.Worker) &&
            !actor.Roles.Overlaps([RoleNames.Admin, RoleNames.ProjectDirector, RoleNames.ProjectManager,
                RoleNames.SiteManager, RoleNames.SupervisingEngineer, RoleNames.MaterialsStaff]))
            return await IsWorkerAssociatedAsync(actor.UserId, log, cancellationToken);

        return true;
    }

    public async Task<bool> CanCreateLogAsync(
        ClaimsPrincipal user, int projectId, CancellationToken cancellationToken = default)
    {
        var actor = await LoadActorAsync(user, cancellationToken);
        if (actor is null || actor.Roles.Contains(RoleNames.ClientRepresentative) ||
            !actor.ProjectIds.Contains(projectId) || !await IsProjectWritableAsync(projectId, cancellationToken))
            return false;

        return actor.Roles.Overlaps([RoleNames.ProjectManager, RoleNames.SiteManager,
            RoleNames.SupervisingEngineer, RoleNames.Worker]);
    }

    public async Task<bool> CanEditLogAsync(
        ClaimsPrincipal user, ConstructionLog log, CancellationToken cancellationToken = default)
    {
        var actor = await LoadActorAsync(user, cancellationToken);
        if (actor is null || actor.Roles.Contains(RoleNames.ClientRepresentative) ||
            !actor.ProjectIds.Contains(log.ProjectId) ||
            log.Status is not (ConstructionLogStatus.Draft or ConstructionLogStatus.RevisionRequired) ||
            !await IsProjectWritableAsync(log.ProjectId, cancellationToken))
            return false;

        if (actor.Roles.Overlaps([RoleNames.ProjectManager, RoleNames.SiteManager, RoleNames.SupervisingEngineer,
                RoleNames.MaterialsStaff]))
            return true;

        return actor.Roles.Contains(RoleNames.Worker) &&
            await IsWorkerAssociatedAsync(actor.UserId, log, cancellationToken) &&
            log.CreatedById == actor.UserId;
    }

    public async Task<bool> CanSubmitLogAsync(
        ClaimsPrincipal user, ConstructionLog log, CancellationToken cancellationToken = default)
    {
        var actor = await LoadActorAsync(user, cancellationToken);
        return actor is not null &&
            !actor.Roles.Contains(RoleNames.ClientRepresentative) &&
            actor.ProjectIds.Contains(log.ProjectId) &&
            actor.Roles.Overlaps([RoleNames.ProjectManager, RoleNames.SiteManager, RoleNames.SupervisingEngineer]) &&
            log.Status is ConstructionLogStatus.Draft or ConstructionLogStatus.RevisionRequired &&
            await IsProjectWritableAsync(log.ProjectId, cancellationToken);
    }

    public async Task<bool> CanReviewOrConfirmAsync(
        ClaimsPrincipal user, ConstructionLog log, CancellationToken cancellationToken = default)
    {
        var actor = await LoadActorAsync(user, cancellationToken);
        if (actor is null || !actor.ProjectIds.Contains(log.ProjectId) ||
            !await IsProjectWritableAsync(log.ProjectId, cancellationToken))
            return false;

        if (actor.Roles.Contains(RoleNames.ClientRepresentative))
            return log.Status == ConstructionLogStatus.Submitted;

        return actor.Roles.Overlaps([RoleNames.ProjectDirector, RoleNames.ProjectManager,
            RoleNames.SupervisingEngineer]) && log.Status == ConstructionLogStatus.Submitted;
    }

    public async Task<bool> CanApproveAndLockAsync(
        ClaimsPrincipal user, ConstructionLog log, CancellationToken cancellationToken = default)
    {
        var actor = await LoadActorAsync(user, cancellationToken);
        return actor is not null &&
            !actor.Roles.Contains(RoleNames.ClientRepresentative) &&
            actor.ProjectIds.Contains(log.ProjectId) &&
            actor.Roles.Overlaps([RoleNames.ProjectDirector, RoleNames.ProjectManager]) &&
            log.Status == ConstructionLogStatus.Confirmed &&
            await IsProjectWritableAsync(log.ProjectId, cancellationToken);
    }

    public async Task<bool> CanReopenAsync(
        ClaimsPrincipal user, ConstructionLog log, CancellationToken cancellationToken = default)
    {
        var actor = await LoadActorAsync(user, cancellationToken);
        return actor is not null &&
            !actor.Roles.Contains(RoleNames.ClientRepresentative) &&
            actor.ProjectIds.Contains(log.ProjectId) &&
            actor.Roles.Overlaps([RoleNames.Admin, RoleNames.ProjectDirector, RoleNames.ProjectManager]) &&
            log.Status == ConstructionLogStatus.Locked &&
            await IsProjectWritableAsync(log.ProjectId, cancellationToken);
    }

    private async Task<ActorContext?> LoadActorAsync(
        ClaimsPrincipal principal, CancellationToken cancellationToken)
    {
        var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
            return null;

        var user = await dbContext.Users.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == userId && item.IsActive, cancellationToken);
        if (user is null)
            return null;

        var roles = await dbContext.UserRoles
            .Join(dbContext.Roles, userRole => userRole.RoleId, role => role.Id,
                (userRole, role) => new { userRole.UserId, role.Name })
            .Where(item => item.UserId == userId && item.Name != null)
            .Select(item => item.Name!)
            .ToHashSetAsync(cancellationToken);
        if (!roles.Overlaps(RoleNames.All))
            return null;

        IQueryable<Project> projects = dbContext.Projects.AsNoTracking();
        if (roles.Contains(RoleNames.ClientRepresentative))
        {
            if (string.IsNullOrWhiteSpace(user.OrganizationName))
                return new ActorContext(userId, roles, new HashSet<int>());

            var accessible = await projects
                .Where(project => project.Members.Any(member =>
                    member.UserId == userId && member.IsActive) &&
                    project.ClientName != null &&
                    project.ClientName.Trim().ToLower() == user.OrganizationName.Trim().ToLower())
                .Select(project => project.Id)
                .ToHashSetAsync(cancellationToken);
            return new ActorContext(userId, roles, accessible);
        }

        var global = roles.Overlaps([RoleNames.Admin, RoleNames.ProjectDirector]);
        var ids = global
            ? await projects.Select(project => project.Id).ToHashSetAsync(cancellationToken)
            : await projects.Where(project => project.Members.Any(member =>
                    member.UserId == userId && member.IsActive))
                .Select(project => project.Id).ToHashSetAsync(cancellationToken);
        return new ActorContext(userId, roles, ids);
    }

    private async Task<bool> IsWorkerAssociatedAsync(
        string userId, ConstructionLog log, CancellationToken cancellationToken)
    {
        if (log.CreatedById == userId)
            return true;

        var employeeIds = dbContext.Employees.AsNoTracking()
            .Where(employee => employee.UserId == userId && employee.IsActive)
            .Select(employee => employee.Id);
        return await dbContext.ConstructionLogWorkforces.AsNoTracking()
            .AnyAsync(row => row.ConstructionLogId == log.Id &&
                ((row.EmployeeId.HasValue && employeeIds.Contains(row.EmployeeId.Value)) ||
                 (row.ConstructionTeamId.HasValue && dbContext.TeamMembers.Any(member =>
                     member.TeamId == row.ConstructionTeamId.Value && member.IsActive && !member.LeftAt.HasValue &&
                     employeeIds.Contains(member.EmployeeId)))),
                cancellationToken);
    }

    private Task<bool> IsProjectWritableAsync(int projectId, CancellationToken cancellationToken) =>
        dbContext.Projects.AsNoTracking().AnyAsync(project =>
            project.Id == projectId && !project.IsArchived &&
            project.Status != ProjectStatus.Completed && project.Status != ProjectStatus.Cancelled,
            cancellationToken);

    private sealed record ActorContext(string UserId, IReadOnlySet<string> Roles, IReadOnlySet<int> ProjectIds);
}
