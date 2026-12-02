using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Models;
using Microsoft.EntityFrameworkCore;

namespace ConstructionProjectManagement.Services;

public sealed class Task12Access
{
    private Task12Access(TaskAccess scope, ApplicationUser user)
    {
        Scope = scope;
        Name = user.FullName ?? user.UserName ?? user.Id;
    }

    private Task12Access(TaskAccess scope, string name)
    {
        Scope = scope;
        Name = name;
    }

    internal Task12Access WithoutClientRole() =>
        new(Scope.WithoutRole(RoleNames.ClientRepresentative), Name);

    public TaskAccess Scope { get; }
    public string UserId => Scope.UserId;
    public string Name { get; }
    public int[] ProjectIds => Scope.ProjectIds;
    public bool Has(string role) => Scope.Roles.Contains(role, StringComparer.Ordinal);
    public bool IsAdmin => Has(RoleNames.Admin);
    public bool IsClient => Has(RoleNames.ClientRepresentative);
    public bool CanSeeMoney => !IsClient && (IsAdmin || Has(RoleNames.ProjectDirector) || Has(RoleNames.ProjectManager));
    public bool IsManager => IsAdmin || Has(RoleNames.ProjectDirector) || Has(RoleNames.ProjectManager);
    public bool IsWorkerOnly => Has(RoleNames.Worker) && !Scope.Roles.Any(x => x != RoleNames.Worker && RoleNames.All.Contains(x));
    public bool CanProposeBudget => IsAdmin || Has(RoleNames.ProjectManager);
    public bool CanApproveBudget => IsAdmin || Has(RoleNames.ProjectDirector);
    public bool CanCreateCorrection => IsAdmin || Has(RoleNames.ProjectManager);
    public bool CanGenerateSnapshot => IsManager;
    public bool CanPublishFinancialSnapshot => CanSeeMoney && Has(RoleNames.ProjectDirector);
    public bool CanViewProject(int projectId) => Scope.CanView(projectId);
    public bool CanWrite(int projectId) => Scope.WritableProjectIds.Contains(projectId);

    public static async Task<Task12Access?> LoadAsync(ApplicationDbContext db, string userId, CancellationToken ct = default)
    {
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(x => x.Id == userId && x.IsActive, ct);
        if (user is null) return null;
        var roles = await db.UserRoles.Join(db.Roles, x => x.RoleId, x => x.Id,
                (membership, role) => new { membership.UserId, role.Name })
            .Where(x => x.UserId == userId && x.Name != null).Select(x => x.Name!).ToArrayAsync(ct);
        var scope = await TaskAccess.LoadAsync(db, userId, roles, ct);
        return scope is null ? null : new Task12Access(scope, user);
    }

    public bool CanRecord(ExpenseDiscipline discipline, ExpenseCategory category) => IsManager ||
        Has(RoleNames.SiteManager) && discipline == ExpenseDiscipline.Site ||
        Has(RoleNames.SupervisingEngineer) && discipline == ExpenseDiscipline.Technical ||
        Has(RoleNames.MaterialsStaff) && discipline == ExpenseDiscipline.Materials && category == ExpenseCategory.Materials;

    public bool CanViewExpense(ProjectExpense expense) => CanViewProject(expense.ProjectId) && !expense.IsDeleted &&
        (IsManager || expense.Discipline == ExpenseDiscipline.Site && Has(RoleNames.SiteManager) ||
         expense.Discipline == ExpenseDiscipline.Technical && Has(RoleNames.SupervisingEngineer) ||
         expense.Discipline == ExpenseDiscipline.Materials && Has(RoleNames.MaterialsStaff));

    public bool CanConfirmExpense(ProjectExpense expense) => CanWrite(expense.ProjectId) &&
        expense.RecordedById != UserId && expense.Status == ExpenseStatus.Submitted &&
        (IsAdmin || Has(RoleNames.ProjectDirector) || !expense.CorrectionOfExpenseId.HasValue && Has(RoleNames.ProjectManager));

    public bool CanCreateHandover(HandoverType type) => IsManager ||
        type == HandoverType.InternalHandover && (Has(RoleNames.SiteManager) || Has(RoleNames.SupervisingEngineer));

    public bool CanCheck(ChecklistDomain domain) => IsManager ||
        Has(RoleNames.SiteManager) && domain is ChecklistDomain.Site or ChecklistDomain.General ||
        Has(RoleNames.SupervisingEngineer) && domain is ChecklistDomain.Technical or ChecklistDomain.General ||
        Has(RoleNames.MaterialsStaff) && domain == ChecklistDomain.Materials;

    public bool CanAccept(ProjectHandover item) => CanWrite(item.ProjectId) &&
        item.Status == HandoverStatus.Submitted && item.HandedOverById != UserId &&
        (item.HandoverType == HandoverType.ClientHandover
            ? IsClient && item.AssignedReceiverId == UserId
            : IsAdmin || Has(RoleNames.ProjectDirector) || Has(RoleNames.ProjectManager) ||
              item.AssignedReceiverId == UserId && (Has(RoleNames.SiteManager) || Has(RoleNames.SupervisingEngineer)));
}
