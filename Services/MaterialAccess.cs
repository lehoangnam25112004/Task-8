using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Models;
using Microsoft.EntityFrameworkCore;

namespace ConstructionProjectManagement.Services;

public sealed class MaterialAccess
{
    private readonly HashSet<string> roles;
    private readonly Dictionary<int, Project> projects;
    private MaterialAccess(string userId, HashSet<string> roles, IEnumerable<Project> projects)
    {
        UserId = userId;
        this.roles = roles;
        this.projects = projects.ToDictionary(project => project.Id);
    }

    public string UserId { get; }
    public bool IsGlobal => roles.Overlaps(["Admin", "Project Director"]);
    public bool CanManageCatalog => IsGlobal || roles.Contains("Materials Staff");
    public bool CanAdjustStock => CanManageCatalog && WritableProjectIds.Length > 0;
    private bool HasRequestRole => IsGlobal || roles.Overlaps(
        ["Project Manager", "Site Manager", "Supervising Engineer", "Materials Staff"]);
    public bool CanReadCatalog => CanManageCatalog || projects.Count > 0 &&
        roles.Overlaps(["Project Manager", "Site Manager", "Supervising Engineer", "Worker"]);
    public bool CanSeeStock => CanManageCatalog || projects.Count > 0 &&
        roles.Overlaps(["Project Manager", "Site Manager", "Supervising Engineer"]);
    public bool CanReadRequests => HasRequestRole && (IsGlobal || projects.Count > 0);
    public bool CanCreateRequests => HasRequestRole && WritableProjectIds.Length > 0;
    public bool CanReadHistory => IsGlobal || projects.Count > 0 &&
        roles.Overlaps(["Project Manager", "Site Manager", "Materials Staff"]);
    public int[] ProjectIds => projects.Keys.ToArray();
    public int[] WritableProjectIds => projects.Values.Where(TaskAccess.IsWritable).Select(project => project.Id).ToArray();
    public bool CanViewProject(int id) => projects.ContainsKey(id);
    public bool CanWriteProject(int id) => projects.TryGetValue(id, out var project) && TaskAccess.IsWritable(project);
    public bool CanEdit(MaterialRequest request) =>
        request.Status == MaterialRequestStatus.Pending && CanWriteProject(request.ProjectId) &&
        HasRequestRole && (IsGlobal || request.RequestedById == UserId);
    public bool CanReview(MaterialRequest request) =>
        request.Status == MaterialRequestStatus.Pending && request.RequestedById != UserId &&
        CanWriteProject(request.ProjectId) &&
        (IsGlobal || roles.Contains("Materials Staff") ||
         roles.Contains("Project Manager") && projects[request.ProjectId].ProjectManagerId == UserId);
    public bool CanIssue(MaterialRequest request) =>
        request.Status == MaterialRequestStatus.Approved && CanWriteProject(request.ProjectId) &&
        (IsGlobal || roles.Contains("Materials Staff"));
    public bool HasReviewRole(int projectId) => CanViewProject(projectId) &&
        (IsGlobal || roles.Contains("Materials Staff") ||
         roles.Contains("Project Manager") && projects[projectId].ProjectManagerId == UserId);
    public bool HasIssueRole => IsGlobal || roles.Contains("Materials Staff");
    public bool CanReviewAnyProject => IsGlobal || roles.Overlaps(["Project Manager", "Materials Staff"]);

    public static async Task<MaterialAccess> LoadAsync(ApplicationDbContext db, string actorUserId,
        CancellationToken ct = default)
    {
        var actor = await HrActor.LoadAsync(db, actorUserId, ct);
        if (actor is null || !actor.Roles.Overlaps(RoleNames.All.Where(role => role != "Client Representative")))
            throw new UnauthorizedAccessException("Bạn không có quyền truy cập chức năng vật tư.");
        var query = db.Projects.AsNoTracking().AsQueryable();
        if (!actor.Roles.Overlaps(["Admin", "Project Director"]))
            query = query.Where(project =>
                actor.Roles.Contains("Project Manager") && project.ProjectManagerId == actorUserId ||
                project.Members.Any(member => member.UserId == actorUserId && member.IsActive));
        return new MaterialAccess(actorUserId, actor.Roles, await query.ToListAsync(ct));
    }

    public static void Require(bool allowed)
    {
        if (!allowed) throw new UnauthorizedAccessException("Bạn không có quyền thực hiện thao tác hoặc truy cập dự án này.");
    }
}
