using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Models;
using Microsoft.EntityFrameworkCore;

namespace ConstructionProjectManagement.Services;

public sealed class QualityAccess
{
    private readonly TaskAccess scope;
    private QualityAccess(TaskAccess scope) => this.scope = scope;
    internal static QualityAccess ForScope(TaskAccess scope) => new(scope);
    public string UserId => scope.UserId;
    public IReadOnlyCollection<string> Roles => scope.Roles;
    public int[] ProjectIds => scope.ProjectIds;
    public int[] WritableProjectIds => scope.WritableProjectIds;
    public bool IsManager => scope.CanManageQuality;
    public bool IsAdmin => Has("Admin");
    public bool CanViewQuality => Roles.Any(RoleNames.All.Contains);
    public bool CanCreateIncident => IsManager || Has("Materials Staff") || Has("Worker");
    public bool CanCreateRfi => IsManager || Has("Client Representative");
    public bool CanCreateInspection => IsManager;
    public bool CanWrite(int projectId) => WritableProjectIds.Contains(projectId);
    public bool CanManage(int projectId) => IsManager && CanWrite(projectId);
    private bool Has(string role) => Roles.Contains(role, StringComparer.Ordinal);

    public static async Task<QualityAccess?> LoadAsync(ApplicationDbContext db, string userId,
        IReadOnlyCollection<string> roles, CancellationToken cancellationToken = default)
    {
        var access = await TaskAccess.LoadAsync(db, userId, roles, cancellationToken);
        return access is null ? null : new QualityAccess(access);
    }

    public IQueryable<Incident> Incidents(IQueryable<Incident> query)
    {
        var projects = ProjectIds;
        query = query.Where(item => projects.Contains(item.ProjectId));
        if (IsManager) return query;
        var materials = Has("Materials Staff");
        var worker = Has("Worker");
        var client = Has("Client Representative");
        var userId = UserId;
        return query.Where(item =>
            materials && item.Category == IncidentCategory.Materials ||
            worker && (item.ReportedById == userId || item.AssignedToId == userId ||
                item.Task != null && item.Task.ProjectId == item.ProjectId &&
                item.Task.Assignments.Any(assignment => assignment.UserId == userId)) ||
            client && !item.IsInternal);
    }

    public IQueryable<RfiRequest> Rfis(IQueryable<RfiRequest> query)
    {
        var projects = ProjectIds;
        query = query.Where(item => projects.Contains(item.ProjectId));
        return IsManager || Has("Client Representative") ? query :
            Has("Materials Staff") ? query.Where(item => item.IsMaterialsRelated) : query.Where(item => false);
    }

    public IQueryable<InspectionRequest> Inspections(IQueryable<InspectionRequest> query)
    {
        var projects = ProjectIds;
        query = query.Where(item => projects.Contains(item.ProjectId) && item.ProjectId == item.Task.ProjectId);
        if (IsManager || Has("Client Representative")) return query;
        var materials = Has("Materials Staff");
        var worker = Has("Worker");
        var userId = UserId;
        return query.Where(item => materials && item.IsMaterialsRelated ||
            worker && item.Task.Assignments.Any(assignment => assignment.UserId == userId));
    }

    public bool CanResolve(Incident item) => CanWrite(item.ProjectId) &&
        (IsManager || Has("Materials Staff") && item.Category == IncidentCategory.Materials ||
         Has("Worker") && item.AssignedToId == UserId);

    public bool CanRespond(RfiRequest item) => CanWrite(item.ProjectId) && item.Status != RfiStatus.Closed &&
        (IsManager || item.AssignedToId == UserId &&
            (Has("Materials Staff") && item.IsMaterialsRelated || Has("Client Representative")));

    public bool CanCloseRfi(RfiRequest item) => CanWrite(item.ProjectId) &&
        (IsManager || Has("Client Representative") &&
            (item.CreatedById == UserId || item.AssignedToId == UserId ||
             item.Responses.Any(response => response.RespondedById == UserId)));

    public bool CanRecord(InspectionRequest item) => CanManage(item.ProjectId) &&
        item.Result == InspectionResult.Pending && item.RequestedById != UserId;

    public bool CanPrint(InspectionRequest item) => ProjectIds.Contains(item.ProjectId) &&
        (Has("Admin") || Has("Project Director") || Has("Project Manager") || Has("Supervising Engineer") ||
         Has("Client Representative") && item.AssignedAcceptanceToId == UserId);
    public bool CanAccept(InspectionRequest item) => CanWrite(item.ProjectId) && CanPrint(item) &&
        item.RequestedById != UserId && item.Result == InspectionResult.Passed;

    public bool CanAttach(Incident item) => CanWrite(item.ProjectId) && item.Status != IncidentStatus.Closed &&
        (IsManager || CanResolve(item));
    public bool CanAttach(RfiRequest item) => CanWrite(item.ProjectId) && item.Status != RfiStatus.Closed &&
        (IsManager || CanRespond(item) || Has("Client Representative") && item.CreatedById == UserId);
    public bool CanAttach(InspectionRequest item) => CanWrite(item.ProjectId) && !item.AcceptedAt.HasValue &&
        (IsManager || CanAccept(item));
}
