using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.Services;
using ConstructionProjectManagement.ViewModels;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using System.Security.Cryptography;
using System.Text;
using TaskEntity = ConstructionProjectManagement.Models.Task;
using TaskStatus = ConstructionProjectManagement.Models.TaskStatus;
using Task = System.Threading.Tasks.Task;

const string prefix = "task12seed-";
const string organization = "[TASK12] Chủ đầu tư mẫu";
const string activeCode = "T12-UI-ACTIVE";
var closedCodes = new[] { "T12-UI-COMPLETED", "T12-UI-CANCELLED", "T12-UI-ARCHIVED" };
var extraCodes = new[] { "T12-UI-NORTH", "T12-UI-SOUTH", "T12-UI-EAST", "T12-UI-WEST", "T12-UI-CENTRAL", "T12-UI-SCOPE" };
var allCodes = new[] { activeCode }.Concat(closedCodes).Concat(extraCodes).ToArray();
var accounts = new (string Key, string Label, string[] Roles)[]
{
    ("admin", "Admin", [RoleNames.Admin]),
    ("pd", "Project Director", [RoleNames.ProjectDirector]),
    ("pm", "Project Manager", [RoleNames.ProjectManager]),
    ("cr", "Client Representative", [RoleNames.ClientRepresentative]),
    ("pdcr", "PD + CR", [RoleNames.ProjectDirector, RoleNames.ClientRepresentative]),
    ("sm", "Site Manager", [RoleNames.SiteManager]),
    ("smcr", "SM + CR", [RoleNames.SiteManager, RoleNames.ClientRepresentative]),
    ("se", "QA/QC - Supervising Engineer", [RoleNames.SupervisingEngineer]),
    ("ms", "Materials Staff", [RoleNames.MaterialsStaff]),
    ("worker", "Worker được giao", [RoleNames.Worker]),
    ("unassigned", "Worker không được giao", [RoleNames.Worker]),
    ("outside", "Project Manager ngoài scope", [RoleNames.ProjectManager])
};
string UserId(string key) => prefix + key;
string Email(string key) => $"{key}.task12@example.invalid";

var initializeEmpty = args.SequenceEqual(new[] { "--initialize-empty-db" });
if (args.Length != 0 && !initializeEmpty) throw new InvalidOperationException("Tham số không hợp lệ.");
var password = Environment.GetEnvironmentVariable("TASK12_TEST_PASSWORD");
if (string.IsNullOrWhiteSpace(password))
    throw new InvalidOperationException("Cần đặt TASK12_TEST_PASSWORD; không lưu mật khẩu vào mã.");
var repoRoot = Path.GetFullPath(Directory.GetCurrentDirectory());
var databasePath = Path.Combine(repoRoot, "Data", "Databases", "ConstructionProjectManagement.db");
if (!File.Exists(Path.Combine(repoRoot, "ConstructionProjectManagement.csproj")))
    throw new InvalidOperationException("Chạy công cụ từ thư mục gốc dự án có DB chính.");
if (initializeEmpty && File.Exists(databasePath))
    throw new InvalidOperationException("Chỉ khởi tạo DB mới; không ghi đè DB hiện có.");
if (!initializeEmpty && !File.Exists(databasePath))
    throw new InvalidOperationException("DB chưa tồn tại.");
if (initializeEmpty) Directory.CreateDirectory(Path.GetDirectoryName(databasePath)!);
for (var current = initializeEmpty ? new DirectoryInfo(Path.GetDirectoryName(databasePath)!) as FileSystemInfo : new FileInfo(databasePath); current is not null;
     current = current is FileInfo file ? file.Directory : (current as DirectoryInfo)?.Parent)
    if ((current.Attributes & FileAttributes.ReparsePoint) != 0)
        throw new InvalidOperationException("Không được seed qua đường dẫn liên kết.");
var connectionString = new SqliteConnectionStringBuilder
{
    DataSource = databasePath, Mode = initializeEmpty ? SqliteOpenMode.ReadWriteCreate : SqliteOpenMode.ReadWrite,
    ForeignKeys = true, Pooling = false
}.ToString();
var services = new ServiceCollection();
services.AddLogging();
services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(connectionString));
services.AddIdentityCore<ApplicationUser>().AddRoles<IdentityRole>().AddEntityFrameworkStores<ApplicationDbContext>();
await using var provider = services.BuildServiceProvider();
await using var scope = provider.CreateAsyncScope();
var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
if (initializeEmpty)
{
    await db.Database.MigrateAsync();
    var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
    foreach (var role in RoleNames.All) Require(await roleManager.CreateAsync(new IdentityRole(role)));
}
if ((await db.Database.GetPendingMigrationsAsync()).Any() || db.Database.HasPendingModelChanges())
    throw new InvalidOperationException("DB chưa đủ migration hoặc model có thay đổi tồn đọng; công cụ không chạy migration.");
var roles = await db.Roles.Where(x => x.Name != null).Select(x => x.Name!).ToArrayAsync();
if (RoleNames.All.Any(x => !roles.Contains(x, StringComparer.Ordinal)))
    throw new InvalidOperationException("DB thiếu role chuẩn.");

var project = await db.Projects.SingleOrDefaultAsync(x => x.ProjectCode == activeCode);
var created = project is null;
if (project is null)
{
    if (await db.Projects.AnyAsync() ||
        await db.Users.AnyAsync(x => x.Id.StartsWith(prefix) ||
            x.NormalizedEmail != null && x.NormalizedEmail.EndsWith(".TASK12@EXAMPLE.INVALID")) ||
        await db.Materials.AnyAsync(x => x.MaterialCode.StartsWith("T12-UI-")) ||
        await db.Equipment.AnyAsync(x => x.EquipmentCode.StartsWith("T12-UI-")))
        throw new InvalidOperationException("Trùng dữ liệu TASK-12; từ chối ghi đè.");
    var documentDirectory = Path.Combine(repoRoot, "App_Data", "Documents", "Task12Seed");
    Directory.CreateDirectory(documentDirectory);
    for (var directory = new DirectoryInfo(documentDirectory); directory is not null; directory = directory.Parent)
        if ((directory.Attributes & FileAttributes.ReparsePoint) != 0)
            throw new InvalidOperationException("Không được ghi tài liệu mẫu qua đường dẫn liên kết.");
    var documentPath = Path.Combine(documentDirectory, "task12-evidence.txt");
    var documentBytes = Encoding.UTF8.GetBytes("Tai lieu minh chung gia lap TASK-12 - khong phai chung tu thuc te.\n");
    if (File.Exists(documentPath))
    {
        if ((File.GetAttributes(documentPath) & FileAttributes.ReparsePoint) != 0 ||
            !(await File.ReadAllBytesAsync(documentPath)).SequenceEqual(documentBytes))
            throw new InvalidOperationException("Tài liệu mẫu đã tồn tại và không khớp; không ghi đè.");
    }
    else
    {
        await using var file = new FileStream(documentPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        await file.WriteAsync(documentBytes);
    }
    await using var tx = await db.Database.BeginTransactionAsync();
    foreach (var account in accounts)
    {
        var user = new ApplicationUser
        {
            Id = UserId(account.Key), UserName = Email(account.Key), Email = Email(account.Key),
            EmailConfirmed = true, FullName = "[TASK12] " + account.Label, IsActive = true,
            OrganizationName = organization
        };
        Require(await users.CreateAsync(user, password));
        Require(await users.AddToRolesAsync(user, account.Roles));
    }

    var today = new DateTime(2026, 12, 2);
    project = NewProject(activeCode, "[TASK12] Công trường thử báo cáo", today);
    var others = closedCodes.Concat(extraCodes).Select(code => NewProject(code, "[TASK12] " + code, today)).ToArray();
    var projects = new[] { project }.Concat(others).ToArray();
    db.Projects.AddRange(projects);
    await db.SaveChangesAsync();
    foreach (var current in projects)
        foreach (var account in accounts.Where(x => x.Key != "outside" || current.ProjectCode == "T12-UI-SCOPE"))
            db.ProjectMembers.Add(new ProjectMember
            {
                ProjectId = current.Id, UserId = UserId(account.Key), AssignmentRole = account.Label, IsActive = true
            });
    await db.SaveChangesAsync();
    var worker = new Employee { EmployeeCode = "T12-UI-WORKER", UserId = UserId("worker") };
    var leader = new Employee { EmployeeCode = "T12-UI-SM", UserId = UserId("sm") };
    db.AddRange(worker, leader);
    await db.SaveChangesAsync();
    foreach (var current in projects)
    {
        var phase = new ProjectPhase { ProjectId = current.Id, Name = "[TASK12] Thi công", SequenceOrder = 1 };
        db.ProjectPhases.Add(phase);
        await db.SaveChangesAsync();
        var root = new WorkItem { ProjectId = current.Id, ProjectPhaseId = phase.Id, WbsCode = "T12-01",
            Name = "[TASK12] Kết cấu", Level = 1, SequenceOrder = 1 };
        db.WorkItems.Add(root);
        await db.SaveChangesAsync();
        var child = new WorkItem { ProjectId = current.Id, ProjectPhaseId = phase.Id, ParentWorkItemId = root.Id,
            WbsCode = "T12-01.01", Name = "[TASK12] Móng", Level = 2, SequenceOrder = 1 };
        db.WorkItems.Add(child);
        await db.SaveChangesAsync();
        var isClosed = closedCodes.Contains(current.ProjectCode);
        var taskNames = new[] { "Thi công móng", "Khởi tạo dự án", "Hợp đồng và tài liệu", "Lập WBS",
            "Kế hoạch tiến độ", "Phân công nhân sự", "Quản lý vật tư", "Thiết bị và nhật ký",
            "Kiểm soát chất lượng", "Quản lý chi phí", "Bảo trì và bàn giao", "Nghiệm thu cốt thép" };
        var tasks = taskNames.Select((name, index) => new TaskEntity
        {
            ProjectId = current.Id, WorkItemId = child.Id, Title = $"[TASK12] {index + 1:D2} - {name}",
            PlannedStartDate = today.AddDays(-3), PlannedEndDate = today.AddDays(10),
            ActualStartDate = today.AddDays(-2),
            ActualEndDate = (isClosed || index == 0) && index != 11 ? today : null,
            Status = index == 11 ? TaskStatus.PendingInspection
                : isClosed || index == 0 ? TaskStatus.Completed : TaskStatus.InProgress,
            PercentComplete = (isClosed || index == 0) && index != 11 ? 100 : 45,
            RequiresInspection = index is 0 or 11,
            Assignments = [new TaskAssignment { UserId = UserId("worker") }]
        }).ToArray();
        db.Tasks.AddRange(tasks);
        await db.SaveChangesAsync();
        var task = tasks[0];

#pragma warning disable CS0618
        var contract = new Contract { ProjectId = current.Id, ContractNumber = "T12-CONTRACT-" + current.Id,
            Title = "[TASK12] Hợp đồng xây dựng mẫu", ClientName = organization,
            CreatedById = UserId("pm"), ContractValue = 1200000000m, OriginalValue = 1200000000m,
            CurrentValue = 1200000000m, Status = current.ProjectCode == "T12-UI-CANCELLED"
                ? ContractStatus.Terminated : isClosed ? ContractStatus.Completed : ContractStatus.InProgress,
            SignedDate = today.AddDays(-20), EffectiveDate = today.AddDays(-19), CreatedAt = today.AddDays(-21),
            ContractProjects = [new ContractProject { ProjectId = current.Id, AllocatedValue = 1200000000m }] };
#pragma warning restore CS0618
        var document = new ProjectDocument { ProjectId = current.Id, Contract = contract,
            DocumentCode = "T12-DOC-" + current.Id, Title = "[TASK12] Hồ sơ kỹ thuật mẫu", Category = "Technical",
            FileName = "task12-evidence.txt", StoredFileName = "task12-evidence.txt", ContentType = "text/plain",
            FileSize = documentBytes.Length, UploadedById = UserId("pm"), CreatedByUserId = UserId("pm"),
            ApprovalStatus = DocumentApprovalStatus.Approved, ApprovedById = UserId("pd"), ApprovedAt = today.AddHours(1),
            UploadedAt = today.AddDays(-1),
            Versions = [new DocumentVersion { VersionNumber = 1, OriginalFileName = "task12-evidence.txt",
                StoredFileName = "task12-evidence.txt", RelativeStoragePath = "Documents/Task12Seed/task12-evidence.txt",
                FileExtension = ".txt", ContentType = "text/plain", FileSize = documentBytes.Length,
                FileSizeBytes = documentBytes.Length, Sha256Hash = Convert.ToHexString(SHA256.HashData(documentBytes)),
                ApprovalStatus = DocumentApprovalStatus.Approved, UploadedById = UserId("pm"),
                CreatedByUserId = UserId("pm"), UploadedAt = today.AddDays(-1), CreatedAt = today.AddDays(-1),
                IsCurrent = true }] };
        db.Contracts.Add(contract);
        db.ProjectDocuments.Add(document);
        await db.SaveChangesAsync();
        var docVersion = document.Versions.Single();

        var material = new Material { MaterialCode = "T12-UI-STEEL-" + current.Id, Name = "[TASK12] Thép móng " + current.Id, Unit = "kg", CurrentStock = 100 };
        var machine = new Equipment { EquipmentCode = "T12-UI-MACHINE-" + current.Id, Name = "[TASK12] Máy đào " + current.Id,
            Status = isClosed ? EquipmentStatus.Available : EquipmentStatus.InUse };
        db.AddRange(material, machine);
        await db.SaveChangesAsync();
        var team = new ConstructionTeam { ProjectId = current.Id, Name = "[TASK12] Tổ kết cấu", LeaderId = leader.Id };
        db.ConstructionTeams.Add(team);
        await db.SaveChangesAsync();
        db.TeamMembers.Add(new TeamMember { TeamId = team.Id, EmployeeId = worker.Id, RoleInTeam = "Công nhân" });
        var stock = new MaterialTransaction { ProjectId = current.Id, TaskId = tasks[6].Id, MaterialId = material.Id,
            Type = MaterialTransactionType.Receipt, Quantity = 100, QuantityBefore = 0, QuantityAfter = 100,
            PerformedById = UserId("ms"), Notes = "[TASK12] Phiếu kho nội bộ", CreatedAt = today.AddHours(2) };
        var assignment = new EquipmentAssignment { ProjectId = current.Id, TaskId = tasks[7].Id, EquipmentId = machine.Id,
            AssignedToId = UserId("worker"), HandedOverById = UserId("sm"), HandoverCondition = EquipmentCondition.Good,
            HandedOverAt = today.AddDays(-1), Notes = "[TASK12] Bàn giao thiết bị",
            ReturnedAt = isClosed ? today.AddHours(7) : null, ReturnedById = isClosed ? UserId("worker") : null,
            ReturnCondition = isClosed ? EquipmentCondition.Good : null };
        db.MaterialTransactions.Add(stock);
        db.EquipmentAssignments.Add(assignment);
        await db.SaveChangesAsync();
        db.ConstructionLogs.Add(new ConstructionLog { ProjectId = current.Id, CreatedById = UserId("sm"),
            LogCode = "T12-UI-CONFIRMED-" + current.Id, LogDate = today, Status = ConstructionLogStatus.Confirmed,
            CreatedAt = today.AddHours(2), ConfirmedById = UserId("se"), ConfirmedAt = today.AddHours(4),
            Activities = [new ConstructionLogActivity { TaskId = task.Id, WorkItemId = child.Id,
                ActivityDescription = "[TASK12] Đổ bê tông móng", PlannedQuantity = 20, ActualQuantity = 9, Unit = "m3" }],
            Workforces = [new ConstructionLogWorkforce { ConstructionTeamId = team.Id,
                EmployeeNameSnapshot = team.Name, RoleOrTrade = "Công nhân kết cấu", Headcount = 6 }],
            Materials = [new ConstructionLogMaterial { MaterialId = material.Id, MaterialTransactionId = stock.Id,
                MaterialNameSnapshot = material.Name, QuantityUsed = 20, Unit = "kg" }],
            Equipments = [new ConstructionLogEquipment { EquipmentId = machine.Id, EquipmentAssignmentId = assignment.Id,
                EquipmentNameSnapshot = machine.Name, OperatingHours = 4 }] });
        db.EquipmentMaintenanceLogs.Add(new EquipmentMaintenanceLog { ProjectId = current.Id, EquipmentId = machine.Id,
            MaintenanceType = "Repair", PerformedAt = today, Cost = 12500000m, Notes = "[TASK12] Tham chiếu bảo trì",
            CreatedByUserId = UserId("sm") });
        var now = today.AddHours(3);
        db.Incidents.AddRange(
            new Incident { ProjectId = current.Id, TaskId = tasks[8].Id, IncidentCode = "T12-UI-PUBLIC",
                Title = "[TASK12] Sự cố công khai", Description = "Kiểm tra bề mặt bê tông",
                ReportedById = UserId("se"), AssignedToId = UserId("sm"), IsInternal = false, OccurredAt = now, CreatedAt = now,
                Status = isClosed ? IncidentStatus.Closed : IncidentStatus.Open, ResolvedAt = isClosed ? now.AddHours(1) : null,
                Resolution = isClosed ? "Đã xử lý" : null },
            new Incident { ProjectId = current.Id, TaskId = tasks[8].Id, IncidentCode = "T12-UI-INTERNAL",
                Title = "[TASK12] Sự cố nội bộ", Description = "Ghi chú nội bộ QA/QC",
                ReportedById = UserId("se"), AssignedToId = UserId("sm"), IsInternal = true, OccurredAt = now, CreatedAt = now,
                Status = isClosed ? IncidentStatus.Closed : IncidentStatus.Open, ResolvedAt = isClosed ? now.AddHours(1) : null,
                Resolution = isClosed ? "Đã xử lý" : null });
        db.RfiRequests.Add(new RfiRequest { ProjectId = current.Id, TaskId = tasks[8].Id, RfiCode = "T12-UI-RFI",
            Subject = "[TASK12] Làm rõ bố trí thép", Question = "Xác nhận cấu tạo móng.",
            CreatedById = UserId("se"), CreatedAt = now, IsMaterialsRelated = true,
            Status = isClosed ? RfiStatus.Closed : RfiStatus.Open, ClosedAt = isClosed ? now.AddHours(1) : null,
            ClosedById = isClosed ? UserId("se") : null });
        var inspection = new InspectionRequest { ProjectId = current.Id, TaskId = task.Id, InspectionCode = "T12-UI-INSPECTION",
            RequestedById = UserId("sm"), InspectedById = UserId("se"), RequestedAt = now,
            InspectedAt = now, Result = InspectionResult.Passed, IsMaterialsRelated = true,
            AcceptedAt = now, AcceptedById = UserId("se"), AcceptanceDocumentVersionId = docVersion.Id };
        db.InspectionRequests.Add(inspection);
        var budget = new ProjectBudgetVersion { ProjectId = current.Id, VersionNo = 1, TotalBudgetAmount = 1000000000m,
            EffectiveDate = today.AddHours(-7), Status = BudgetVersionStatus.Approved, ChangeReason = "[TASK12] Dự toán mẫu",
            CreatedById = UserId("pm"), ApprovedById = UserId("pd"), ApprovedAt = now, CreatedAt = now.AddDays(-1),
            Allocations = [new ProjectBudgetAllocation { WorkItemId = child.Id, CategoryType = ExpenseCategory.Materials,
                AllocatedAmount = 700000000m }] };
        db.ProjectBudgetVersions.Add(budget);
        ProjectExpense Expense(string name, decimal amount, ExpenseStatus? status) => new()
        {
            ProjectId = current.Id, WorkItemId = child.Id, TaskId = tasks[9].Id, RecordedById = UserId("pm"),
            ExpenseCode = status.HasValue ? "T12-" + status : null, Category = "Materials",
            CategoryType = ExpenseCategory.Materials, Discipline = ExpenseDiscipline.Materials,
            Description = "[TASK12] " + name, Amount = amount, ExpenseDate = status.HasValue ? today.AddHours(-7) : today,
            Status = status, ConfirmedById = status == ExpenseStatus.Confirmed ? UserId("pd") : null,
            ConfirmedAt = status == ExpenseStatus.Confirmed ? now : null,
            SubmittedAt = status is ExpenseStatus.Submitted or ExpenseStatus.Confirmed ? now.AddMinutes(-5) : null
        };
        var draftExpense = Expense("Chi phí nháp nội bộ", 50000000m, ExpenseStatus.Draft);
        draftExpense.Documents.Add(new ExpenseDocumentLink { ProjectDocumentId = document.Id,
            DocumentVersionId = docVersion.Id, LinkedById = UserId("pm"), LinkedAt = now });
        db.ProjectExpenses.AddRange(Expense("Chi phí đã xác nhận", 250000000m, ExpenseStatus.Confirmed),
            draftExpense,
            Expense("Chi phí chờ xác nhận", 30000000m, ExpenseStatus.Submitted),
            Expense("Chi phí legacy chưa xác nhận", 20000000m, null));
        db.ProjectHandovers.Add(new ProjectHandover { ProjectId = current.Id, WorkItemId = child.Id,
            HandoverCode = "T12-UI-HANDOVER", Title = "[TASK12] Bàn giao nội bộ móng",
            HandedOverById = UserId("sm"), ReceivedByName = "Chỉ huy công trường", HandoverType = HandoverType.InternalHandover,
            Status = HandoverStatus.Draft, HandoverDate = today.AddHours(-7),
            Items = [new HandoverItem { TaskId = task.Id, WorkItemId = child.Id, ItemDescription = "Kết cấu móng", Unit = "m3", DeliveredQuantity = 9 }],
            Checklist = [new HandoverChecklistItem { ItemTitle = "Kiểm tra phạm vi", Domain = ChecklistDomain.Site, IsMandatory = true }],
            Documents = [new HandoverDocumentLink { ProjectDocumentId = document.Id, DocumentVersionId = docVersion.Id,
                DocumentRole = "TransferMinute", LinkedById = UserId("pm"), LinkedAt = now }],
            Inspections = [new HandoverInspectionLink { InspectionRequest = inspection, LinkedById = UserId("pm"), LinkedAt = now }] });
        await db.SaveChangesAsync();
    }
    await tx.CommitAsync();
    db.ChangeTracker.Clear();
}

foreach (var account in accounts)
{
    var user = await users.FindByIdAsync(UserId(account.Key));
    if (user is null || user.Email != Email(account.Key) || !await users.CheckPasswordAsync(user, password))
        throw new InvalidOperationException("Dữ liệu TASK-12 hoặc mật khẩu không khớp; không ghi đè.");
    var actualRoles = await users.GetRolesAsync(user);
    if (!actualRoles.Order().SequenceEqual(account.Roles.Order()))
        throw new InvalidOperationException("Role TASK-12 đã thay đổi; không ghi đè.");
}
var evidencePath = Path.Combine(repoRoot, "App_Data", "Documents", "Task12Seed", "task12-evidence.txt");
if (!File.Exists(evidencePath) || (File.GetAttributes(evidencePath) & FileAttributes.ReparsePoint) != 0 ||
    !((await File.ReadAllBytesAsync(evidencePath)).SequenceEqual(
        Encoding.UTF8.GetBytes("Tai lieu minh chung gia lap TASK-12 - khong phai chung tu thuc te.\n"))))
    throw new InvalidOperationException("Tài liệu minh chứng TASK-12 không còn nguyên vẹn.");
project = await db.Projects.SingleAsync(x => x.ProjectCode == activeCode);
var allProjects = await db.Projects.Where(x => allCodes.Contains(x.ProjectCode)).OrderBy(x => x.ProjectCode).ToArrayAsync();
if (allProjects.Length != allCodes.Length)
    throw new InvalidOperationException("Dữ liệu TASK-12 chưa đầy đủ; không ghi đè.");
if (!created)
{
    foreach (var current in allProjects)
        if (await db.Tasks.CountAsync(x => x.ProjectId == current.Id) != 12 ||
            await db.ReportSnapshots.CountAsync(x => x.ProjectId == current.Id && x.GeneratedById == prefix + "pm") < 8 ||
            !await db.InspectionRequests.AnyAsync(x => x.ProjectId == current.Id && x.InspectionCode == "T12-UI-ACCEPTED"))
            throw new InvalidOperationException($"Bộ seed {current.ProjectCode} chưa hoàn chỉnh hoặc đã thay đổi; không ghi đè.");
    Console.WriteLine("Bộ seed đã tồn tại; không thay đổi dữ liệu.");
    return;
}
var filter = new ProgressSnapshotCreate
{
    ProjectIds = [project.Id], StartDate = new DateTime(2026, 12, 1),
    EndDate = new DateTime(2026, 12, 2)
};
var progress = new ProgressSnapshotService(db, new ProgressReportService(db, TimeProvider.System),
    TimeProvider.System, NullLogger<ProgressSnapshotService>.Instance);
var quality = new QualitySnapshotService(db, new QualityReportService(db, TimeProvider.System),
    TimeProvider.System, NullLogger<QualitySnapshotService>.Instance);
var logAccess = new ConstructionLogAccessService(db);
var resource = new ResourceSnapshotService(db, new ResourceReportService(db, logAccess, TimeProvider.System),
    logAccess, TimeProvider.System, NullLogger<ResourceSnapshotService>.Instance);
var cost = new CostSnapshotService(db, new CostReportService(db, TimeProvider.System, NullLogger<CostReportService>.Instance),
    TimeProvider.System, NullLogger<CostSnapshotService>.Instance);
foreach (var current in allProjects)
    foreach (var type in new[] { ProjectReportType.Progress, ProjectReportType.Quality, ProjectReportType.Resources, ProjectReportType.Cost })
        await EnsureSnapshotsAsync(current, type, 2, true);

foreach (var current in allProjects)
{
    var task = await db.Tasks.SingleAsync(x => x.ProjectId == current.Id && x.Title == "[TASK12] 12 - Nghiệm thu cốt thép");
    var document = await db.ProjectDocuments.Include(x => x.Versions)
        .SingleAsync(x => x.ProjectId == current.Id && x.DocumentCode == "T12-DOC-" + current.Id);
    var version = document.Versions.Single();
    var requestedAt = new DateTime(2026, 12, 2, 5, 0, 0, DateTimeKind.Utc);
    var recordedAt = DateTime.UtcNow;
    db.InspectionRequests.Add(new InspectionRequest
    {
        ProjectId = current.Id, TaskId = task.Id, InspectionCode = "T12-UI-ACCEPTED",
        RequestedById = UserId("sm"), InspectedById = UserId("se"), AssignedAcceptanceToId = UserId("se"),
        AcceptedById = UserId("se"), AcceptanceDocumentVersionId = version.Id,
        AcceptanceNote = "[TASK12] Nghiệm thu nhập bổ sung sau khi chốt báo cáo",
        RequestedAt = requestedAt, InspectedAt = recordedAt, AcceptedAt = recordedAt, Result = InspectionResult.Passed
    });
    task.Status = TaskStatus.Completed;
    task.PercentComplete = 100;
    task.ActualEndDate = recordedAt;
    if (closedCodes.Contains(current.ProjectCode) && current.ProjectCode != "T12-UI-CANCELLED")
    {
        var definitions = ProjectHandoverService.DefaultChecklist(HandoverType.ClientHandover);
        db.ProjectHandovers.Add(new ProjectHandover
        {
            ProjectId = current.Id, HandoverCode = "T12-CLOSE-" + current.Id,
            Title = "[TASK12] Bàn giao hoàn thành dự án", HandedOverById = UserId("pm"),
            ReceivedByName = "Đại diện khách hàng", HandoverType = HandoverType.ClientHandover,
            Status = HandoverStatus.Accepted, AssignedReceiverId = UserId("cr"), AcceptedById = UserId("cr"),
            IsConfirmed = true, HandoverDate = recordedAt, SubmittedAt = recordedAt,
            ConfirmedAt = recordedAt, ReceiverOrganizationSnapshot = organization,
            Items = [new HandoverItem { TaskId = task.Id, WorkItemId = task.WorkItemId,
                ItemDescription = "Kết cấu đã hoàn thành", Unit = "m3", DeliveredQuantity = 9 }],
            Checklist = definitions.Select((x, i) => new HandoverChecklistItem
            {
                SortOrder = i, ItemTitle = x.Title, IsMandatory = true, Domain = x.Domain,
                RequiredDocumentRole = x.DocumentRole, CheckStatus = ChecklistCheckStatus.Passed,
                EvidenceNote = "[TASK12] Minh chứng giả lập đã kiểm tra", CheckedById = UserId("sm"), CheckedAt = recordedAt
            }).ToList(),
            Documents = definitions.Where(x => x.DocumentRole != null).Select(x => new HandoverDocumentLink
            {
                ProjectDocumentId = document.Id, DocumentVersionId = version.Id,
                DocumentRole = x.DocumentRole!, LinkedById = UserId("pm"), LinkedAt = recordedAt
            }).ToList()
        });
    }
}
await db.SaveChangesAsync();
for (var index = 0; index < closedCodes.Length; index++)
{
    var current = allProjects.Single(x => x.ProjectCode == closedCodes[index]);
    if (current.Status == ProjectStatus.InProgress && !current.IsArchived)
    {
        if (index == 2)
        {
            var result = await new CompletionService(db).ArchiveProjectAsync(current.Id, UserId("pm"), "[TASK12] Dự án mẫu đã bàn giao");
            if (!result.Succeeded) throw new InvalidOperationException($"Không lưu trữ được dự án mẫu: {result.Error}");
        }
        else current.Status = index == 0 ? ProjectStatus.Completed : ProjectStatus.Cancelled;
    }
}
await db.SaveChangesAsync();
Console.WriteLine("DB: " + databasePath);
Console.WriteLine($"Kỳ seed UTC+07: {filter.StartDate:yyyy-MM-dd} - {filter.EndDate:yyyy-MM-dd}");
foreach (var account in accounts) Console.WriteLine($"{account.Label} | {Email(account.Key)}");
foreach (var current in allProjects)
{
    Console.WriteLine($"Dự án {current.ProjectCode} id={current.Id} status={current.Status} archived={current.IsArchived}");
    var snapshots = await db.ReportSnapshots.AsNoTracking().Where(x => x.ProjectId == current.Id &&
        x.GeneratedById == prefix + "pm").OrderBy(x => x.Id).ToArrayAsync();
    foreach (var s in snapshots) Console.WriteLine($"  {s.ReportType} #{s.Id} published={s.PublishedToClientAt.HasValue} period={s.PeriodStartUtc:yyyy-MM-dd}/{s.PeriodEndUtc:yyyy-MM-dd}");
}

Project NewProject(string code, string name, DateTime today) => new()
{
    ProjectCode = code, Name = name, ClientName = organization, Status = ProjectStatus.InProgress,
    StartDate = today.AddMonths(-1), ExpectedEndDate = today.AddMonths(6), ProjectManagerId = UserId("pm")
};
void Require(IdentityResult result)
{
    if (!result.Succeeded) throw new InvalidOperationException(string.Join("; ", result.Errors.Select(x => x.Description)));
}
async Task EnsureSnapshotsAsync(Project current, ProjectReportType type, int count, bool publishFirst)
{
    var existing = await db.ReportSnapshots.AsNoTracking().Where(x => x.ProjectId == current.Id &&
        x.ReportType == type.ToString() && x.GeneratedById == prefix + "pm").OrderBy(x => x.Id).Take(count).ToListAsync();
    if (existing.Count < count && (current.IsArchived || current.Status is ProjectStatus.Completed or ProjectStatus.Cancelled))
        throw new InvalidOperationException("Dự án đã đóng nhưng thiếu snapshot seed; không mở lại dự án.");
    filter.ProjectIds = [current.Id];
    if (existing.Count > 0)
    {
        filter.StartDate = existing[0].PeriodStartUtc.AddHours(7).Date;
        filter.EndDate = existing[0].PeriodEndUtc.AddHours(7).Date.AddDays(-1);
    }
    while (existing.Count < count)
    {
        var result = type switch
        {
            ProjectReportType.Progress => await progress.CreateAsync(filter, UserId("pm")),
            ProjectReportType.Quality => await quality.CreateAsync(filter, UserId("pm")),
            ProjectReportType.Resources => await resource.CreateAsync(filter, UserId("pm")),
            ProjectReportType.Cost => await cost.CreateAsync(filter, UserId("pm")),
            _ => throw new InvalidOperationException("Loại snapshot không hỗ trợ.")
        };
        if (!result.Id.HasValue) throw new InvalidOperationException($"Không chốt được {type}: {result.Error}");
        existing.Add(await db.ReportSnapshots.AsNoTracking().SingleAsync(x => x.Id == result.Id));
    }
    if (publishFirst && !existing[0].PublishedToClientAt.HasValue)
    {
        var first = existing[0];
        var result = type switch
        {
            ProjectReportType.Progress => await progress.PublishAsync(first.Id, first.RowVersion, UserId("pd"), null),
            ProjectReportType.Quality => await quality.PublishAsync(first.Id, first.RowVersion, UserId("pd"), null),
            ProjectReportType.Resources => await resource.PublishAsync(first.Id, first.RowVersion, UserId("pd"), null),
            ProjectReportType.Cost => await cost.PublishAsync(first.Id, first.RowVersion, UserId("pdcr"), null),
            _ => throw new InvalidOperationException("Loại snapshot không hỗ trợ.")
        };
        if (!result.Succeeded) throw new InvalidOperationException($"Không công bố được {type}: {result.Error}");
    }
}
