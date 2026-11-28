using System.Text.Json;
using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TaskEntity = ConstructionProjectManagement.Models.Task;
using TaskStatus = ConstructionProjectManagement.Models.TaskStatus;
using Task = System.Threading.Tasks.Task;

const string sessionId = "bebc9857-c3df-4cc9-854f-61883355604f";
const string projectCode = "PRJ-TASK10-UI";
const string closedCode = "PRJ-TASK10-CLOSED";
const string prefix = "task10seed-";
const string clientOrganization = "[TASK10] Chủ đầu tư UI";
const string evidenceName = "task10-seed-ui-9b1575915e4640b1aa2c7ee6275d6fcf.png";
var accounts = new (string Key, string Label, string[] Roles)[]
{
    ("admin", "Admin", [RoleNames.Admin]),
    ("pd", "Project Director", [RoleNames.ProjectDirector]),
    ("pm", "Project Manager", [RoleNames.ProjectManager]),
    ("sm", "Site Manager", [RoleNames.SiteManager]),
    ("se", "Supervising Engineer", [RoleNames.SupervisingEngineer]),
    ("ms", "Materials Staff", [RoleNames.MaterialsStaff]),
    ("worker", "Worker", [RoleNames.Worker]),
    ("cr", "Client Representative", [RoleNames.ClientRepresentative]),
    ("outside", "Project Manager ngoài dự án", [RoleNames.ProjectManager]),
    ("multi", "Project Manager + Client Representative", [RoleNames.ProjectManager, RoleNames.ClientRepresentative])
};
var logCodes = new[]
{
    "T10-UI-DRAFT", "T10-UI-SUBMITTED-SM", "T10-UI-SUBMITTED-SE", "T10-UI-REVISION",
    "T10-UI-CONFIRMED", "T10-UI-LOCKED", "T10-UI-LEGACY", "T10-UI-LATE", "T10-UI-CLOSED"
};
string UserId(string key) => prefix + key;
string Email(string key) => key + ".task10@example.invalid";

if (args.Length > 1 || (args.Length == 1 && args[0] != "--workspace-test-db"))
    throw new InvalidOperationException("Chỉ chấp nhận tùy chọn --workspace-test-db.");
var password = Environment.GetEnvironmentVariable("TASK10_TEST_PASSWORD");
if (string.IsNullOrWhiteSpace(password))
    throw new InvalidOperationException("Cần đặt TASK10_TEST_PASSWORD trong môi trường; không lưu mật khẩu vào mã.");

var repoRoot = Path.GetFullPath(@"D:\Task 3\Task-2-main");
var databasePath = args.Length == 1
    ? Path.Combine(repoRoot, "ConstructionProjectManagement.Task10Test.db")
    : Path.GetFullPath(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".copilot", "session-state",
        sessionId, "files", "ConstructionProjectManagement.Task10Test.db"));
if (!File.Exists(databasePath) || !File.Exists(Path.Combine(repoRoot, "ConstructionProjectManagement.csproj")))
    throw new InvalidOperationException("Không tìm thấy đúng bản sao DB TASK-10 hoặc workspace.");
for (var current = new FileInfo(databasePath) as FileSystemInfo; current is not null;
     current = current is FileInfo file ? file.Directory : (current as DirectoryInfo)?.Parent)
{
    if ((current.Attributes & FileAttributes.ReparsePoint) != 0)
        throw new InvalidOperationException("Không được seed qua đường dẫn liên kết.");
}
var evidenceDirectory = Path.Combine(repoRoot, "App_Data", "ConstructionLogs");
var evidencePath = Path.Combine(evidenceDirectory, evidenceName);
var connectionString = new SqliteConnectionStringBuilder
{
    DataSource = databasePath,
    Mode = SqliteOpenMode.ReadWrite,
    ForeignKeys = true,
    Pooling = false
}.ToString();
var services = new ServiceCollection();
services.AddLogging();
services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(connectionString));
services.AddIdentityCore<ApplicationUser>(options =>
{
    options.Password.RequireDigit = true;
    options.Password.RequireUppercase = false;
    options.Password.RequireNonAlphanumeric = false;
}).AddRoles<IdentityRole>().AddEntityFrameworkStores<ApplicationDbContext>();
await using var provider = services.BuildServiceProvider();
await using var scope = provider.CreateAsyncScope();
var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
if ((await db.Database.GetPendingMigrationsAsync()).Any() || db.Database.HasPendingModelChanges())
    throw new InvalidOperationException("Bản sao DB chưa có đầy đủ migration; công cụ không tự chạy migration.");
var roles = await db.Roles.Where(role => role.Name != null).Select(role => role.Name!).ToListAsync();
if (RoleNames.All.Any(role => !roles.Contains(role, StringComparer.Ordinal)))
    throw new InvalidOperationException("Bản sao DB thiếu các role chuẩn.");

var existingProject = await db.Projects.AsNoTracking().SingleOrDefaultAsync(p => p.ProjectCode == projectCode);
if (existingProject is not null)
{
    if (!await db.Projects.AnyAsync(p => p.ProjectCode == closedCode) ||
        await db.ConstructionLogs.CountAsync(l => logCodes.Contains(l.LogCode!)) != logCodes.Length)
        throw new InvalidOperationException("Dữ liệu TASK-10 đã tồn tại nhưng không đầy đủ; không ghi đè.");
    foreach (var account in accounts)
    {
        var user = await users.FindByIdAsync(UserId(account.Key));
        if (user is null || user.Email != Email(account.Key) ||
            !await users.CheckPasswordAsync(user, password))
            throw new InvalidOperationException("Tài khoản TASK-10 đã tồn tại hoặc mật khẩu không khớp; không ghi đè.");
        var actualRoles = await users.GetRolesAsync(user);
        if (!actualRoles.Order().SequenceEqual(account.Roles.Order()))
            throw new InvalidOperationException("Role tài khoản TASK-10 đã thay đổi; không ghi đè.");
    }
    if (!File.Exists(evidencePath))
        throw new InvalidOperationException("Không tìm thấy tệp minh chứng mẫu; không tự ghi đè.");
    await PrintResultsAsync();
    return;
}

if (await db.Projects.AnyAsync(p => p.ProjectCode == closedCode) ||
    await db.Users.AnyAsync(u => u.Id.StartsWith(prefix) ||
        u.NormalizedEmail != null && u.NormalizedEmail.EndsWith(".TASK10@EXAMPLE.INVALID")) ||
    await db.ConstructionLogs.AnyAsync(l => logCodes.Contains(l.LogCode!)) ||
    await db.Equipment.AnyAsync(e => e.EquipmentCode.StartsWith("T10-SEED-")) ||
    await db.Materials.AnyAsync(m => m.MaterialCode.StartsWith("T10-SEED-")))
    throw new InvalidOperationException("Có dữ liệu trùng tiền tố TASK-10; từ chối ghi đè.");

// 240×140 illustration generated specifically for the test dataset.
var evidence = Convert.FromBase64String(
    "iVBORw0KGgoAAAANSUhEUgAAAPAAAACMCAIAAADN17N/AAACVklEQVR4nO3asWlcURRF0alFxTi0Avdh1IHAHShUC67AmXtQoAqkPpyJGxjBYPM/d8+CFT8O3B2+y6/XN8i4nL4A/iNBkyJoUgRNiqBJETQpgiZF0KQImhRBkyJoUgRNiqBJETQpgiZF0KQImhRBkyJoUgRNiqBJETQpgiZF0KQEg37/ecfpBC3oFEELOkXQgk4RtKBTBC3oZb58vf8gaEGvJ+j1Pj/w6fMONoM+fcwHQV9B0JOg1xP0JOj1BD0Jej1BT4JeT9CToNcT9CTo9QQ9CXo9QU+CXk/Qk6DXE/Qk6PUEPQl6PUFPgl5P0JOg1xP0JOj1BD0Jej1BT4JeT9CToNcT9CTo9QQ9CXo9QU+CXk/Qk6DXE/Qk6PUEPQl6PUFPgl5P0JOg1xP0JOj1BD0Jej1BT4JeT9CToNcT9CTo9QQ9CXo9QU+CXk/Qk6DXE/Qk6PVuKujZ6787bLagryBoQacI+qaDfvn9HPN50KfP+ytBC1rQghZ0LuilBC3oFEELOkXQgk4RtKBTBC3olJOD/vbweJUjXxP0RoIWdIqgBZ0iaEGnCFrQKYIWdIqgBZ0iaEGnCFrQKYIWdIqgBZ0iaEGnCFrQKX7bCTpF0IJOEbSgUwQt6BRBx51e2NFBP/34DhmCJkXQpAiaFEGTImhSBE2KoEkRNCmCJkXQpAiaFEGTImhSBE2KoEkRNCmCJkXQpAiaFEGTImhSBE2KoEkRNCmCJkXQpAiaFEGTImhSBE2KoEkRNCmCJkXQpAiaFEGTImhSBE2KoEkRNCmCJkXQpAialD/Yjg+MENDEhQAAAABJRU5ErkJggg==");
var fileCreated = false;
await using var transaction = await db.Database.BeginTransactionAsync();
try
{
    foreach (var account in accounts)
    {
        var user = new ApplicationUser
        {
            Id = UserId(account.Key), UserName = Email(account.Key), Email = Email(account.Key),
            EmailConfirmed = true, FullName = "[TASK10] " + account.Label, IsActive = true,
            OrganizationName = account.Key is "cr" or "multi" ? clientOrganization : null
        };
        Require(await users.CreateAsync(user, password));
        Require(await users.AddToRolesAsync(user, account.Roles));
    }

    var today = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).Date;
    var project = new Project
    {
        ProjectCode = projectCode, Name = "[TASK10] Dự án thử nghiệm nhật ký",
        ClientName = clientOrganization, Status = ProjectStatus.InProgress,
        StartDate = today.AddMonths(-1), ExpectedEndDate = today.AddMonths(6),
        ProjectManagerId = UserId("pm")
    };
    var closed = new Project
    {
        ProjectCode = closedCode, Name = "[TASK10] Dự án đã hoàn thành",
        ClientName = clientOrganization, Status = ProjectStatus.Completed,
        StartDate = today.AddMonths(-6), ExpectedEndDate = today.AddDays(-1),
        ProjectManagerId = UserId("pm")
    };
    db.Projects.AddRange(project, closed);
    await db.SaveChangesAsync();

    var worker = new Employee { EmployeeCode = "T10-SEED-WORKER", UserId = UserId("worker") };
    var siteEmployee = new Employee { EmployeeCode = "T10-SEED-SM", UserId = UserId("sm") };
    db.Employees.AddRange(worker, siteEmployee);
    await db.SaveChangesAsync();
    foreach (var account in accounts)
    {
        if (account.Key != "outside")
            db.ProjectMembers.Add(new ProjectMember
            {
                ProjectId = project.Id, UserId = UserId(account.Key),
                EmployeeId = account.Key == "worker" ? worker.Id : account.Key == "sm" ? siteEmployee.Id : null,
                AssignmentRole = account.Label, IsActive = true
            });
        db.ProjectMembers.Add(new ProjectMember
        {
            ProjectId = closed.Id, UserId = UserId(account.Key), AssignmentRole = account.Label, IsActive = true
        });
    }

    var phase = new ProjectPhase { ProjectId = project.Id, Name = "[TASK10] Thi công mẫu", SequenceOrder = 1 };
    db.ProjectPhases.Add(phase);
    await db.SaveChangesAsync();
    var items = new[]
    {
        new WorkItem { ProjectId = project.Id, ProjectPhaseId = phase.Id, WbsCode = "T10-01", Name = "[TASK10] Đào móng", Level = 1, SequenceOrder = 1 },
        new WorkItem { ProjectId = project.Id, ProjectPhaseId = phase.Id, WbsCode = "T10-02", Name = "[TASK10] Đổ bê tông", Level = 1, SequenceOrder = 2 }
    };
    db.WorkItems.AddRange(items);
    await db.SaveChangesAsync();
    var tasks = items.Select((item, index) => new TaskEntity
    {
        ProjectId = project.Id, WorkItemId = item.Id, Title = item.Name,
        PlannedStartDate = today.AddDays(-5), PlannedEndDate = today.AddDays(10),
        Status = TaskStatus.InProgress, PercentComplete = index == 0 ? 20 : 35
    }).ToArray();
    var teams = new[]
    {
        new ConstructionTeam { ProjectId = project.Id, Name = "[TASK10] Tổ đào móng", LeaderId = siteEmployee.Id },
        new ConstructionTeam { ProjectId = project.Id, Name = "[TASK10] Tổ bê tông" }
    };
    var equipment = new[]
    {
        new Equipment { EquipmentCode = "T10-SEED-EXCAVATOR", Name = "[TASK10] Máy đào", Category = "Máy thi công nặng", Status = EquipmentStatus.InUse },
        new Equipment { EquipmentCode = "T10-SEED-MIXER", Name = "[TASK10] Máy trộn", Category = "Máy trộn & bê tông", Status = EquipmentStatus.InUse }
    };
    var materials = new[]
    {
        new Material { MaterialCode = "T10-SEED-CEMENT", Name = "[TASK10] Xi măng", Unit = "bao", CurrentStock = 100 },
        new Material { MaterialCode = "T10-SEED-SAND", Name = "[TASK10] Cát", Unit = "m3", CurrentStock = 100 }
    };
    db.Tasks.AddRange(tasks);
    db.ConstructionTeams.AddRange(teams);
    db.Equipment.AddRange(equipment);
    db.Materials.AddRange(materials);
    await db.SaveChangesAsync();
    db.TeamMembers.Add(new TeamMember { TeamId = teams[0].Id, EmployeeId = worker.Id, RoleInTeam = "Công nhân" });
    var assignments = equipment.Select((item, index) => new EquipmentAssignment
    {
        EquipmentId = item.Id, ProjectId = project.Id, TaskId = tasks[index].Id,
        AssignedToId = UserId("worker"), HandedOverById = UserId("sm"),
        HandoverCondition = EquipmentCondition.Good, Notes = "[TASK10] Bàn giao mẫu"
    }).ToArray();
    var receipts = materials.Select(item => new MaterialTransaction
    {
        MaterialId = item.Id, ProjectId = project.Id, Type = MaterialTransactionType.Receipt,
        Quantity = 100, QuantityBefore = 0, QuantityAfter = 100,
        PerformedById = UserId("ms"), Notes = "[TASK10] Nhập mẫu ban đầu"
    }).ToArray();
    db.EquipmentAssignments.AddRange(assignments);
    db.MaterialTransactions.AddRange(receipts);
    await db.SaveChangesAsync();

    var now = DateTime.UtcNow;
    ConstructionLog MakeLog(string code, string author, ConstructionLogStatus status, string area) => new()
    {
        ProjectId = project.Id, LogCode = code, LogDate = today, SiteArea = area,
        CreatedById = UserId(author), CreatedAt = now.AddHours(-2), Weather = "Nắng",
        WeatherCondition = "Nắng", ShiftName = "Ca ngày", WorkPerformed = "[TASK10] Thi công tại " + area,
        Status = status, RowVersion = status switch
        {
            ConstructionLogStatus.Draft => 1,
            ConstructionLogStatus.Submitted => 2,
            ConstructionLogStatus.RevisionRequired or ConstructionLogStatus.Confirmed => 3,
            _ => 4
        }
    };
    void History(ConstructionLog log, string actor, string action, ConstructionLogStatus? from,
        ConstructionLogStatus to, string summary, int minutes, string? reason = null)
    {
        log.Histories.Add(new ConstructionLogHistory
        {
            ActorId = UserId(actor), ActorNameSnapshot = "[TASK10] " + accounts.Single(a => a.Key == actor).Label,
            Action = action, FromStatus = from, ToStatus = to, SummaryVietnamese = summary,
            Reason = reason, OccurredAt = now.AddMinutes(minutes),
            SnapshotJson = JsonSerializer.Serialize(new { Seed = "TASK10-UI", Status = to.ToString() })
        });
    }
    ConstructionLog AddLog(string code, string author, ConstructionLogStatus status, string area)
    {
        var log = MakeLog(code, author, status, area);
        History(log, author, "Created", null, ConstructionLogStatus.Draft, "Đã tạo bản nháp nhật ký thi công.", -90);
        if (status != ConstructionLogStatus.Draft)
            History(log, author, "Submitted", ConstructionLogStatus.Draft, ConstructionLogStatus.Submitted,
                "Đã gửi nhật ký thi công để kiểm tra.", -70);
        if (status == ConstructionLogStatus.RevisionRequired)
            History(log, "se", "RevisionRequested", ConstructionLogStatus.Submitted, status,
                "Đã yêu cầu chỉnh sửa nhật ký thi công.", -50, "Bổ sung số liệu nghiệm thu hiện trường.");
        if (status is ConstructionLogStatus.Confirmed or ConstructionLogStatus.Locked)
        {
            log.ConfirmedById = UserId("se");
            log.ConfirmedAt = now.AddMinutes(-50);
            History(log, "se", "Confirmed", ConstructionLogStatus.Submitted, ConstructionLogStatus.Confirmed,
                "Đã xác nhận nhật ký thi công tại hiện trường.", -50);
        }
        if (status == ConstructionLogStatus.Locked)
        {
            log.ApprovedById = UserId("pm");
            log.ApprovedAt = now.AddMinutes(-30);
            History(log, "pm", "ApprovedLocked", ConstructionLogStatus.Confirmed, status,
                "Đã phê duyệt và khóa hồ sơ nhật ký.", -30);
        }
        db.ConstructionLogs.Add(log);
        return log;
    }

    var draft = AddLog(logCodes[0], "sm", ConstructionLogStatus.Draft, "Móng A");
    for (var i = 0; i < 2; i++)
    {
        draft.Activities.Add(new ConstructionLogActivity
        {
            TaskId = tasks[i].Id, WorkItemId = items[i].Id, ActivityDescription = items[i].Name,
            ExecutionStatus = "InProgress", PlannedQuantity = 10, ActualQuantity = 4, Unit = "m3"
        });
        draft.Workforces.Add(new ConstructionLogWorkforce
        {
            ConstructionTeamId = teams[i].Id, EmployeeNameSnapshot = teams[i].Name,
            RoleOrTrade = "Công nhân", Headcount = i + 3
        });
        draft.Equipments.Add(new ConstructionLogEquipment
        {
            EquipmentId = equipment[i].Id, EquipmentAssignmentId = assignments[i].Id,
            EquipmentNameSnapshot = equipment[i].Name, OperatingHours = 4, ConditionStatus = "Hoạt động tốt"
        });
        draft.Materials.Add(new ConstructionLogMaterial
        {
            MaterialId = materials[i].Id, MaterialTransactionId = receipts[i].Id,
            MaterialNameSnapshot = materials[i].Name, QuantityUsed = 5, Unit = materials[i].Unit,
            UsageType = "Tiêu thụ thi công"
        });
    }
    draft.Attachments.Add(new ConstructionLogAttachment
    {
        FileName = "cong-truong-task10.png", StorageName = evidenceName, ContentType = "image/png",
        FileSize = evidence.Length, Caption = "Ảnh minh chứng mẫu công trường", UploadedById = UserId("sm")
    });
    var submitted = AddLog(logCodes[1], "sm", ConstructionLogStatus.Submitted, "Khu vực B");
    submitted.Workforces.Add(new ConstructionLogWorkforce
    {
        ConstructionTeamId = teams[0].Id, EmployeeNameSnapshot = teams[0].Name,
        RoleOrTrade = "Công nhân", Headcount = 3
    });
    AddLog(logCodes[2], "se", ConstructionLogStatus.Submitted, "Khu vực SE");
    AddLog(logCodes[3], "sm", ConstructionLogStatus.RevisionRequired, "Khu vực C");
    AddLog(logCodes[4], "sm", ConstructionLogStatus.Confirmed, "Khu vực D");
    AddLog(logCodes[5], "sm", ConstructionLogStatus.Locked, "Khu vực E");
    var legacy = AddLog(logCodes[6], "sm", ConstructionLogStatus.Draft, "Khu vực legacy");
    legacy.ShiftName = "";
    legacy.Workforce = "[TASK10] 6 công nhân cũ";
    legacy.MaterialsUsed = "[TASK10] Vật tư ghi chú cũ";
    legacy.EquipmentUsed = "[TASK10] Thiết bị ghi chú cũ";
    legacy.EquipmentId = equipment[0].Id;
    var late = AddLog(logCodes[7], "sm", ConstructionLogStatus.Draft, "Khu vực lập muộn");
    late.LogDate = today.AddDays(-3);
    late.IsLateEntry = true;
    late.LateReason = "Mất kết nối tại công trường, bổ sung sau khi có mạng.";
    var closedLog = AddLog(logCodes[8], "sm", ConstructionLogStatus.Locked, "Dự án đã đóng");
    closedLog.ProjectId = closed.Id;
    await db.SaveChangesAsync();

    var materialIds = materials.Select(item => item.Id).ToArray();
    var equipmentIds = equipment.Select(item => item.Id).ToArray();
    var taskIds = tasks.Select(item => item.Id).ToArray();
    var stock = await db.Materials.AsNoTracking().Where(m => materialIds.Contains(m.Id))
        .Select(m => m.CurrentStock).ToListAsync();
    var states = await db.Equipment.AsNoTracking().Where(e => equipmentIds.Contains(e.Id))
        .Select(e => e.Status).ToListAsync();
    var progress = await db.Tasks.AsNoTracking().Where(t => taskIds.Contains(t.Id))
        .OrderBy(t => t.Id).Select(t => t.PercentComplete).ToListAsync();
    if (stock.Count != 2 || stock.Any(value => value != 100) ||
        states.Count != 2 || states.Any(value => value != EquipmentStatus.InUse) ||
        !progress.SequenceEqual([20m, 35m]))
        throw new InvalidOperationException("Dữ liệu nhật ký đã làm thay đổi kho, thiết bị hoặc tiến độ.");

    Directory.CreateDirectory(evidenceDirectory);
    for (var directory = new DirectoryInfo(evidenceDirectory); directory is not null; directory = directory.Parent)
        if ((directory.Attributes & FileAttributes.ReparsePoint) != 0)
            throw new InvalidOperationException("Không được ghi minh chứng qua đường dẫn liên kết.");
    if (File.Exists(evidencePath))
    {
        if ((File.GetAttributes(evidencePath) & FileAttributes.ReparsePoint) != 0 ||
            !(await File.ReadAllBytesAsync(evidencePath)).SequenceEqual(evidence))
            throw new InvalidOperationException("Tệp minh chứng đã tồn tại nhưng không khớp; không ghi đè.");
    }
    else
    {
        await using var stream = new FileStream(evidencePath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        fileCreated = true;
        await stream.WriteAsync(evidence);
    }
    await transaction.CommitAsync();
}
catch
{
    await transaction.RollbackAsync();
    if (fileCreated && File.Exists(evidencePath))
        File.Delete(evidencePath);
    throw;
}

await PrintResultsAsync();

void Require(IdentityResult result)
{
    if (!result.Succeeded)
        throw new InvalidOperationException(string.Join("; ", result.Errors.Select(error => error.Description)));
}

async Task PrintResultsAsync()
{
    Console.WriteLine("DB: " + databasePath);
    Console.WriteLine("Tài khoản | Email | Mật khẩu | Dự án");
    foreach (var account in accounts)
        Console.WriteLine($"{account.Label} | {Email(account.Key)} | {password} | " +
            (account.Key == "outside" ? closedCode : projectCode + ", " + closedCode));
    Console.WriteLine("Nhật ký | Id | Mã | Trạng thái");
    var logs = await db.ConstructionLogs.AsNoTracking().Where(log => logCodes.Contains(log.LogCode!))
        .ToDictionaryAsync(log => log.LogCode!);
    foreach (var code in logCodes)
        Console.WriteLine($"{code} | {logs[code].Id} | {logs[code].LogCode} | {logs[code].Status}");
}
