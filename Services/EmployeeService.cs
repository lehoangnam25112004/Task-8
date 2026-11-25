using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.Services.Interfaces;
using ConstructionProjectManagement.ViewModels;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Task = System.Threading.Tasks.Task;

namespace ConstructionProjectManagement.Services;

public sealed class EmployeeService(ApplicationDbContext dbContext) : IEmployeeService
{
    public async Task<HrResult<EmployeeListViewModel>> SearchAsync(
        string actorUserId, string? keyword = null, int? departmentId = null, bool? isActive = null,
        int page = 1, int pageSize = 20, CancellationToken cancellationToken = default)
    {
        var actor = await HrActor.LoadAsync(dbContext, actorUserId, cancellationToken);
        if (actor is null || !actor.ReadsEmployees) return HrResult<EmployeeListViewModel>.Denied();
        if (page < 1 || pageSize is < 1 or > 100)
            return HrResult<EmployeeListViewModel>.Fail("Thông tin phân trang không hợp lệ.");
        var query = dbContext.Employees.AsNoTracking().AsQueryable();
        if (!actor.ManagesHr) query = query.Where(employee => employee.IsActive);
        if (isActive.HasValue) query = query.Where(employee => employee.IsActive == isActive);
        if (departmentId.HasValue) query = query.Where(employee => employee.DepartmentId == departmentId);
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var term = keyword.Trim();
            var code = term.ToUpperInvariant();
            query = query.Where(employee => employee.EmployeeCode.Contains(code) ||
                (employee.User.FullName != null && employee.User.FullName.Contains(term)) ||
                (employee.Department != null && employee.Department.Name.Contains(term)));
        }
        var total = await query.CountAsync(cancellationToken);
        page = Math.Min(page, Math.Max(1, (total + pageSize - 1) / pageSize));
        var items = await query.OrderBy(employee => employee.EmployeeCode)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(employee => new
            {
                employee.Id, employee.EmployeeCode, employee.User.FullName,
                DepartmentName = employee.Department == null ? null : employee.Department.Name,
                employee.Position, employee.IsActive,
                Phone = actor.ManagesHr ? employee.Phone : null,
                UserName = actor.ManagesHr ? employee.User.UserName : null,
                Projects = dbContext.ProjectMembers.Where(member => member.EmployeeId == employee.Id && member.IsActive)
                    .OrderBy(member => member.Project.Name).Select(member => member.Project.Name).ToList()
            }).ToListAsync(cancellationToken);
        return HrResult<EmployeeListViewModel>.Ok(new EmployeeListViewModel
        {
            Employees = items.Select(item => new EmployeeListItem(item.Id, item.EmployeeCode, item.FullName,
                item.DepartmentName, item.Position, item.IsActive, item.Phone, item.UserName, item.Projects)).ToList(),
            Keyword = keyword, DepartmentId = departmentId, IsActive = isActive, Page = page,
            PageSize = pageSize, Total = total, CanManage = actor.ManagesHr
        });
    }

    public async Task<HrResult<EmployeeEditViewModel>> GetEditAsync(
        int id, string actorUserId, CancellationToken cancellationToken = default)
    {
        if ((await HrActor.LoadAsync(dbContext, actorUserId, cancellationToken))?.ManagesHr != true)
            return HrResult<EmployeeEditViewModel>.Denied();
        var model = await dbContext.Employees.AsNoTracking().Where(employee => employee.Id == id)
            .Select(employee => new EmployeeEditViewModel
            {
                Id = employee.Id, EmployeeCode = employee.EmployeeCode, UserId = employee.UserId,
                DepartmentId = employee.DepartmentId, Position = employee.Position,
                Phone = employee.Phone, HireDate = employee.HireDate, IsActive = employee.IsActive
            }).SingleOrDefaultAsync(cancellationToken);
        return model is null ? HrResult<EmployeeEditViewModel>.Fail("Không tìm thấy nhân viên.")
            : HrResult<EmployeeEditViewModel>.Ok(model);
    }

    public async Task<HrResult<EmployeeFormOptions>> GetOptionsAsync(
        int? id, string actorUserId, CancellationToken cancellationToken = default)
    {
        if ((await HrActor.LoadAsync(dbContext, actorUserId, cancellationToken))?.ManagesHr != true)
            return HrResult<EmployeeFormOptions>.Denied();
        var current = await dbContext.Employees.AsNoTracking().SingleOrDefaultAsync(e => e.Id == id, cancellationToken);
        var userId = current?.UserId;
        var departmentId = current?.DepartmentId;
        var users = await dbContext.Users.AsNoTracking().Where(user => user.Id == userId ||
                (user.IsActive && !dbContext.Employees.Any(employee => employee.UserId == user.Id)))
            .OrderBy(user => user.FullName)
            .Select(user => new EmployeeUserOption(user.Id, user.FullName + " (" + user.UserName + ")" +
                (user.IsActive ? "" : " [Tài khoản đã khóa]"))).ToListAsync(cancellationToken);
        var departments = await dbContext.Departments.AsNoTracking()
            .Where(d => d.IsActive || d.Id == departmentId).OrderBy(d => d.Name)
            .Select(d => new HrOption(d.Id, d.Name + (d.IsActive ? "" : " [Ngừng hoạt động]")))
            .ToListAsync(cancellationToken);
        return HrResult<EmployeeFormOptions>.Ok(new(users, departments));
    }

    public async Task<HrResult<EmployeeSaveWarning>> SaveAsync(
        Employee employee, string actorUserId, CancellationToken cancellationToken = default)
    {
        if ((await HrActor.LoadAsync(dbContext, actorUserId, cancellationToken))?.ManagesHr != true)
            return HrResult<EmployeeSaveWarning>.Denied();
        if (string.IsNullOrWhiteSpace(employee.EmployeeCode))
            return HrResult<EmployeeSaveWarning>.Fail("Vui lòng nhập mã nhân viên.");
        employee.EmployeeCode = employee.EmployeeCode.Trim().ToUpperInvariant();
        employee.Position = employee.Position?.Trim();
        employee.Phone = employee.Phone?.Trim();
        var validation = HrSupport.Validate(new EmployeeEditViewModel
        {
            EmployeeCode = employee.EmployeeCode, UserId = employee.UserId,
            Position = employee.Position, Phone = employee.Phone
        });
        if (validation is not null) return HrResult<EmployeeSaveWarning>.Fail(validation);

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        var before = employee.Id == 0 ? null : await dbContext.Employees.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == employee.Id, cancellationToken);
        var existing = employee.Id == 0
            ? null
            : await dbContext.Employees.SingleOrDefaultAsync(
                item => item.Id == employee.Id,
                cancellationToken);
        if (employee.Id != 0 && existing is null)
        {
            return HrResult<EmployeeSaveWarning>.Fail("Không tìm thấy nhân viên.");
        }

        var duplicateCode = await dbContext.Employees.AnyAsync(
            item => item.EmployeeCode == employee.EmployeeCode && item.Id != employee.Id,
            cancellationToken);
        if (duplicateCode)
        {
            return HrResult<EmployeeSaveWarning>.Fail("Mã nhân viên đã tồn tại.");
        }

        var duplicateUser = await dbContext.Employees.AnyAsync(
            item => item.UserId == employee.UserId && item.Id != employee.Id,
            cancellationToken);
        if (duplicateUser)
        {
            return HrResult<EmployeeSaveWarning>.Fail("Tài khoản đã được liên kết với một hồ sơ nhân viên khác.");
        }

        var userExists = await dbContext.Users.AnyAsync(
            item => item.Id == employee.UserId && (item.IsActive || (before != null && item.Id == before.UserId)),
            cancellationToken);
        if (!userExists)
        {
            return HrResult<EmployeeSaveWarning>.Fail("Tài khoản không tồn tại hoặc đã bị khóa.");
        }

        if (employee.DepartmentId.HasValue && !await dbContext.Departments.AnyAsync(
                d => d.Id == employee.DepartmentId && (d.IsActive || (before != null && d.Id == before.DepartmentId)),
                cancellationToken))
            return HrResult<EmployeeSaveWarning>.Fail("Phòng ban không tồn tại hoặc đã ngừng hoạt động.");

        if (before is not null &&
            before.UserId != employee.UserId &&
            await dbContext.ProjectMembers.AnyAsync(
                member => member.EmployeeId == before.Id || member.UserId == before.UserId,
                cancellationToken))
        {
            return HrResult<EmployeeSaveWarning>.Fail("Không thể đổi tài khoản của nhân viên đã có lịch sử tham gia dự án.");
        }

        if (before is not null && before.UserId != employee.UserId &&
            await dbContext.TeamMembers.AnyAsync(member => member.EmployeeId == before.Id, cancellationToken))
            return HrResult<EmployeeSaveWarning>.Fail("Không thể đổi tài khoản của nhân viên đã có lịch sử tham gia đội.");
        var employeeTerminated = before is { IsActive: true } && !employee.IsActive;
        employee.UpdatedAt = DateTime.UtcNow;
        employee.UpdatedByUserId = actorUserId;
        if (existing is null)
        {
            dbContext.Employees.Add(employee);
        }
        else
        {
            existing.EmployeeCode = employee.EmployeeCode;
            existing.UserId = employee.UserId;
            existing.DepartmentId = employee.DepartmentId;
            existing.Position = employee.Position;
            existing.Phone = employee.Phone;
            existing.HireDate = employee.HireDate;
            existing.IsActive = employee.IsActive;
            existing.UpdatedAt = employee.UpdatedAt;
            existing.UpdatedByUserId = actorUserId;
        }

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);

            var vacantTeams = 0;
            object? terminationSummary = null;
            if (employeeTerminated && existing is not null)
            {
                var endedMemberships = await dbContext.ProjectMembers.CountAsync(member =>
                    (member.EmployeeId == existing.Id ||
                     (member.EmployeeId == null && member.UserId == existing.UserId)) && member.IsActive, cancellationToken);
                var endedRoles = await dbContext.ProjectMemberRoleAssignments.CountAsync(assignment =>
                    assignment.EndedAt == null && (assignment.ProjectMember.EmployeeId == existing.Id ||
                        (assignment.ProjectMember.EmployeeId == null &&
                         assignment.ProjectMember.UserId == existing.UserId)), cancellationToken);
                await EndAssignmentsForTerminatedEmployeeAsync(existing, cancellationToken);
                var memberships = await dbContext.TeamMembers.Where(member =>
                    member.EmployeeId == existing.Id && member.IsActive).ToListAsync(cancellationToken);
                foreach (var member in memberships)
                {
                    member.IsActive = false;
                    member.LeftAt = DateTime.UtcNow;
                    HrSupport.Audit(dbContext, "TeamMember", member.Id, "MemberRemoved", actorUserId,
                        new { IsActive = true }, new { member.IsActive, member.LeftAt, Reason = "Nhân viên nghỉ việc" });
                }
                var teams = await dbContext.ConstructionTeams.Where(team => team.LeaderId == existing.Id)
                    .ToListAsync(cancellationToken);
                vacantTeams = teams.Count;
                foreach (var team in teams)
                {
                    HrSupport.Audit(dbContext, "ConstructionTeam", team.Id, "Updated", actorUserId,
                        new { team.LeaderId }, new { LeaderId = (int?)null, Reason = "Nhân viên nghỉ việc" });
                    team.LeaderId = null;
                }
                terminationSummary = new { EndedProjectMemberships = endedMemberships,
                    EndedProjectRoles = endedRoles, EndedTeamMemberships = memberships.Count, VacantTeams = vacantTeams };
            }

            var warnings = new EmployeeSaveWarning(employee.Id,
                employeeTerminated ? await dbContext.TaskAssignments.CountAsync(a => a.UserId == employee.UserId &&
                    (a.Task.Status == Models.TaskStatus.Pending || a.Task.Status == Models.TaskStatus.InProgress), cancellationToken) : 0,
                employeeTerminated ? await dbContext.EquipmentAssignments.CountAsync(a =>
                    a.AssignedToId == employee.UserId && a.ReturnedAt == null, cancellationToken) : 0,
                employeeTerminated ? await dbContext.Incidents.CountAsync(a => a.AssignedToId == employee.UserId &&
                    a.Status != IncidentStatus.Closed && a.Status != IncidentStatus.Resolved, cancellationToken) : 0,
                vacantTeams);
            HrSupport.Audit(dbContext, "Employee", employee.Id,
                before is null ? "Created" : employeeTerminated ? "Terminated" :
                !before.IsActive && employee.IsActive ? "Reactivated" : "Updated", actorUserId,
                before is null ? null : Snapshot(before),
                new { Employee = Snapshot(employee), Warnings = warnings, Termination = terminationSummary });
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return HrResult<EmployeeSaveWarning>.Ok(warnings);
        }
        catch (DbUpdateException exception) when (IsSqliteConstraintViolation(exception))
        {
            await transaction.RollbackAsync(cancellationToken);
            return HrResult<EmployeeSaveWarning>.Fail("Không thể lưu hồ sơ do mã nhân viên, tài khoản hoặc quan hệ dữ liệu đã trùng/không hợp lệ.");
        }
    }

    private static object Snapshot(Employee employee) => new
    {
        employee.EmployeeCode, employee.UserId, employee.DepartmentId, employee.Position,
        employee.Phone, employee.HireDate, employee.IsActive
    };

    private async Task EndAssignmentsForTerminatedEmployeeAsync(
        Employee employee,
        CancellationToken cancellationToken)
    {
        var members = await dbContext.ProjectMembers
            .Include(member => member.RoleAssignments)
            .Where(member =>
                member.EmployeeId == employee.Id ||
                (member.EmployeeId == null && member.UserId == employee.UserId))
            .ToListAsync(cancellationToken);

        var now = DateTime.UtcNow;
        foreach (var assignment in members
                     .SelectMany(member => member.RoleAssignments)
                     .Where(assignment => assignment.EndedAt is null))
        {
            assignment.EndedAt = now;
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        foreach (var member in members)
        {
            member.IsActive = false;
        }

        var managedProjects = await dbContext.Projects
            .Where(project => project.ProjectManagerId == employee.UserId)
            .ToListAsync(cancellationToken);
        foreach (var project in managedProjects)
        {
            project.ProjectManagerId = null;
            project.UpdatedAt = now;
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        foreach (var project in managedProjects)
        {
            var history = await dbContext.ProjectManagerHistories.SingleOrDefaultAsync(
                item => item.ProjectId == project.Id && item.EndedAt == null,
                cancellationToken);
            if (history is not null)
            {
                history.ChangeReason = "Nhân viên nghỉ việc; đã kết thúc các phân công đang hoạt động.";
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private static bool IsSqliteConstraintViolation(DbUpdateException exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is SqliteException { SqliteErrorCode: 19 })
            {
                return true;
            }
        }

        return false;
    }
}
