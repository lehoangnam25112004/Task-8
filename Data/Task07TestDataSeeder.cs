using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.Services;
using ConstructionProjectManagement.ViewModels;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Task = System.Threading.Tasks.Task;
using WorkTask = ConstructionProjectManagement.Models.Task;
using WorkStatus = ConstructionProjectManagement.Models.TaskStatus;

namespace ConstructionProjectManagement.Data;

public sealed class Task07TestDataSeeder(ApplicationDbContext db)
{
    public const string Prefix = "[TASK07] ";
    public const string CompletionMarker = "TASK07-LINKED-SEED-V1-COMPLETE";
    public const string ActorEmail = "admin@task05-fixture.invalid";
    private const string InactiveDepartment = Prefix + "Phòng ban ngừng hoạt động";
    private const string RetiredEmail = "retired.task07@example.invalid";
    private const string LockedEmail = "locked.task07@example.invalid";
    private const string HandoverTask = Prefix + "Bàn giao công việc khi nghỉ việc";
    private const string HandoverDescription = Prefix + "Công việc mới để kiểm thử bàn giao, không sửa task cũ.";
    private static readonly (string Email, string Code, string Role)[] Accounts =
    [
        (ActorEmail, "T07-ADMIN", "Admin"),
        ("director@task05-fixture.invalid", "T07-DIRECTOR", "Project Director"),
        ("manager@task05-fixture.invalid", "T07-MANAGER", "Project Manager"),
        ("site@task05-fixture.invalid", "T07-SITE", "Site Manager"),
        ("engineer@task05-fixture.invalid", "T07-ENGINEER", "Supervising Engineer"),
        ("worker@task05-fixture.invalid", "T07-WORKER", "Worker"),
        ("materials@task05-fixture.invalid", "T07-MATERIALS", "Materials Staff"),
        ("client@task05-fixture.invalid", "T07-CLIENT", "Client Representative"),
        ("fake.task03.director@example.local", "T07-DOC-DIRECTOR", "Project Director"),
        ("fake.task03.manager@example.local", "T07-DOC-MANAGER", "Project Manager"),
        ("fake.task03.worker@example.local", "T07-DOC-WORKER", "Worker")
    ];

    public async Task<Task07SeedReport> SeedAsync(string actorUserId, CancellationToken ct = default)
    {
        var actor = await HrActor.LoadAsync(db, actorUserId, ct);
        if (actor?.ManagesHr != true)
            throw new InvalidOperationException("Seed TASK-07 cần Admin/Project Director đang hoạt động.");
        if ((await db.Database.GetPendingMigrationsAsync(ct)).Any() || db.Database.HasPendingModelChanges())
            throw new InvalidOperationException("Dừng: cần kiểm tra schema/migration trước khi seed.");
        if (await db.HrAuditLogs.AnyAsync(log => log.EntityType == "Department" &&
                (log.Action == "Updated" || log.Action == "Terminated") && log.Detail.Contains(CompletionMarker), ct))
            return await ReportAsync(true, ct);
        await ValidatePrerequisitesAsync(ct);

        var employees = new EmployeeService(db);
        var departments = new DepartmentService(db);
        var teams = new TeamService(db);
        var projects = new ProjectService(db);
        var primary = await db.Projects.SingleAsync(p => p.ProjectCode == "T05F26-A", ct);
        var documentProject = await db.Projects.SingleAsync(p => p.ProjectCode == "FAKE-TASK03-P01", ct);
        var department = await db.Departments.SingleOrDefaultAsync(d => d.Name == InactiveDepartment, ct);
        if (department is null)
        {
            var created = await departments.SaveAsync(new() { Name = InactiveDepartment,
                Description = Prefix + "Giữ lựa chọn cũ nhưng chặn gán mới." }, actorUserId, ct);
            Require(created);
            department = await db.Departments.SingleAsync(d => d.Id == created.Value, ct);
        }
        var engineering = await db.Departments.SingleAsync(d =>
            d.Name == "Phòng Kỹ thuật - Thi công" && d.IsActive, ct);
        foreach (var account in Accounts)
        {
            var user = await db.Users.SingleAsync(u => u.Email == account.Email, ct);
            if (!await db.Employees.AnyAsync(e => e.UserId == user.Id, ct))
                Require(await employees.SaveAsync(new Employee
                {
                    EmployeeCode = account.Code, UserId = user.Id,
                    DepartmentId = account.Role == "Client Representative" ? null : engineering.Id,
                    Position = Prefix + account.Role, HireDate = DateTime.UtcNow.Date
                }, actorUserId, ct));
        }
        var people = await db.Employees.Where(e => e.EmployeeCode.StartsWith("T07-"))
            .ToDictionaryAsync(e => e.EmployeeCode, ct);
        foreach (var member in await db.ProjectMembers.Where(m => m.EmployeeId == null).ToListAsync(ct))
        {
            var person = people.Values.SingleOrDefault(e => e.UserId == member.UserId);
            if (person is null) continue;
            member.EmployeeId = person.Id;
            HrSupport.Audit(db, "Employee", person.Id, "Updated", actorUserId,
                new { ProjectMemberId = member.Id, EmployeeId = (int?)null },
                new { ProjectMemberId = member.Id, EmployeeId = person.Id, Reason = Prefix + "Nối membership hiện hữu" });
        }
        await db.SaveChangesAsync(ct);

        var mainTeam = await EnsureTeamAsync(Prefix + "Đội thi công A", primary.Id);
        foreach (var code in new[] { "T07-SITE", "T07-ENGINEER", "T07-WORKER" })
            await EnsureMemberAsync(mainTeam, people[code].Id);
        var worker = people["T07-WORKER"];
        if (!await db.TeamMembers.AnyAsync(m => m.TeamId == mainTeam && m.EmployeeId == worker.Id && !m.IsActive, ct))
        {
            var current = await db.TeamMembers.SingleAsync(m => m.TeamId == mainTeam &&
                m.EmployeeId == worker.Id && m.IsActive, ct);
            Require(await teams.RemoveMemberAsync(current.Id, actorUserId, ct));
            await EnsureMemberAsync(mainTeam, worker.Id);
        }
        await SetLeaderAsync(mainTeam, people["T07-SITE"].Id);
        var mobile = await EnsureTeamAsync(Prefix + "Đội cơ động", null);
        await EnsureMemberAsync(mobile, worker.Id);
        var linked = await EnsureTeamAsync(Prefix + "Đội liên kết tài liệu", documentProject.Id);
        await EnsureMemberAsync(linked, people["T07-DOC-MANAGER"].Id);
        await EnsureMemberAsync(linked, people["T07-DOC-WORKER"].Id);
        await SetLeaderAsync(linked, people["T07-DOC-MANAGER"].Id);

        foreach (var status in new[] { ProjectStatus.Completed, ProjectStatus.Cancelled })
        {
            var code = status == ProjectStatus.Completed ? "TASK07-COMPLETE" : "TASK07-CANCELLED";
            var project = await db.Projects.SingleOrDefaultAsync(p => p.ProjectCode == code, ct);
            if (project is null)
            {
                var created = await projects.CreateAsync(new Project
                {
                    ProjectCode = code, Name = Prefix + "Dự án " + status,
                    ClientName = primary.ClientName, StartDate = DateTime.UtcNow.Date,
                    ExpectedEndDate = DateTime.UtcNow.Date.AddMonths(1), Status = ProjectStatus.InProgress
                }, people["T07-MANAGER"].UserId, Prefix + "Dự án mới phục vụ kiểm thử chỉ đọc", ct);
                if (!created.Succeeded) throw new InvalidOperationException(created.Error);
                project = created.Project!;
            }
            if (project.Status == status) continue;
            var team = await EnsureTeamAsync(Prefix + "Đội " + status, project.Id);
            await EnsureMemberAsync(team, people["T07-MANAGER"].Id);
            await SetLeaderAsync(team, people["T07-MANAGER"].Id);
            var closed = await projects.UpdateAsync(new Project
            {
                Id = project.Id, ProjectCode = project.ProjectCode, Name = project.Name,
                Location = project.Location, ClientName = project.ClientName, Budget = project.Budget,
                StartDate = project.StartDate, ExpectedEndDate = project.ExpectedEndDate, Status = status
            }, project.ProjectManagerId, null, ct);
            if (!closed.Succeeded) throw new InvalidOperationException(closed.Error);
        }

        var retired = await EnsurePersonAsync(RetiredEmail, "T07-RETIRED", "Supervising Engineer", engineering.Id);
        var locked = await EnsurePersonAsync(LockedEmail, "T07-LOCKED", "Worker", department.Id);
        if (retired.IsActive)
        {
            if (!await db.ProjectMembers.AnyAsync(m => m.ProjectId == primary.Id && m.EmployeeId == retired.Id, ct))
            {
                var membership = await projects.AddProjectMemberAsync(primary.Id, retired.Id,
                    [ProjectRoleCode.SupervisingEngineer], ct);
                if (!membership.Succeeded) throw new InvalidOperationException(membership.Error);
            }
            var handoverTeam = await EnsureTeamAsync(Prefix + "Đội bàn giao", primary.Id);
            await EnsureMemberAsync(handoverTeam, retired.Id);
            await SetLeaderAsync(handoverTeam, retired.Id);
            var taskActor = await HrActor.LoadAsync(db, people["T07-MANAGER"].UserId, ct)
                ?? throw new InvalidOperationException("PM mẫu không còn hoạt động.");
            var task = await db.Tasks.SingleOrDefaultAsync(t => t.ProjectId == primary.Id && t.Title == HandoverTask, ct);
            if (task is null)
            {
                var item = await db.WorkItems.Where(w => w.ProjectId == primary.Id && !w.IsArchived &&
                    !w.ProjectPhase.IsArchived).OrderBy(w => w.Id).FirstAsync(ct);
                var created = await new TaskService(db, new WbsService(db)).CreateAsync(new WorkTask
                {
                    ProjectId = primary.Id, WorkItemId = item.Id, Title = HandoverTask,
                    Description = HandoverDescription,
                    PlannedStartDate = DateTime.UtcNow.Date, PlannedEndDate = DateTime.UtcNow.Date.AddDays(14),
                    Status = WorkStatus.Assigned, PercentComplete = 0
                }, [retired.UserId], taskActor.UserId, taskActor.Roles.Contains("Admin"), taskActor.Roles.ToArray(), ct);
                if (!created.Succeeded) throw new InvalidOperationException(created.Error);
                task = created.Task!;
            }
            if (task.Status == WorkStatus.Assigned && task.PercentComplete == 0)
            {
                var progress = await new ProgressService(db).UpdateAsync(task.Id, 10, WorkStatus.InProgress,
                    null, taskActor.UserId, taskActor.Roles.ToArray(), ct, concurrencyStamp: task.ConcurrencyStamp);
                if (!progress.Succeeded) throw new InvalidOperationException(progress.Error);
            }
            if (!await db.Equipment.AnyAsync(e => e.EquipmentCode == "TASK07-EQ-01", ct))
            {
                var equipmentActor = await EquipmentActorContext.LoadAsync(db, actorUserId, ct)
                    ?? throw new InvalidOperationException("Tài khoản seed thiết bị không còn hoạt động.");
                var equipment = await new EquipmentService(db).SaveAsync(new()
                {
                    EquipmentCode = "TASK07-EQ-01", Name = Prefix + "Máy đo cần bàn giao",
                    Notes = Prefix + "Thiết bị mới, không dùng thiết bị gốc."
                }, equipmentActor, ct);
                if (!equipment.Succeeded) throw new InvalidOperationException(equipment.Error);
            }
            var equipmentId = await db.Equipment.Where(e => e.EquipmentCode == "TASK07-EQ-01")
                .Select(e => e.Id).SingleAsync(ct);
            if (!await db.EquipmentAssignments.AnyAsync(a => a.EquipmentId == equipmentId, ct))
            {
                var equipmentActor = await EquipmentActorContext.LoadAsync(db, actorUserId, ct)
                    ?? throw new InvalidOperationException("Tài khoản seed thiết bị không còn hoạt động.");
                var assigned = await new EquipmentService(db).AssignAsync(new()
                {
                    EquipmentId = equipmentId, ProjectId = primary.Id, TaskId = task.Id,
                    AssignedToId = retired.UserId, HandoverCondition = EquipmentCondition.Good,
                    Notes = Prefix + "Kiểm thử cảnh báo nghỉ việc"
                }, equipmentActor, ct);
                if (!assigned.Succeeded) throw new InvalidOperationException(assigned.Error);
            }
            if (!await db.ConstructionLogs.AnyAsync(l => l.WorkPerformed == Prefix + "Nhật ký đội thi công A", ct))
            {
                db.ConstructionLogs.Add(new()
                {
                    ProjectId = primary.Id, LogDate = DateTime.UtcNow.Date,
                    CreatedById = people["T07-SITE"].UserId, Workforce = "Đội thi công A và kỹ sư bàn giao TASK07",
                    WorkPerformed = Prefix + "Nhật ký đội thi công A",
                    EquipmentUsed = "TASK07-EQ-01", Issues = "Bàn giao trước khi kỹ sư mẫu nghỉ việc."
                });
                await db.SaveChangesAsync(ct);
            }
            retired.IsActive = false;
            Require(await employees.SaveAsync(retired, actorUserId, ct));
        }
        var lockedUser = await db.Users.SingleAsync(u => u.Id == locked.UserId, ct);
        lockedUser.IsActive = false;
        await db.SaveChangesAsync(ct);
        Require(await departments.SaveAsync(new()
        {
            Id = department.Id, Name = department.Name, IsActive = false,
            Description = CompletionMarker
        }, actorUserId, ct));
        return await ReportAsync(false, ct);

        async Task<int> EnsureTeamAsync(string name, int? projectId)
        {
            var existing = await db.ConstructionTeams.SingleOrDefaultAsync(t => t.ProjectId == projectId && t.Name == name, ct);
            if (existing is not null) return existing.Id;
            var saved = await teams.SaveTeamAsync(new() { Name = name, ProjectId = projectId,
                Description = Prefix + "Dữ liệu giả lập liên kết, tạo qua TeamService." }, actorUserId, ct);
            Require(saved);
            return saved.Value;
        }
        async Task EnsureMemberAsync(int teamId, int employeeId)
        {
            if (await db.TeamMembers.AnyAsync(m => m.TeamId == teamId && m.EmployeeId == employeeId && m.IsActive, ct)) return;
            Require(await teams.AddMemberAsync(new() { TeamId = teamId, EmployeeId = employeeId,
                RoleInTeam = "Thành viên mẫu TASK07" }, actorUserId, ct));
        }
        async Task SetLeaderAsync(int id, int leaderId)
        {
            var data = await teams.GetFormAsync(id, actorUserId, ct);
            Require(data);
            if (data.Value!.Form.LeaderId == leaderId) return;
            data.Value.Form.LeaderId = leaderId;
            Require(await teams.SaveTeamAsync(data.Value.Form, actorUserId, ct));
        }
        async Task<Employee> EnsurePersonAsync(string email, string code, string roleName, int departmentId)
        {
            var user = await db.Users.SingleOrDefaultAsync(u => u.Email == email, ct);
            if (user is null)
            {
                user = new ApplicationUser
                {
                    UserName = email, NormalizedUserName = email.ToUpperInvariant(), Email = email,
                    NormalizedEmail = email.ToUpperInvariant(), FullName = Prefix + code,
                    SecurityStamp = Guid.NewGuid().ToString(), EmailConfirmed = true
                };
                db.Users.Add(user);
                db.UserRoles.Add(new IdentityUserRole<string>
                {
                    UserId = user.Id, RoleId = await db.Roles.Where(r => r.Name == roleName).Select(r => r.Id).SingleAsync(ct)
                });
                await db.SaveChangesAsync(ct);
            }
            var person = await db.Employees.SingleOrDefaultAsync(e => e.UserId == user.Id, ct);
            if (person is not null) return person;
            Require(await employees.SaveAsync(new Employee
            {
                EmployeeCode = code, UserId = user.Id, DepartmentId = departmentId,
                Position = Prefix + "Kiểm thử ngoại lệ", HireDate = DateTime.UtcNow.Date
            }, actorUserId, ct));
            return await db.Employees.SingleAsync(e => e.UserId == user.Id, ct);
        }
    }

    private async Task ValidatePrerequisitesAsync(CancellationToken ct)
    {
        foreach (var account in Accounts)
        {
            var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Email == account.Email && u.IsActive, ct);
            if (user is null || !await (from ur in db.UserRoles join r in db.Roles on ur.RoleId equals r.Id
                    where ur.UserId == user.Id && r.Name == account.Role select ur).AnyAsync(ct))
                throw new InvalidOperationException("Dừng: thiếu tài khoản/role mẫu " + account.Email);
            if (await db.Employees.AnyAsync(e => (e.UserId == user.Id && e.EmployeeCode != account.Code) ||
                    (e.EmployeeCode == account.Code && e.UserId != user.Id), ct))
                throw new InvalidOperationException("Dừng: xung đột hồ sơ " + account.Code);
        }
        foreach (var code in new[] { "T05F26-A", "FAKE-TASK03-P01" })
            if (!await db.Projects.AnyAsync(p => p.ProjectCode == code && !p.IsArchived &&
                    p.Status != ProjectStatus.Completed && p.Status != ProjectStatus.Cancelled, ct))
                throw new InvalidOperationException("Dừng: thiếu dự án đang hoạt động " + code);
        if (!await db.Departments.AnyAsync(d => d.Name == "Phòng Kỹ thuật - Thi công" && d.IsActive, ct))
            throw new InvalidOperationException("Dừng: thiếu phòng kỹ thuật đang hoạt động.");
        var managerId = await db.Users.Where(u => u.Email == "manager@task05-fixture.invalid")
            .Select(u => u.Id).SingleAsync(ct);
        if (!await db.Projects.AnyAsync(p => p.ProjectCode == "T05F26-A" && p.ProjectManagerId == managerId, ct))
            throw new InvalidOperationException("Dừng: PM chính của dự án mẫu khác với kế hoạch seed đã phê duyệt.");
        foreach (var (email, projectCode) in new[]
        {
            ("site@task05-fixture.invalid", "T05F26-A"),
            ("engineer@task05-fixture.invalid", "T05F26-A"),
            ("worker@task05-fixture.invalid", "T05F26-A"),
            ("fake.task03.manager@example.local", "FAKE-TASK03-P01"),
            ("fake.task03.worker@example.local", "FAKE-TASK03-P01")
        })
            if (!await db.ProjectMembers.AnyAsync(m => m.User.Email == email &&
                    m.Project.ProjectCode == projectCode && m.IsActive, ct))
                throw new InvalidOperationException("Dừng: thiếu membership hiện hữu cho " + email);
        foreach (var email in new[] { RetiredEmail, LockedEmail })
            if (await db.Users.AnyAsync(u => u.Email == email &&
                    (u.FullName == null || !u.FullName.StartsWith(Prefix)), ct))
                throw new InvalidOperationException("Dừng: email mẫu đã được tài khoản khác sử dụng: " + email);
        if (await db.Equipment.AnyAsync(e => e.EquipmentCode == "TASK07-EQ-01" &&
                (e.Notes == null || !e.Notes.StartsWith(Prefix)), ct) ||
            await db.Tasks.AnyAsync(t => t.Title == HandoverTask && t.Description != HandoverDescription, ct))
            throw new InvalidOperationException("Dừng: mã thiết bị hoặc task mẫu bị xung đột dữ liệu hiện hữu.");
        if (!await db.Tasks.AnyAsync(t => t.Project.ProjectCode == "T05F26-A", ct) ||
            !await db.ProjectDocuments.AnyAsync(d => d.Project!.ProjectCode == "FAKE-TASK03-P01", ct) ||
            !await db.WorkItems.AnyAsync(w => w.Project.ProjectCode == "T05F26-A" &&
                !w.IsArchived && !w.ProjectPhase.IsArchived, ct))
            throw new InvalidOperationException("Dừng: thiếu task/tài liệu/WBS hiện hữu cần liên kết.");
        foreach (var code in new[] { "TASK07-COMPLETE", "TASK07-CANCELLED" })
            if (await db.Projects.AnyAsync(p => p.ProjectCode == code && !p.Name.StartsWith(Prefix), ct))
                throw new InvalidOperationException("Dừng: mã dự án mẫu đã được dữ liệu khác sử dụng.");
    }

    private async Task<Task07SeedReport> ReportAsync(bool alreadySeeded, CancellationToken ct)
    {
        var retired = await db.Employees.SingleAsync(e => e.EmployeeCode == "T07-RETIRED", ct);
        return new(alreadySeeded,
            await db.Employees.CountAsync(e => e.EmployeeCode.StartsWith("T07-"), ct),
            await db.ConstructionTeams.Where(t => t.Name.StartsWith(Prefix)).Select(t => t.Name).OrderBy(n => n).ToListAsync(ct),
            await db.Tasks.Where(t => t.Title == HandoverTask).Select(t => t.Id).SingleAsync(ct),
            retired.Id,
            await db.Employees.Where(e => e.EmployeeCode == "T07-LOCKED").Select(e => e.Id).SingleAsync(ct),
            new(retired.Id,
                await db.TaskAssignments.CountAsync(a => a.UserId == retired.UserId &&
                    (a.Task.Status == WorkStatus.Pending || a.Task.Status == WorkStatus.InProgress), ct),
                await db.EquipmentAssignments.CountAsync(a => a.AssignedToId == retired.UserId && a.ReturnedAt == null, ct),
                await db.Incidents.CountAsync(i => i.AssignedToId == retired.UserId &&
                    i.Status != IncidentStatus.Resolved && i.Status != IncidentStatus.Closed, ct),
                await db.ConstructionTeams.CountAsync(t => t.Name == Prefix + "Đội bàn giao" && t.LeaderId == null, ct)));
    }

    private static void Require<T>(HrResult<T> result)
    {
        if (!result.Succeeded) throw new InvalidOperationException("Seed TASK-07: " + result.Error);
    }
}

public sealed record Task07SeedReport(bool AlreadySeeded, int Employees, IReadOnlyList<string> Teams,
    int HandoverTaskId, int RetiredEmployeeId, int LockedEmployeeId, EmployeeSaveWarning HandoverWarning);
