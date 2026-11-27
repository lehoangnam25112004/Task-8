using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.Services;
using ConstructionProjectManagement.ViewModels;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Task = System.Threading.Tasks.Task;

namespace ConstructionProjectManagement.Data;

public sealed class Task09TestDataSeeder(
    ApplicationDbContext db, UserManager<ApplicationUser> users, IWebHostEnvironment environment)
{
    public const string Marker = "TASK09-UI-SEED-V1";
    public const string Prefix = "[TASK09] ";

    public static readonly (string Key, string[] Roles)[] Accounts =
    [
        ("admin", ["Admin"]), ("director", ["Project Director"]), ("manager", ["Project Manager"]),
        ("site", ["Site Manager"]), ("engineer", ["Supervising Engineer"]), ("worker", ["Worker"]),
        ("materials", ["Materials Staff"]), ("client", ["Client Representative"]),
        ("multi", ["Admin", "Client Representative"]), ("mismatch", ["Client Representative"]),
        ("outside", ["Worker"]), ("retired", ["Worker"]), ("left", ["Worker"])
    ];

    public static string UserId(string key) => "task09-" + key;
    public static string Email(string key) => key + ".task09@example.invalid";

    public async Task<bool> SeedAsync(string password, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(password))
            throw new InvalidOperationException("Cần TASK09_FAKE_PASSWORD; không lưu mật khẩu trong mã nguồn.");
        if ((await db.Database.GetPendingMigrationsAsync(ct)).Any() || db.Database.HasPendingModelChanges())
            throw new InvalidOperationException("Schema chưa được nâng cấp đầy đủ.");
        if (await db.HrAuditLogs.AnyAsync(a => a.EntityType == "Task09Seed" &&
            a.Action == "SeedCompleted" && a.Detail == Marker, ct))
        {
            await VerifyCredentialsAsync(password);
            return true;
        }

        var roles = await db.Roles.Select(r => r.Name).ToListAsync(ct);
        if (RoleNames.All.Any(role => !roles.Contains(role)))
            throw new InvalidOperationException("Thiếu role Identity chuẩn.");
        var primary = await db.Projects.SingleOrDefaultAsync(p => p.ProjectCode == "TASK08-A", ct);
        var outside = await db.Projects.SingleOrDefaultAsync(p => p.ProjectCode == "FAKE-TASK03-P01", ct);
        if (primary is null || outside is null || !TaskAccess.IsWritable(primary) || !TaskAccess.IsWritable(outside) ||
            string.IsNullOrWhiteSpace(primary.ClientName))
            throw new InvalidOperationException("Thiếu dự án TASK08-A hoặc FAKE-TASK03-P01 đang mở với chủ đầu tư hợp lệ.");
        var mainTask = await db.Tasks.Where(t => t.ProjectId == primary.Id &&
            t.Status != Models.TaskStatus.Cancelled && t.WorkItemId != null).OrderBy(t => t.Id).FirstOrDefaultAsync(ct);
        var outsideTask = await db.Tasks.Where(t => t.ProjectId == outside.Id &&
            t.Status != Models.TaskStatus.Cancelled).OrderBy(t => t.Id).FirstOrDefaultAsync(ct);
        if (mainTask is null || outsideTask is null ||
            !await db.ConstructionTeams.AnyAsync(t => t.ProjectId == primary.Id && t.IsActive, ct) ||
            !await db.Materials.AnyAsync(m => m.MaterialCode == "TASK08-CEMENT" && m.IsActive, ct))
            throw new InvalidOperationException("Thiếu công việc/WBS, đội thi công hoặc vật tư TASK08 cần thiết.");
        var departmentNames = new[] { "Ban Giám đốc", "Phòng Quản lý Dự án",
            "Phòng Kỹ thuật - Thi công", "Phòng Vật tư - Thiết bị" };
        var departments = await db.Departments.Where(d => d.IsActive && departmentNames.Contains(d.Name))
            .ToDictionaryAsync(d => d.Name, d => d.Id, ct);
        if (departmentNames.Any(name => !departments.ContainsKey(name)))
            throw new InvalidOperationException("Thiếu phòng ban hoạt động cần thiết cho tài khoản TASK09.");
        var codes = await db.Equipment.Select(e => e.EquipmentCode).ToListAsync(ct);
        if (codes.Any(code => code.Trim().ToUpperInvariant().StartsWith("TASK09-", StringComparison.Ordinal)) ||
            await db.Projects.AnyAsync(p => p.ProjectCode.StartsWith("TASK09-"), ct) ||
            await db.Users.AnyAsync(u => u.Id.StartsWith("task09-") ||
                (u.NormalizedEmail != null && u.NormalizedEmail.EndsWith(".TASK09@EXAMPLE.INVALID")), ct) ||
            await db.Employees.AnyAsync(e => e.EmployeeCode.StartsWith("TASK09-"), ct))
            throw new InvalidOperationException("Dữ liệu TASK09 đã tồn tại nhưng không có marker hoàn tất; không tự ghi đè.");

        foreach (var (key, accountRoles) in Accounts)
        {
            var user = new ApplicationUser
            {
                Id = UserId(key), UserName = Email(key), Email = Email(key), EmailConfirmed = true,
                FullName = Prefix + key, IsActive = true,
                OrganizationName = key == "mismatch" ? Prefix + "Tổ chức không khớp" :
                    key is "client" or "multi" ? primary.ClientName : null
            };
            Require(await users.CreateAsync(user, password));
            Require(await users.AddToRolesAsync(user, accountRoles));
        }
        await VerifyCredentialsAsync(password);
        var employees = new EmployeeService(db);
        foreach (var (key, _) in Accounts)
        {
            var departmentName = key switch
            {
                "admin" or "director" => "Ban Giám đốc",
                "manager" => "Phòng Quản lý Dự án",
                "materials" => "Phòng Vật tư - Thiết bị",
                _ => "Phòng Kỹ thuật - Thi công"
            };
            Require(await employees.SaveAsync(new Employee
            {
                EmployeeCode = "TASK09-" + key.ToUpperInvariant(), UserId = UserId(key),
                DepartmentId = key is "client" or "multi" or "mismatch" ? null : departments[departmentName],
                Position = Prefix + key, HireDate = DateTime.UtcNow.Date
            }, UserId("admin"), ct));
        }
        foreach (var (key, _) in Accounts.Where(a => a.Key != "outside"))
            await AddMemberAsync(primary.Id, key, ct);
        await AddMemberAsync(outside.Id, "outside", ct);

        var teamService = new TeamService(db);
        var teamResult = await teamService.SaveTeamAsync(new()
        {
            Name = Prefix + "Đội thiết bị", ProjectId = primary.Id,
            Description = Prefix + "Đội phục vụ bàn giao thiết bị."
        }, UserId("admin"), ct);
        var teamId = Require(teamResult);
        foreach (var key in new[] { "site", "worker" })
        {
            var employeeId = await db.Employees.Where(e => e.UserId == UserId(key)).Select(e => e.Id).SingleAsync(ct);
            Require(await teamService.AddMemberAsync(new()
                { TeamId = teamId, EmployeeId = employeeId, RoleInTeam = Prefix + key }, UserId("admin"), ct));
        }
        var teamForm = Require(await teamService.GetFormAsync(teamId, UserId("admin"), ct));
        teamForm.Form.LeaderId = await db.Employees.Where(e => e.UserId == UserId("site")).Select(e => e.Id).SingleAsync(ct);
        Require(await teamService.SaveTeamAsync(teamForm.Form, UserId("admin"), ct));

        var actor = await EquipmentActorContext.LoadAsync(db, UserId("admin"), ct)
            ?? throw new InvalidOperationException("Không tải được actor TASK09.");
        var equipment = new EquipmentService(db);
        async Task<int> CreateAsync(string suffix, EquipmentStatus status = EquipmentStatus.Available)
        {
            return Require(await equipment.SaveAsync(new EquipmentEditViewModel
            {
                EquipmentCode = "TASK09-" + suffix, Name = Prefix + suffix, Category = Prefix + "Thiết bị",
                Status = status, IsActive = true
            }, actor, ct));
        }
        async Task<int> AssignAsync(int id, int projectId, int? taskId, string receiver)
        {
            return Require(await equipment.AssignAsync(new EquipmentAssignmentViewModel
            {
                EquipmentId = id, ProjectId = projectId, TaskId = taskId, AssignedToId = UserId(receiver),
                HandoverCondition = EquipmentCondition.Good, Notes = Prefix + "Bàn giao mẫu"
            }, actor, ct));
        }
        async Task ReturnAsync(int id, EquipmentCondition condition)
        {
            Require(await equipment.ReturnAsync(new EquipmentReturnViewModel
                { AssignmentId = id, ReturnCondition = condition, ReturnNotes = Prefix + condition }, actor, ct));
        }

        await CreateAsync("AVAILABLE");
        await CreateAsync("LOST", EquipmentStatus.Lost);
        await CreateAsync("DECOMMISSIONED", EquipmentStatus.Decommissioned);
        var active = await CreateAsync("INUSE");
        await AssignAsync(active, primary.Id, mainTask.Id, "worker");
        foreach (var (suffix, condition) in new[]
        {
            ("RETURN-GOOD", EquipmentCondition.Good), ("RETURN-NEEDS", EquipmentCondition.NeedsMaintenance),
            ("RETURN-DAMAGED", EquipmentCondition.Damaged), ("RETURN-MISSING", EquipmentCondition.MissingParts)
        })
        {
            var id = await CreateAsync(suffix);
            await ReturnAsync(await AssignAsync(id, primary.Id, mainTask.Id, "worker"), condition);
            if (condition == EquipmentCondition.NeedsMaintenance)
                Require(await equipment.LogMaintenanceAsync(new EquipmentMaintenanceViewModel
                {
                    EquipmentId = id, ProjectId = primary.Id, MaintenanceType = "Periodic",
                    PerformedAt = DateTime.Today, StatusAfter = EquipmentStatus.Maintenance,
                    Cost = 125000m, VendorOrAssignee = Prefix + "Tổ bảo trì", Notes = Prefix + "Đang bảo trì"
                }, actor, ct));
        }
        var shared = await CreateAsync("SHARED");
        await ReturnAsync(await AssignAsync(shared, primary.Id, mainTask.Id, "worker"), EquipmentCondition.Good);
        await ReturnAsync(await AssignAsync(shared, outside.Id, outsideTask.Id, "outside"), EquipmentCondition.Good);
        var logs = new ConstructionLogService(db, environment);
        foreach (var project in new[] { primary, outside })
        {
            var saved = await logs.SaveAsync(new ConstructionLogEditViewModel
            {
                ProjectId = project.Id, Weather = "Nắng", WorkPerformed = Prefix + "Nhật ký thiết bị " + project.ProjectCode,
                EquipmentUsed = Prefix + "Mô tả thiết bị dạng văn bản", EquipmentId = shared
            }, UserId("admin"), ct);
            if (!saved.Succeeded) throw new InvalidOperationException(saved.Error);
        }

        var retiredEquipment = await CreateAsync("RETIRED");
        await AssignAsync(retiredEquipment, primary.Id, mainTask.Id, "retired");
        var retired = await db.Employees.AsNoTracking().SingleAsync(e => e.UserId == UserId("retired"), ct);
        retired.IsActive = false;
        var warning = Require(await employees.SaveAsync(retired, UserId("admin"), ct));
        if (warning.Equipment < 1) throw new InvalidOperationException("Thiếu cảnh báo thiết bị khi nghỉ việc.");
        var leftEquipment = await CreateAsync("LEFT");
        await AssignAsync(leftEquipment, primary.Id, mainTask.Id, "left");
        var memberId = await db.ProjectMembers.Where(m => m.ProjectId == primary.Id && m.UserId == UserId("left"))
            .Select(m => m.Id).SingleAsync(ct);
        Require(await new ProjectService(db).EndMembershipAsync(primary.Id, memberId, ct));

        foreach (var (suffix, status) in new[] { ("COMPLETE", ProjectStatus.Completed), ("CANCELLED", ProjectStatus.Cancelled) })
        {
            var projectService = new ProjectService(db);
            var created = await projectService.CreateAsync(new Project
            {
                ProjectCode = "TASK09-" + suffix, Name = Prefix + "Dự án " + suffix,
                ClientName = primary.ClientName, StartDate = DateTime.UtcNow.Date,
                ExpectedEndDate = DateTime.UtcNow.Date.AddMonths(1), Status = ProjectStatus.InProgress
            }, UserId("manager"), Prefix + "Dự án thử nghiệm", ct);
            if (!created.Succeeded) throw new InvalidOperationException(created.Error);
            var project = created.Project!;
            var id = await CreateAsync(suffix);
            await AssignAsync(id, project.Id, null, "worker");
            Require(await projectService.UpdateAsync(new Project
            {
                Id = project.Id, ProjectCode = project.ProjectCode, Name = project.Name,
                ClientName = project.ClientName, Location = project.Location, Budget = project.Budget,
                StartDate = project.StartDate, ExpectedEndDate = project.ExpectedEndDate, Status = status
            }, project.ProjectManagerId, null, ct));
        }

        db.HrAuditLogs.Add(new HrAuditLog
        {
            EntityType = "Task09Seed", EntityId = active, Action = "SeedCompleted",
            PerformedByUserId = UserId("admin"), Detail = Marker
        });
        await db.SaveChangesAsync(ct);
        return false;
    }

    private async Task AddMemberAsync(int projectId, string key, CancellationToken ct)
    {
        var employee = await db.Employees.SingleAsync(e => e.UserId == UserId(key), ct);
        var projectRole = key switch
        {
            "manager" => ProjectRoleCode.DeputyProjectManager,
            "site" => ProjectRoleCode.SiteManager,
            "engineer" => ProjectRoleCode.SupervisingEngineer,
            _ => null
        };
        if (projectRole is not null)
        {
            Require(await new ProjectService(db).AddProjectMemberAsync(projectId, employee.Id, [projectRole], ct));
            return;
        }
        db.ProjectMembers.Add(new ProjectMember
        {
            ProjectId = projectId, UserId = employee.UserId, EmployeeId = employee.Id,
            AssignmentRole = Prefix + key, IsActive = true
        });
        await db.SaveChangesAsync(ct);
    }

    private async Task VerifyCredentialsAsync(string password)
    {
        foreach (var (key, expectedRoles) in Accounts)
        {
            var user = await users.FindByIdAsync(UserId(key))
                ?? throw new InvalidOperationException("Thiếu tài khoản TASK09: " + key);
            if (!user.IsActive || (user.LockoutEnd.HasValue && user.LockoutEnd > DateTimeOffset.UtcNow) ||
                user.PasswordHash is null ||
                users.PasswordHasher.VerifyHashedPassword(user, user.PasswordHash, password) == PasswordVerificationResult.Failed ||
                !(await users.GetRolesAsync(user)).OrderBy(r => r, StringComparer.Ordinal)
                    .SequenceEqual(expectedRoles.OrderBy(r => r, StringComparer.Ordinal)))
                throw new InvalidOperationException("Tài khoản, mật khẩu hoặc quyền TASK09 đã thay đổi: " + key);
        }
    }

    private static void Require(IdentityResult result)
    {
        if (!result.Succeeded) throw new InvalidOperationException(string.Join("; ", result.Errors.Select(e => e.Description)));
    }
    private static void Require((bool Succeeded, string? Error) result)
    {
        if (!result.Succeeded) throw new InvalidOperationException(result.Error);
    }
    private static T Require<T>(HrResult<T> result)
    {
        if (!result.Succeeded) throw new InvalidOperationException(result.Error);
        return result.Value!;
    }
}
