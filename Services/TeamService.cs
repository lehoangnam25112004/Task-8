using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.Services.Interfaces;
using ConstructionProjectManagement.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace ConstructionProjectManagement.Services;

public sealed class TeamService(ApplicationDbContext db) : ITeamService
{
    public async Task<HrResult<TeamProjectIndexViewModel>> GetProjectsForUserAsync(
        string actorUserId, string? keyword = null, int? projectId = null, bool? isActive = null,
        int page = 1, CancellationToken cancellationToken = default)
    {
        var actor = await HrActor.LoadAsync(db, actorUserId, cancellationToken);
        if (actor is null || !actor.ReadsTeams) return HrResult<TeamProjectIndexViewModel>.Denied();
        if (page < 1) return HrResult<TeamProjectIndexViewModel>.Fail("Trang không hợp lệ.");
        var visible = actor.VisibleTeams(db).AsNoTracking();
        var options = await visible.Select(team => new
        {
            team.ProjectId, Code = team.Project != null ? team.Project.ProjectCode : "",
            Name = team.Project != null ? team.Project.Name : "Đội cơ động"
        }).Distinct().OrderBy(project => project.Code).ThenBy(project => project.Name).ToListAsync(cancellationToken);
        var filtered = visible;
        if (projectId.HasValue)
            filtered = projectId == 0 ? filtered.Where(team => team.ProjectId == null) :
                filtered.Where(team => team.ProjectId == projectId);
        if (isActive.HasValue) filtered = filtered.Where(team => team.IsActive == isActive);
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var term = keyword.Trim();
            var code = term.ToUpperInvariant();
            var matchesMobile = "Đội cơ động".Contains(term, StringComparison.OrdinalIgnoreCase);
            filtered = filtered.Where(team => team.Name.Contains(term) ||
                team.Project != null && (team.Project.ProjectCode.Contains(term) || team.Project.Name.Contains(term)) ||
                team.ProjectId == null && matchesMobile || team.Members.Any(member =>
                    member.Employee.EmployeeCode.Contains(code) ||
                    member.Employee.User.FullName != null && member.Employee.User.FullName.Contains(term) ||
                    member.Employee.Department != null && member.Employee.Department.Name.Contains(term)));
        }
        var groups = filtered.Select(team => new
        {
            team.ProjectId, Code = team.Project != null ? team.Project.ProjectCode : "",
            Name = team.Project != null ? team.Project.Name : "Đội cơ động",
            Status = team.Project != null ? (ProjectStatus?)team.Project.Status : null
        }).Distinct();
        var total = await groups.CountAsync(cancellationToken);
        page = Math.Min(page, Math.Max(1, (total + 19) / 20));
        var pageGroups = await groups.OrderBy(project => project.Code).ThenBy(project => project.Name)
            .Skip((page - 1) * 20).Take(20).ToListAsync(cancellationToken);
        var projectIds = pageGroups.Where(group => group.ProjectId.HasValue).Select(group => group.ProjectId!.Value).ToArray();
        var includeMobile = pageGroups.Any(group => !group.ProjectId.HasValue);
        var pageTeams = await visible.Where(team => team.ProjectId.HasValue && projectIds.Contains(team.ProjectId.Value) ||
                !team.ProjectId.HasValue && includeMobile)
            .Select(team => new { team.Id, team.ProjectId, team.IsActive }).ToListAsync(cancellationToken);
        var teamIds = pageTeams.Select(team => team.Id).ToArray();
        var members = await db.TeamMembers.AsNoTracking().Where(member => member.IsActive && teamIds.Contains(member.TeamId))
            .Select(member => new { member.TeamId, member.EmployeeId }).ToListAsync(cancellationToken);
        var items = pageGroups.Select(group =>
        {
            var projectTeams = pageTeams.Where(team => team.ProjectId == group.ProjectId).ToArray();
            var ids = projectTeams.Select(team => team.Id).ToHashSet();
            return new TeamProjectItem(group.ProjectId, group.Code, group.Name, group.Status,
                projectTeams.Count(team => team.IsActive),
                members.Where(member => ids.Contains(member.TeamId)).Select(member => member.EmployeeId).Distinct().Count());
        }).ToArray();
        var canCreate = actor.ManagesHr || actor.IsManager && await db.Projects.AnyAsync(p =>
            p.ProjectManagerId == actorUserId && !p.IsArchived &&
            p.Status != ProjectStatus.Completed && p.Status != ProjectStatus.Cancelled, cancellationToken);
        return HrResult<TeamProjectIndexViewModel>.Ok(new()
        {
            Projects = items, ProjectOptions = options.Select(project =>
                new HrOption(project.ProjectId ?? 0, string.IsNullOrEmpty(project.Code) ? project.Name : $"{project.Code} - {project.Name}")).ToArray(),
            Keyword = keyword, ProjectId = projectId, IsActive = isActive, Page = page, Total = total, CanCreate = canCreate
        });
    }

    public async Task<HrResult<TeamProjectDetailViewModel>> GetProjectTeamsForUserAsync(
        string actorUserId, int? projectId, string? keyword = null, bool? isActive = null,
        int page = 1, CancellationToken cancellationToken = default)
    {
        var actor = await HrActor.LoadAsync(db, actorUserId, cancellationToken);
        if (actor is null || !actor.ReadsTeams) return HrResult<TeamProjectDetailViewModel>.Denied();
        var project = await actor.VisibleTeams(db).AsNoTracking().Where(team => team.ProjectId == projectId)
            .Select(team => new
            {
                Code = team.Project != null ? team.Project.ProjectCode : "",
                Name = team.Project != null ? team.Project.Name : "Đội cơ động"
            }).FirstOrDefaultAsync(cancellationToken);
        var canCreate = await actor.CanWriteTeamAsync(db, projectId, cancellationToken);
        if (project is null && canCreate)
        {
            project = projectId.HasValue
                ? await db.Projects.AsNoTracking().Where(p => p.Id == projectId)
                    .Select(p => new { Code = p.ProjectCode, p.Name }).FirstOrDefaultAsync(cancellationToken)
                : new { Code = "", Name = "Đội cơ động" };
        }
        if (project is null) return HrResult<TeamProjectDetailViewModel>.Fail("Không tìm thấy dự án hoặc đội cơ động được phép xem.");
        var result = await GetTeamsCoreAsync(actor, keyword, projectId, !projectId.HasValue, isActive, page, cancellationToken);
        if (!result.Succeeded) return HrResult<TeamProjectDetailViewModel>.Fail(result.Error!);
        return HrResult<TeamProjectDetailViewModel>.Ok(new(projectId, project.Code, project.Name, canCreate, result.Value!));
    }

    public async Task<HrResult<TeamIndexViewModel>> GetTeamsForUserAsync(
        string actorUserId, string? keyword = null, int? projectId = null, bool? isActive = null,
        int page = 1, CancellationToken cancellationToken = default)
    {
        var actor = await HrActor.LoadAsync(db, actorUserId, cancellationToken);
        if (actor is null || !actor.ReadsTeams) return HrResult<TeamIndexViewModel>.Denied();
        return await GetTeamsCoreAsync(actor, keyword, projectId, false, isActive, page, cancellationToken);
    }

    private async Task<HrResult<TeamIndexViewModel>> GetTeamsCoreAsync(HrActor actor, string? keyword,
        int? projectId, bool mobileOnly, bool? isActive, int page, CancellationToken cancellationToken)
    {
        if (page < 1) return HrResult<TeamIndexViewModel>.Fail("Trang không hợp lệ.");
        var query = actor.VisibleTeams(db).AsNoTracking();
        if (projectId.HasValue) query = query.Where(team => team.ProjectId == projectId);
        else if (mobileOnly) query = query.Where(team => team.ProjectId == null);
        if (isActive.HasValue) query = query.Where(team => team.IsActive == isActive);
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var term = keyword.Trim();
            var code = term.ToUpperInvariant();
            query = query.Where(team => team.Name.Contains(term) || team.Members.Any(member =>
                member.Employee.EmployeeCode.Contains(code) ||
                (member.Employee.User.FullName != null && member.Employee.User.FullName.Contains(term)) ||
                (member.Employee.Department != null && member.Employee.Department.Name.Contains(term))));
        }
        var total = await query.CountAsync(cancellationToken);
        page = Math.Min(page, Math.Max(1, (total + 19) / 20));
        var teams = await query.Include(team => team.Project).Include(team => team.Leader).ThenInclude(e => e!.User)
            .Include(team => team.Members).ThenInclude(member => member.Employee).ThenInclude(e => e.User)
            .AsSplitQuery().OrderBy(team => team.Name).ThenBy(team => team.Id)
            .Skip((page - 1) * 20).Take(20).ToListAsync(cancellationToken);
        var items = new List<TeamListItem>();
        foreach (var team in teams)
        {
            var canManage = await actor.CanWriteTeamAsync(db, team.ProjectId, cancellationToken);
            IReadOnlyList<HrOption> candidates = [];
            if (canManage && team.IsActive)
                candidates = await db.Employees.AsNoTracking().Where(e => e.IsActive && e.User.IsActive &&
                    !db.TeamMembers.Any(m => m.TeamId == team.Id && m.EmployeeId == e.Id && m.IsActive) &&
                    (team.ProjectId == null || db.ProjectMembers.Any(m =>
                        m.ProjectId == team.ProjectId && m.EmployeeId == e.Id && m.IsActive)))
                    .OrderBy(e => e.EmployeeCode).Select(e => new HrOption(e.Id, e.EmployeeCode + " - " + e.User.FullName))
                    .ToListAsync(cancellationToken);
            items.Add(new(team.Id, team.Name, team.Description, team.Project?.Name,
                team.Leader?.User.FullName, team.IsActive, canManage,
                team.Members.OrderByDescending(member => member.JoinedAt).Select(member => new TeamMemberItem(
                    member.Id, member.Employee.EmployeeCode, member.Employee.User.FullName, member.RoleInTeam,
                    member.JoinedAt, member.LeftAt, member.IsActive, member.Employee.IsActive)).ToList(), candidates));
        }
        var canCreate = actor.ManagesHr || actor.IsManager && await db.Projects.AnyAsync(p =>
            p.ProjectManagerId == actor.UserId && !p.IsArchived &&
            p.Status != ProjectStatus.Completed && p.Status != ProjectStatus.Cancelled, cancellationToken);
        return HrResult<TeamIndexViewModel>.Ok(new()
        {
            Teams = items, Keyword = keyword, ProjectId = projectId, IsActive = isActive,
            Page = page, Total = total, CanCreate = canCreate
        });
    }

    public async Task<HrResult<TeamFormData>> GetFormAsync(
        int? id, string actorUserId, CancellationToken cancellationToken = default)
    {
        var actor = await HrActor.LoadAsync(db, actorUserId, cancellationToken);
        if (actor is null || (!actor.ManagesHr && !actor.IsManager)) return HrResult<TeamFormData>.Denied();
        var team = id.HasValue ? await db.ConstructionTeams.AsNoTracking()
            .SingleOrDefaultAsync(t => t.Id == id, cancellationToken) : null;
        if (id.HasValue && team is null) return HrResult<TeamFormData>.Fail("Không tìm thấy đội thi công.");
        if (team is not null && !await actor.CanWriteTeamAsync(db, team.ProjectId, cancellationToken))
            return HrResult<TeamFormData>.Denied();
        var projects = await db.Projects.AsNoTracking().Where(p => !p.IsArchived &&
                p.Status != ProjectStatus.Completed && p.Status != ProjectStatus.Cancelled &&
                (actor.ManagesHr || p.ProjectManagerId == actorUserId))
            .OrderBy(p => p.Name).Select(p => new HrOption(p.Id, p.Name)).ToListAsync(cancellationToken);
        if (team is null && !actor.ManagesHr && projects.Count == 0) return HrResult<TeamFormData>.Denied();
        var leaders = await db.TeamMembers.AsNoTracking().Where(m => m.TeamId == id && m.IsActive &&
                m.Employee.IsActive && m.Employee.User.IsActive)
            .OrderBy(m => m.Employee.EmployeeCode)
            .Select(m => new HrOption(m.EmployeeId, m.Employee.EmployeeCode + " - " + m.Employee.User.FullName))
            .ToListAsync(cancellationToken);
        var form = team is null ? new TeamEditViewModel() : new TeamEditViewModel
        {
            Id = team.Id, Name = team.Name, Description = team.Description,
            ProjectId = team.ProjectId, LeaderId = team.LeaderId, IsActive = team.IsActive
        };
        return HrResult<TeamFormData>.Ok(new(form, projects, leaders, actor.ManagesHr));
    }

    public async Task<HrResult<int>> SaveTeamAsync(
        TeamEditViewModel model, string actorUserId, CancellationToken cancellationToken = default)
    {
        var actor = await HrActor.LoadAsync(db, actorUserId, cancellationToken);
        if (actor is null || (!actor.ManagesHr && !actor.IsManager)) return HrResult<int>.Denied();
        if (string.IsNullOrWhiteSpace(model.Name)) return HrResult<int>.Fail("Vui lòng nhập tên đội.");
        model.Name = model.Name.Trim();
        if (HrSupport.Validate(model) is { } validation) return HrResult<int>.Fail(validation);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var team = model.Id.HasValue ? await db.ConstructionTeams.SingleOrDefaultAsync(
            t => t.Id == model.Id, cancellationToken) : new ConstructionTeam { Name = model.Name };
        if (team is null) return HrResult<int>.Fail("Không tìm thấy đội thi công.");
        if ((model.Id.HasValue && !await actor.CanWriteTeamAsync(db, team.ProjectId, cancellationToken)) ||
            !await actor.CanWriteTeamAsync(db, model.ProjectId, cancellationToken)) return HrResult<int>.Denied();
        var normalized = HrText.NormalizeName(model.Name);
        if (await db.ConstructionTeams.AnyAsync(t => t.ProjectId == model.ProjectId &&
                t.NormalizedName == normalized && t.Id != model.Id, cancellationToken))
            return HrResult<int>.Fail("Tên đội đã tồn tại trong dự án hoặc nhóm đội cơ động.");
        if (model.ProjectId.HasValue && model.IsActive && await db.TeamMembers.AnyAsync(m =>
                m.TeamId == team.Id && m.IsActive && !db.ProjectMembers.Any(p =>
                    p.ProjectId == model.ProjectId && p.EmployeeId == m.EmployeeId && p.IsActive), cancellationToken))
            return HrResult<int>.Fail("Thành viên đang hoạt động phải thuộc dự án mới trước khi chuyển đội.");
        if (model.LeaderId.HasValue && model.IsActive && !await db.TeamMembers.AnyAsync(m =>
                m.TeamId == team.Id && m.EmployeeId == model.LeaderId && m.IsActive &&
                m.Employee.IsActive && m.Employee.User.IsActive, cancellationToken))
            return HrResult<int>.Fail("Đội trưởng phải là thành viên đang hoạt động của đội, có tài khoản hoạt động.");
        var before = model.Id.HasValue ? Snapshot(team) : null;
        var wasActive = team.IsActive;
        if (!model.Id.HasValue) db.ConstructionTeams.Add(team);
        team.Name = model.Name;
        team.Description = model.Description?.Trim();
        team.ProjectId = model.ProjectId;
        team.LeaderId = model.IsActive ? model.LeaderId : null;
        team.IsActive = model.IsActive;
        if (!model.IsActive)
        {
            foreach (var member in await db.TeamMembers.Where(m => m.TeamId == team.Id && m.IsActive)
                         .ToListAsync(cancellationToken))
                CloseMember(member, actorUserId, "Đội ngừng hoạt động");
        }
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            HrSupport.Audit(db, "ConstructionTeam", team.Id,
                before is null ? "Created" : wasActive != team.IsActive
                    ? team.IsActive ? "Reactivated" : "Terminated" : "Updated",
                actorUserId, before, Snapshot(team));
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return HrResult<int>.Ok(team.Id);
        }
        catch (DbUpdateException exception) when (HrSupport.IsConstraint(exception))
        {
            await transaction.RollbackAsync(cancellationToken);
            return HrResult<int>.Fail("Không thể lưu đội: tên bị trùng hoặc dữ liệu không hợp lệ.");
        }
    }

    public async Task<HrResult<int>> AddMemberAsync(
        TeamMemberAddViewModel model, string actorUserId, CancellationToken cancellationToken = default)
    {
        var actor = await HrActor.LoadAsync(db, actorUserId, cancellationToken);
        if (actor is null || (!actor.ManagesHr && !actor.IsManager)) return HrResult<int>.Denied();
        if (HrSupport.Validate(model) is { } validation) return HrResult<int>.Fail(validation);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var team = await db.ConstructionTeams.SingleOrDefaultAsync(t => t.Id == model.TeamId, cancellationToken);
        if (team is null) return HrResult<int>.Fail("Đội thi công không tồn tại.");
        if (!await actor.CanWriteTeamAsync(db, team.ProjectId, cancellationToken)) return HrResult<int>.Denied();
        if (!team.IsActive) return HrResult<int>.Fail("Đội thi công đã ngừng hoạt động.");
        if (!await db.Employees.AnyAsync(e => e.Id == model.EmployeeId && e.IsActive && e.User.IsActive, cancellationToken))
            return HrResult<int>.Fail("Nhân viên không tồn tại, đã nghỉ việc hoặc tài khoản đã bị khóa.");
        if (team.ProjectId.HasValue && !await db.ProjectMembers.AnyAsync(m =>
                m.ProjectId == team.ProjectId && m.EmployeeId == model.EmployeeId && m.IsActive, cancellationToken))
            return HrResult<int>.Fail("Nhân viên phải là thành viên dự án đang hoạt động trước khi gia nhập đội.");
        if (await db.TeamMembers.AnyAsync(m => m.TeamId == model.TeamId &&
                m.EmployeeId == model.EmployeeId && m.IsActive, cancellationToken))
            return HrResult<int>.Fail("Nhân viên đã là thành viên đang hoạt động của đội.");
        var member = new TeamMember
        {
            TeamId = model.TeamId, EmployeeId = model.EmployeeId,
            RoleInTeam = model.RoleInTeam?.Trim()
        };
        db.TeamMembers.Add(member);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            HrSupport.Audit(db, "TeamMember", member.Id, "MemberAdded", actorUserId, null,
                new { member.TeamId, member.EmployeeId, member.IsActive, member.JoinedAt, member.RoleInTeam });
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return HrResult<int>.Ok(member.Id);
        }
        catch (DbUpdateException exception) when (HrSupport.IsConstraint(exception))
        {
            await transaction.RollbackAsync(cancellationToken);
            return HrResult<int>.Fail("Không thể thêm: thành viên đã tồn tại hoặc dữ liệu đã thay đổi. Vui lòng tải lại.");
        }
    }

    public async Task<HrResult<int>> RemoveMemberAsync(
        int teamMemberId, string actorUserId, CancellationToken cancellationToken = default)
    {
        var actor = await HrActor.LoadAsync(db, actorUserId, cancellationToken);
        if (actor is null || (!actor.ManagesHr && !actor.IsManager)) return HrResult<int>.Denied();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var member = await db.TeamMembers.Include(m => m.Team)
            .SingleOrDefaultAsync(m => m.Id == teamMemberId, cancellationToken);
        if (member is null) return HrResult<int>.Fail("Không tìm thấy thành viên đội.");
        if (!await actor.CanWriteTeamAsync(db, member.Team.ProjectId, cancellationToken)) return HrResult<int>.Denied();
        if (!member.Team.IsActive || !member.IsActive) return HrResult<int>.Fail("Đội hoặc thành viên đã ngừng hoạt động.");
        CloseMember(member, actorUserId, "Gỡ thành viên");
        if (member.Team.LeaderId == member.EmployeeId)
        {
            var before = Snapshot(member.Team);
            member.Team.LeaderId = null;
            HrSupport.Audit(db, "ConstructionTeam", member.Team.Id, "Updated", actorUserId, before, Snapshot(member.Team));
        }
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return HrResult<int>.Ok(member.TeamId);
    }

    private void CloseMember(TeamMember member, string actor, string reason)
    {
        member.IsActive = false;
        member.LeftAt = DateTime.UtcNow;
        HrSupport.Audit(db, "TeamMember", member.Id, "MemberRemoved", actor,
            new { IsActive = true, member.JoinedAt }, new { member.IsActive, member.LeftAt, Reason = reason });
    }

    private static object Snapshot(ConstructionTeam team) => new
    {
        team.Name, team.Description, team.ProjectId, team.LeaderId, team.IsActive
    };
}
