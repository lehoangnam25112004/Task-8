using System.ComponentModel.DataAnnotations;
using System.Text;
using System.Text.Json;
using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Models;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace ConstructionProjectManagement.Services;

public sealed record HrResult<T>(bool Succeeded, bool Forbidden, string? Error, T? Value)
{
    public static HrResult<T> Ok(T value) => new(true, false, null, value);
    public static HrResult<T> Fail(string error) => new(false, false, error, default);
    public static HrResult<T> Denied() => new(false, true, "Bạn không có quyền thực hiện thao tác này.", default);
}

public static class HrText
{
    public static string NormalizeName(string value) =>
        value.Trim().Normalize(NormalizationForm.FormC).ToUpperInvariant();
}

internal sealed record HrActor(string UserId, HashSet<string> Roles)
{
    public bool ManagesHr => Roles.Contains("Admin") || Roles.Contains("Project Director");
    public bool IsManager => Roles.Contains("Project Manager");
    public bool ReadsEmployees => ManagesHr || IsManager;
    public bool ReadsTeams => ManagesHr || IsManager || Roles.Overlaps(
        ["Site Manager", "Supervising Engineer", "Worker"]);

    public static async Task<HrActor?> LoadAsync(
        ApplicationDbContext db, string userId, CancellationToken ct)
    {
        if (!await db.Users.AnyAsync(user => user.Id == userId && user.IsActive, ct))
            return null;
        var roles = await (from membership in db.UserRoles
                           join role in db.Roles on membership.RoleId equals role.Id
                           where membership.UserId == userId && role.Name != null
                           select role.Name!).ToListAsync(ct);
        return new HrActor(userId, roles.ToHashSet(StringComparer.Ordinal));
    }

    public IQueryable<ConstructionTeam> VisibleTeams(ApplicationDbContext db)
    {
        var query = db.ConstructionTeams.AsQueryable();
        if (ManagesHr) return query;
        if (IsManager)
            return query.Where(team => team.ProjectId == null || team.Project!.ProjectManagerId == UserId);
        if (Roles.Overlaps(["Site Manager", "Supervising Engineer"]))
            return query.Where(team => team.ProjectId != null &&
                db.ProjectMembers.Any(member => member.ProjectId == team.ProjectId &&
                    member.UserId == UserId && member.IsActive));
        if (Roles.Contains("Worker"))
            return query.Where(team => team.Members.Any(member => member.IsActive &&
                member.Employee.IsActive && member.Employee.UserId == UserId));
        return query.Where(_ => false);
    }

    public async Task<bool> CanWriteTeamAsync(ApplicationDbContext db, int? projectId, CancellationToken ct)
    {
        if (!ManagesHr && !IsManager) return false;
        if (projectId is null) return ManagesHr;
        return await db.Projects.AnyAsync(project => project.Id == projectId &&
            !project.IsArchived && project.Status != ProjectStatus.Completed &&
            project.Status != ProjectStatus.Cancelled &&
            (ManagesHr || project.ProjectManagerId == UserId), ct);
    }
}

internal static class HrSupport
{
    public static string? Validate(object model)
    {
        var errors = new List<ValidationResult>();
        return Validator.TryValidateObject(model, new ValidationContext(model), errors, true)
            ? null : string.Join(" ", errors.Select(error => error.ErrorMessage));
    }

    public static bool IsConstraint(DbUpdateException exception) =>
        exception.InnerException is SqliteException { SqliteErrorCode: 19 };

    public static void Audit(
        ApplicationDbContext db, string type, int id, string action, string actor, object? before, object after)
    {
        db.HrAuditLogs.Add(new HrAuditLog
        {
            EntityType = type, EntityId = id, Action = action, PerformedByUserId = actor,
            Detail = JsonSerializer.Serialize(new { OldValue = before, NewValue = after })
        });
    }
}
