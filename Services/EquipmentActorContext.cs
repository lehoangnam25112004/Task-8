using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Models;
using Microsoft.EntityFrameworkCore;

namespace ConstructionProjectManagement.Services;

public sealed record EquipmentActorContext(
    string UserId,
    IReadOnlySet<string> Roles,
    bool HasGlobalScope,
    IReadOnlySet<int> AccessibleProjectIds)
{
    public static async Task<EquipmentActorContext?> LoadAsync(
        ApplicationDbContext db, string userId, CancellationToken cancellationToken = default)
    {
        var actor = await HrActor.LoadAsync(db, userId, cancellationToken);
        if (actor is null || !actor.Roles.Overlaps(RoleNames.All))
            return null;

        var isClient = actor.Roles.Contains("Client Representative");
        var global = !isClient && actor.Roles.Overlaps(["Admin", "Project Director"]);
        var projects = db.Projects.AsNoTracking().AsQueryable();
        if (isClient)
        {
            var user = await db.Users.AsNoTracking().SingleAsync(item => item.Id == userId, cancellationToken);
            if (string.IsNullOrWhiteSpace(user.OrganizationName))
                projects = projects.Where(_ => false);
            else
            {
                var memberProjects = await projects
                    .Where(project => project.Members.Any(member => member.UserId == userId && member.IsActive))
                    .Select(project => new { project.Id, project.ClientName })
                    .ToListAsync(cancellationToken);
                var ids = memberProjects.Where(project =>
                    !string.IsNullOrWhiteSpace(project.ClientName) &&
                    string.Equals(project.ClientName.Trim(), user.OrganizationName.Trim(), StringComparison.OrdinalIgnoreCase))
                    .Select(project => project.Id).ToHashSet();
                return new EquipmentActorContext(userId, actor.Roles, false, ids);
            }
        }
        else if (!global)
        {
            projects = projects.Where(project => project.ProjectManagerId == userId ||
                project.Members.Any(member => member.UserId == userId && member.IsActive));
        }
        var projectIds = (await projects.Select(project => project.Id).ToListAsync(cancellationToken)).ToHashSet();
        return new EquipmentActorContext(userId, actor.Roles, global, projectIds);
    }

    public bool HasRole(params string[] roles) => roles.Any(Roles.Contains);

    public bool CanViewProject(int projectId) => HasGlobalScope || AccessibleProjectIds.Contains(projectId);
}
