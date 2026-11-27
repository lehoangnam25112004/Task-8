using System.Text.Json;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.Services;
using ConstructionProjectManagement.ViewModels;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Task = System.Threading.Tasks.Task;
using WorkTask = ConstructionProjectManagement.Models.Task;
using WorkStatus = ConstructionProjectManagement.Models.TaskStatus;

namespace ConstructionProjectManagement.Data;

public sealed class Task08TestDataSeeder(ApplicationDbContext db, UserManager<ApplicationUser> users)
{
    public const string Marker = "TASK08-LINKED-SEED-V1";
    public const string Prefix = "[TASK08] ";
    public static readonly (string Key, string Role)[] Accounts =
    [
        ("admin", "Admin"), ("director", "Project Director"), ("manager", "Project Manager"),
        ("site", "Site Manager"), ("engineer", "Supervising Engineer"), ("worker", "Worker"),
        ("materials", "Materials Staff"), ("client", "Client Representative")
    ];
    private static readonly (string Code, string Name, string Unit, decimal Stock, bool Active)[] Catalog =
    [
        ("TASK08-CEMENT", Prefix + "Xi măng PCB40", "bao", 200m, true),
        ("TASK08-STEEL", Prefix + "Thép D16", "kg", 1000m, true),
        ("TASK08-SAND", Prefix + "Cát bê tông", "m3", 10m, true),
        ("TASK08-INACTIVE", Prefix + "Gạch mẫu ngừng hoạt động", "viên", 0m, false)
    ];

    public static string UserId(string key) => "task08-" + key;
    public static string Email(string key) => key + ".task08@example.invalid";

    public async Task ValidatePrerequisitesAsync(CancellationToken ct = default)
    {
        var roles = await db.Roles.Select(role => role.Name).ToListAsync(ct);
        if (RoleNames.All.Any(role => !roles.Contains(role)))
            throw new InvalidOperationException("Thiếu role Identity chuẩn; dừng trước khi ghi.");
        var project = await db.Projects.AsNoTracking().SingleOrDefaultAsync(p => p.ProjectCode == "T05F26-A", ct);
        if (project is null || !TaskAccess.IsWritable(project) ||
            !await db.Tasks.AnyAsync(t => t.ProjectId == project.Id && t.WorkItemId != null, ct) ||
            !await db.ConstructionTeams.AnyAsync(t => t.ProjectId == project.Id && t.Name == "[TASK07] Đội thi công A" && t.IsActive, ct) ||
            !await db.ConstructionLogs.AnyAsync(l => l.ProjectId == project.Id && l.WorkPerformed == "[TASK07] Nhật ký đội thi công A", ct))
            throw new InvalidOperationException("Thiếu dự án mở/công việc WBS/đội/nhật ký TASK07 tại T05F26-A; cần hỏi lại người dùng.");
        if (!await db.Projects.AnyAsync(p => p.ProjectCode == "FAKE-TASK03-P01" &&
                !p.IsArchived && p.Status != ProjectStatus.Completed && p.Status != ProjectStatus.Cancelled, ct) ||
            !await db.Tasks.AnyAsync(t => t.Project.ProjectCode == "FAKE-TASK03-P01", ct))
            throw new InvalidOperationException("Thiếu dự án/công việc TASK03 ngoài scope.");
        foreach (var name in new[] { "Phòng Kỹ thuật - Thi công", "Phòng Vật tư - Thiết bị" })
            if (!await db.Departments.AnyAsync(d => d.Name == name && d.IsActive, ct))
                throw new InvalidOperationException("Thiếu phòng ban hoạt động: " + name);
        foreach (var account in Accounts)
        {
            var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(u =>
                u.Id == UserId(account.Key) || u.NormalizedEmail == Email(account.Key).ToUpperInvariant() ||
                u.NormalizedUserName == Email(account.Key).ToUpperInvariant(), ct);
            if (user is not null && (user.Id != UserId(account.Key) || user.Email != Email(account.Key) ||
                    user.FullName != Prefix + account.Role))
                throw new InvalidOperationException("Trùng định danh tài khoản TASK08: " + account.Key);
            var code = "TASK08-" + account.Key.ToUpperInvariant();
            var employee = await db.Employees.AsNoTracking().SingleOrDefaultAsync(e =>
                e.UserId == UserId(account.Key) || e.EmployeeCode == code, ct);
            if (employee is not null && (employee.UserId != UserId(account.Key) ||
                    employee.EmployeeCode != code || !employee.IsActive))
                throw new InvalidOperationException("Trùng hồ sơ nhân viên TASK08: " + account.Key);
        }
        foreach (var (code, name) in new[] { ("TASK08-A", "Dự án cấp phát vật tư"),
                     ("TASK08-COMPLETE", "Dự án chỉ đọc COMPLETE"), ("TASK08-CANCELLED", "Dự án chỉ đọc CANCELLED") })
        {
            var existing = await db.Projects.AsNoTracking().SingleOrDefaultAsync(p => p.ProjectCode == code, ct);
            if (existing is not null && (existing.Name != Prefix + name || existing.IsArchived ||
                    existing.ProjectManagerId != UserId("manager")))
                throw new InvalidOperationException("Trùng dự án TASK08 không thuộc seed: " + code);
        }
        foreach (var item in Catalog)
        {
            var material = await db.Materials.AsNoTracking().SingleOrDefaultAsync(m =>
                m.MaterialCode == item.Code || m.NormalizedName == HrText.NormalizeName(item.Name), ct);
            if (material is not null && (material.MaterialCode != item.Code || material.Name != item.Name ||
                    !await db.MaterialAuditLogs.AnyAsync(a => a.EntityType == "Material" && a.EntityId == material.Id &&
                        a.Action == "CreateMaterial" && a.PerformedByUserId == UserId("materials"), ct)))
                throw new InvalidOperationException("Trùng mã/tên vật tư TASK08 không thuộc seed.");
        }
    }

    public async Task<Task08SeedReport> SeedAsync(string password, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(password))
            throw new InvalidOperationException("Cần mật khẩu tạm qua TASK08_FAKE_PASSWORD; không lưu mật khẩu vào source.");
        if ((await db.Database.GetPendingMigrationsAsync(ct)).Any() || db.Database.HasPendingModelChanges())
            throw new InvalidOperationException("Cần nâng cấp schema đã kiểm chứng trước khi seed.");
        if (await db.MaterialAuditLogs.AnyAsync(a => a.EntityType == "Task08Seed" &&
                a.Action == "SeedCompleted" && a.Detail == Marker, ct))
        {
            await VerifyCredentialsAsync(password);
            return await ReportAsync(true, ct);
        }
        await ValidatePrerequisitesAsync(ct);
        foreach (var account in Accounts)
        {
            var user = await users.FindByIdAsync(UserId(account.Key));
            if (user is null)
            {
                user = new ApplicationUser
                {
                    Id = UserId(account.Key), UserName = Email(account.Key), Email = Email(account.Key),
                    FullName = Prefix + account.Role, EmailConfirmed = true, IsActive = true,
                    OrganizationName = account.Key == "client" ? Prefix + "Chủ đầu tư mẫu" : null
                };
                Require(await users.CreateAsync(user, password));
            }
            if (!user.IsActive || (user.LockoutEnd.HasValue && user.LockoutEnd > DateTimeOffset.UtcNow))
                throw new InvalidOperationException("Tài khoản TASK08 đã khóa; không tự kích hoạt lại.");
            var existingRoles = await users.GetRolesAsync(user);
            if (existingRoles.Any(role => role != account.Role))
                throw new InvalidOperationException("Tài khoản TASK08 không còn đơn vai trò; không tự sửa quyền.");
            if (!existingRoles.Contains(account.Role)) Require(await users.AddToRoleAsync(user, account.Role));
        }
        await VerifyCredentialsAsync(password);
        var employees = new EmployeeService(db);
        foreach (var account in Accounts)
        {
            var code = "TASK08-" + account.Key.ToUpperInvariant();
            var existing = await db.Employees.SingleOrDefaultAsync(e =>
                e.UserId == UserId(account.Key) || e.EmployeeCode == code, ct);
            if (existing is not null)
            {
                if (existing.UserId != UserId(account.Key) || existing.EmployeeCode != code || !existing.IsActive)
                    throw new InvalidOperationException("Hồ sơ TASK08 xung đột; không ghi đè.");
                continue;
            }
            var departmentName = account.Key == "materials" ? "Phòng Vật tư - Thiết bị" : "Phòng Kỹ thuật - Thi công";
            var department = await db.Departments.SingleAsync(d => d.Name == departmentName && d.IsActive, ct);
            var result = await employees.SaveAsync(new Employee
            {
                EmployeeCode = code, UserId = UserId(account.Key),
                DepartmentId = account.Key == "client" ? null : department.Id,
                Position = Prefix + account.Role, HireDate = DateTime.UtcNow.Date
            }, UserId("admin"), ct);
            if (!result.Succeeded) throw new InvalidOperationException(result.Error);
        }
        var primary = await EnsureProjectAsync("TASK08-A", "Dự án cấp phát vật tư", ct);
        foreach (var account in Accounts.Where(a => a.Key != "manager"))
            await EnsureMembershipAsync(primary.Id, account.Key,
                account.Key == "site" ? ProjectRoleCode.SiteManager :
                account.Key == "engineer" ? ProjectRoleCode.SupervisingEngineer : null, ct);
        var linked = await db.Projects.SingleAsync(p => p.ProjectCode == "T05F26-A", ct);
        await EnsureMembershipAsync(linked.Id, "materials", null, ct);
        await EnsureMembershipAsync(linked.Id, "manager", ProjectRoleCode.DeputyProjectManager, ct);
        var task = await EnsureTaskAsync(primary, true, ct);
        await EnsureTeamAsync(primary.Id, ct);

        var materials = new MaterialService(db);
        foreach (var item in Catalog)
            if (!await db.Materials.AnyAsync(m => m.MaterialCode == item.Code, ct))
                Require(await materials.SaveMaterialAsync(new()
                {
                    MaterialCode = item.Code, Name = item.Name, Unit = item.Unit, CurrentStock = item.Stock,
                    IsActive = item.Active, OpeningProjectId = primary.Id
                }, UserId("materials"), ct));
        var cement = await db.Materials.Where(m => m.MaterialCode == "TASK08-CEMENT").Select(m => m.Id).SingleAsync(ct);
        var steel = await db.Materials.Where(m => m.MaterialCode == "TASK08-STEEL").Select(m => m.Id).SingleAsync(ct);
        var sand = await db.Materials.Where(m => m.MaterialCode == "TASK08-SAND").Select(m => m.Id).SingleAsync(ct);

        await RequestAsync("PENDING-SITE", primary.Id, task.Id, "site", MaterialRequestStatus.Pending, cement, 10.5m, steel, 20m);
        await RequestAsync("PENDING-ENGINEER", primary.Id, task.Id, "engineer", MaterialRequestStatus.Pending, sand, 1.125m, cement, 2m);
        foreach (var key in new[] { "manager", "admin", "director", "materials" })
            await RequestAsync("SELF-" + key.ToUpperInvariant(), primary.Id, task.Id, key, MaterialRequestStatus.Pending, cement, 2m, steel, 4m);
        await RequestAsync("APPROVED", primary.Id, task.Id, "site", MaterialRequestStatus.Approved, cement, 10m, steel, 50m);
        await RequestAsync("REJECTED", primary.Id, task.Id, "engineer", MaterialRequestStatus.Rejected, sand, 0.5m, cement, 3m);
        await RequestAsync("ISSUED", primary.Id, task.Id, "site", MaterialRequestStatus.Issued, cement, 5m, steel, 25m);
        await RequestAsync("SHORTAGE", primary.Id, task.Id, "site", MaterialRequestStatus.Approved, cement, 1m, steel, 2000m);
        var linkedTask = await db.Tasks.Where(t => t.ProjectId == linked.Id && t.WorkItemId != null)
            .OrderBy(t => t.Id).FirstAsync(ct);
        await RequestAsync("LINK-TASK07", linked.Id, linkedTask.Id, "materials", MaterialRequestStatus.Issued, cement, 2m, sand, 0.25m, "admin");
        var outside = await db.Projects.SingleAsync(p => p.ProjectCode == "FAKE-TASK03-P01", ct);
        var outsideTask = await db.Tasks.Where(t => t.ProjectId == outside.Id).OrderBy(t => t.Id).FirstAsync(ct);
        await RequestAsync("OUTSIDE", outside.Id, outsideTask.Id, "admin", MaterialRequestStatus.Pending, cement, 1m, steel, 1m);

        foreach (var state in new[] { ProjectStatus.Completed, ProjectStatus.Cancelled })
        {
            var suffix = state == ProjectStatus.Completed ? "COMPLETE" : "CANCELLED";
            var project = await EnsureProjectAsync("TASK08-" + suffix, "Dự án chỉ đọc " + suffix, ct);
            if (project.Status == state) continue;
            await EnsureMembershipAsync(project.Id, "materials", null, ct);
            await EnsureMembershipAsync(project.Id, "worker", null, ct);
            var closedTask = await EnsureTaskAsync(project, false, ct);
            await RequestAsync(suffix + "-PENDING", project.Id, closedTask.Id, "materials",
                MaterialRequestStatus.Pending, cement, 1m, steel, 2m);
            await RequestAsync(suffix + "-APPROVED", project.Id, closedTask.Id, "materials",
                MaterialRequestStatus.Approved, cement, 1m, steel, 2m, "admin");
            var taskState = state == ProjectStatus.Completed ? WorkStatus.Completed : WorkStatus.Cancelled;
            if (state == ProjectStatus.Completed && closedTask.Status == WorkStatus.Assigned)
                Require(await new ProgressService(db).UpdateAsync(closedTask.Id, 10m, WorkStatus.InProgress,
                    null, UserId("manager"), ["Project Manager"], ct, concurrencyStamp: closedTask.ConcurrencyStamp));
            if (closedTask.Status != taskState)
                Require(await new ProgressService(db).UpdateAsync(closedTask.Id,
                    state == ProjectStatus.Completed ? 100m : 0m, taskState, null,
                    UserId("manager"), ["Project Manager"], ct, concurrencyStamp: closedTask.ConcurrencyStamp,
                    reason: Prefix + "Đóng công việc mẫu trước khi đóng dự án mới."));
            Require(await new ProjectService(db).UpdateAsync(new Project
            {
                Id = project.Id, ProjectCode = project.ProjectCode, Name = project.Name,
                Location = project.Location, ClientName = project.ClientName, Budget = project.Budget,
                StartDate = project.StartDate, ExpectedEndDate = project.ExpectedEndDate, Status = state
            }, project.ProjectManagerId, null, ct));
        }
        db.MaterialAuditLogs.Add(new MaterialAuditLog
        {
            EntityType = "Task08Seed", EntityId = cement, Action = "SeedCompleted",
            PerformedByUserId = UserId("admin"), ProjectId = primary.Id, Detail = Marker
        });
        await db.SaveChangesAsync(ct);
        return await ReportAsync(false, ct);

        async Task RequestAsync(string code, int projectId, int taskId, string author,
            MaterialRequestStatus target, int firstId, decimal firstQty, int secondId, decimal secondQty,
            string reviewer = "manager")
        {
            var note = Prefix + code;
            var request = await db.MaterialRequests.SingleOrDefaultAsync(r => r.Notes == note, ct);
            if (request is null)
            {
                Require(await materials.CreateRequestAsync(new()
                {
                    ProjectId = projectId, TaskId = taskId, Notes = note,
                    Items = [new() { MaterialId = firstId, QuantityRequested = firstQty },
                        new() { MaterialId = secondId, QuantityRequested = secondQty }]
                }, UserId(author), ct));
                request = await db.MaterialRequests.SingleAsync(r => r.Notes == note, ct);
            }
            if (request.ProjectId != projectId || request.TaskId != taskId || request.RequestedById != UserId(author))
                throw new InvalidOperationException("Phiếu TASK08 xung đột: " + code);
            var lines = await db.MaterialRequestItems.Where(i => i.MaterialRequestId == request.Id).ToListAsync(ct);
            if (lines.Count != 2 || !lines.Any(i => i.MaterialId == firstId && i.QuantityRequested == firstQty) ||
                !lines.Any(i => i.MaterialId == secondId && i.QuantityRequested == secondQty))
                throw new InvalidOperationException("Dòng phiếu TASK08 đã thay đổi; không tự ghi đè: " + code);
            if (request.Status == target) return;
            if (request.Status == MaterialRequestStatus.Pending && target != MaterialRequestStatus.Pending)
                Require(await materials.SetRequestStatusAsync(request.Id,
                    target == MaterialRequestStatus.Rejected ? target : MaterialRequestStatus.Approved,
                    UserId(reviewer), request.ConcurrencyStamp, Prefix + "Từ chối do không phù hợp kế hoạch cấp phát.", ct));
            if (target == MaterialRequestStatus.Issued)
            {
                var team = code == "LINK-TASK07" ? "[TASK07] Đội thi công A" : Prefix + "Đội cấp phát";
                Require(await materials.IssueRequestAsync(request.Id, UserId("materials"), new()
                {
                    ConcurrencyStamp = request.ConcurrencyStamp, ReceiverName = team,
                    HandoverNote = Prefix + "Bàn giao thực tế qua nghiệp vụ, không cập nhật tiến độ/chi phí.",
                    DocumentReference = code == "LINK-TASK07"
                        ? "T05F26-A / [TASK07] Nhật ký đội thi công A / đối chiếu TASK03"
                        : "TASK08-BB-" + code
                }, ct));
            }
            if (request.Status != target)
                throw new InvalidOperationException("Trạng thái phiếu TASK08 không đúng kế hoạch; không tự đặt lại: " + code);
        }
    }

    private async Task VerifyCredentialsAsync(string password)
    {
        foreach (var account in Accounts)
        {
            var user = await users.FindByIdAsync(UserId(account.Key))
                ?? throw new InvalidOperationException("Thiếu tài khoản TASK08.");
            if (!user.IsActive || (user.LockoutEnd.HasValue && user.LockoutEnd > DateTimeOffset.UtcNow) ||
                user.PasswordHash is null || users.PasswordHasher.VerifyHashedPassword(user, user.PasswordHash, password)
                    == PasswordVerificationResult.Failed ||
                !(await users.GetRolesAsync(user)).SequenceEqual([account.Role]))
                throw new InvalidOperationException("Tài khoản/mật khẩu/quyền TASK08 không còn như seed; không reset: " + account.Key);
        }
    }

    private async Task<Project> EnsureProjectAsync(string code, string name, CancellationToken ct)
    {
        var existing = await db.Projects.SingleOrDefaultAsync(p => p.ProjectCode == code, ct);
        if (existing is not null)
        {
            if (existing.Name != Prefix + name || existing.ProjectManagerId != UserId("manager"))
                throw new InvalidOperationException("Dự án TASK08 xung đột: " + code);
            return existing;
        }
        var result = await new ProjectService(db).CreateAsync(new Project
        {
            ProjectCode = code, Name = Prefix + name, Status = ProjectStatus.InProgress,
            StartDate = DateTime.UtcNow.Date, ExpectedEndDate = DateTime.UtcNow.Date.AddMonths(3),
            ClientName = Prefix + "Chủ đầu tư mẫu", Location = "Công trường mẫu TASK08", Budget = 100000000m
        }, UserId("manager"), Prefix + "Bổ nhiệm PM mới, không thay PM dự án cũ.", ct);
        if (!result.Succeeded) throw new InvalidOperationException(result.Error);
        return result.Project!;
    }

    private async Task EnsureMembershipAsync(int projectId, string key, string? roleCode, CancellationToken ct)
    {
        var employee = await db.Employees.SingleAsync(e => e.UserId == UserId(key), ct);
        var member = await db.ProjectMembers.Include(m => m.RoleAssignments)
            .SingleOrDefaultAsync(m => m.ProjectId == projectId && m.UserId == employee.UserId, ct);
        if (member is not null)
        {
            if (!member.IsActive || member.EmployeeId != employee.Id)
                throw new InvalidOperationException("Membership TASK08 xung đột; không tự khôi phục.");
            if (roleCode is null || member.RoleAssignments.Any(a => a.ProjectRoleCode == roleCode && a.EndedAt == null)) return;
        }
        if (roleCode is not null)
            Require(await new ProjectService(db).AddProjectMemberAsync(projectId, employee.Id, [roleCode], ct));
        else
        {
            var project = await db.Projects.SingleAsync(p => p.Id == projectId, ct);
            if (!TaskAccess.IsWritable(project)) throw new InvalidOperationException("Không seed membership vào dự án đóng.");
            db.ProjectMembers.Add(new ProjectMember
            {
                ProjectId = projectId, UserId = employee.UserId, EmployeeId = employee.Id,
                AssignmentRole = Prefix + Accounts.Single(a => a.Key == key).Role,
                IsActive = true, JoinedAt = DateTime.UtcNow
            });
            await db.SaveChangesAsync(ct);
        }
    }

    private async Task<WorkTask> EnsureTaskAsync(Project project, bool field, CancellationToken ct)
    {
        var title = Prefix + "Công việc " + project.ProjectCode;
        var existing = await db.Tasks.SingleOrDefaultAsync(t => t.ProjectId == project.Id && t.Title == title, ct);
        if (existing is not null) return existing;
        var wbs = new WbsService(db);
        var phase = await db.ProjectPhases.SingleOrDefaultAsync(p => p.ProjectId == project.Id && p.Name == Prefix + "Thi công", ct);
        if (phase is null)
        {
            var result = await wbs.CreatePhaseAsync(new()
            {
                ProjectId = project.Id, Name = Prefix + "Thi công", SequenceOrder = 1
            }, UserId("manager"), ["Project Manager"], ct);
            if (!result.Succeeded) throw new InvalidOperationException(result.Error);
            phase = result.Value!;
        }
        var item = await db.WorkItems.SingleOrDefaultAsync(w => w.ProjectId == project.Id && w.WbsCode == "TASK08.1", ct);
        if (item is null)
        {
            var result = await wbs.CreateWorkItemAsync(new()
            {
                ProjectId = project.Id, ProjectPhaseId = phase.Id, WbsCode = "TASK08.1",
                Name = Prefix + "Hạng mục cấp phát vật tư", SequenceOrder = 1
            }, UserId("manager"), ["Project Manager"], ct);
            if (!result.Succeeded) throw new InvalidOperationException(result.Error);
            item = result.Value!;
        }
        var created = await new TaskService(db, wbs).CreateAsync(new WorkTask
        {
            ProjectId = project.Id, WorkItemId = item.Id, Title = title,
            PlannedStartDate = project.StartDate, PlannedEndDate = project.StartDate.AddDays(14),
            Status = WorkStatus.Assigned
        }, field ? [UserId("worker"), UserId("engineer")] : [UserId("worker")],
            UserId("manager"), false, ["Project Manager"], ct);
        if (!created.Succeeded) throw new InvalidOperationException(created.Error);
        return created.Task!;
    }

    private async Task EnsureTeamAsync(int projectId, CancellationToken ct)
    {
        var service = new TeamService(db);
        var name = Prefix + "Đội cấp phát";
        var team = await db.ConstructionTeams.SingleOrDefaultAsync(t => t.ProjectId == projectId && t.Name == name, ct);
        if (team is null)
        {
            var saved = await service.SaveTeamAsync(new() { Name = name, ProjectId = projectId,
                Description = Prefix + "Đội mới, không thay đổi đội TASK07." }, UserId("admin"), ct);
            if (!saved.Succeeded) throw new InvalidOperationException(saved.Error);
            team = await db.ConstructionTeams.SingleAsync(t => t.Id == saved.Value, ct);
        }
        foreach (var key in new[] { "site", "engineer", "worker" })
        {
            var person = await db.Employees.SingleAsync(e => e.UserId == UserId(key), ct);
            if (!await db.TeamMembers.AnyAsync(m => m.TeamId == team.Id && m.EmployeeId == person.Id && m.IsActive, ct))
            {
                var result = await service.AddMemberAsync(new() { TeamId = team.Id, EmployeeId = person.Id,
                    RoleInTeam = Prefix + key }, UserId("admin"), ct);
                if (!result.Succeeded) throw new InvalidOperationException(result.Error);
            }
        }
        var leader = await db.Employees.SingleAsync(e => e.UserId == UserId("site"), ct);
        if (team.LeaderId == leader.Id) return;
        var form = await service.GetFormAsync(team.Id, UserId("admin"), ct);
        if (!form.Succeeded) throw new InvalidOperationException(form.Error);
        form.Value!.Form.LeaderId = leader.Id;
        var changed = await service.SaveTeamAsync(form.Value.Form, UserId("admin"), ct);
        if (!changed.Succeeded) throw new InvalidOperationException(changed.Error);
    }

    public async Task<Task08SeedReport> ReportAsync(bool alreadySeeded, CancellationToken ct = default)
    {
        var accounts = new List<Task08AccountReport>();
        foreach (var account in Accounts)
        {
            var memberProjects = await db.ProjectMembers.AsNoTracking().Where(m =>
                m.UserId == UserId(account.Key) && m.IsActive).Select(m => m.Project.ProjectCode).ToArrayAsync(ct);
            accounts.Add(new(Email(account.Key), account.Role, memberProjects));
        }
        var requests = await db.MaterialRequests.AsNoTracking().Include(r => r.Project).Include(r => r.Task)
            .Where(r => r.Notes != null && r.Notes.StartsWith(Prefix)).OrderBy(r => r.Id).ToListAsync(ct);
        var catalog = await db.Materials.AsNoTracking().Where(m => m.MaterialCode.StartsWith("TASK08-"))
            .OrderBy(m => m.Id).Select(m => new Task08MaterialReport(m.Id, m.MaterialCode, m.Name, m.Unit, m.CurrentStock, m.IsActive)).ToArrayAsync(ct);
        return new(alreadySeeded, accounts.ToArray(), catalog, requests.Select(r =>
            new Task08RequestReport(r.Id, r.Notes!, r.Status.ToString(), r.Project.ProjectCode,
                r.TaskId, r.Task?.Title, r.RequestedById)).ToArray());
    }

    private static void Require((bool Succeeded, string? Error) result)
    {
        if (!result.Succeeded) throw new InvalidOperationException(result.Error);
    }
    private static void Require(IdentityResult result)
    {
        if (!result.Succeeded) throw new InvalidOperationException(string.Join("; ", result.Errors.Select(e => e.Description)));
    }
}

public sealed record Task08AccountReport(string Email, string Role, string[] ActiveMembershipProjects);
public sealed record Task08MaterialReport(int Id, string Code, string Name, string Unit, decimal Stock, bool Active);
public sealed record Task08RequestReport(int Id, string Label, string Status, string Project, int? TaskId, string? Task, string CreatorId);
public sealed record Task08SeedReport(bool AlreadySeeded, Task08AccountReport[] Accounts,
    Task08MaterialReport[] Materials, Task08RequestReport[] Requests);
