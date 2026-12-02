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

const string sessionId = "bebc9857-c3df-4cc9-854f-61883355604f";
const string prefix = "task12seed-";
const string organization = "[TASK12] Chủ đầu tư mẫu";
const string activeCode = "T12-UI-ACTIVE";
var closedCodes = new[] { "T12-UI-COMPLETED", "T12-UI-CANCELLED", "T12-UI-ARCHIVED" };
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

if (args.Length != 0) throw new InvalidOperationException("Công cụ không nhận đường dẫn hoặc tham số.");
var password = Environment.GetEnvironmentVariable("TASK12_TEST_PASSWORD");
if (string.IsNullOrWhiteSpace(password))
    throw new InvalidOperationException("Cần đặt TASK12_TEST_PASSWORD; không lưu mật khẩu vào mã.");
var repoRoot = Path.GetFullPath(@"D:\Task 3\Task-2-main");
var databasePath = Path.GetFullPath(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
    ".copilot", "session-state", sessionId, "files", "Task12Test.db"));
if (!File.Exists(databasePath) || !File.Exists(Path.Combine(repoRoot, "ConstructionProjectManagement.csproj")))
    throw new InvalidOperationException("Không tìm thấy DB TASK-12 cô lập hoặc workspace.");
for (var current = new FileInfo(databasePath) as FileSystemInfo; current is not null;
     current = current is FileInfo file ? file.Directory : (current as DirectoryInfo)?.Parent)
    if ((current.Attributes & FileAttributes.ReparsePoint) != 0)
        throw new InvalidOperationException("Không được seed qua đường dẫn liên kết.");
var connectionString = new SqliteConnectionStringBuilder
{
    DataSource = databasePath, Mode = SqliteOpenMode.ReadWrite, ForeignKeys = true, Pooling = false
}.ToString();
var services = new ServiceCollection();
services.AddLogging();
services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(connectionString));
services.AddIdentityCore<ApplicationUser>().AddRoles<IdentityRole>().AddEntityFrameworkStores<ApplicationDbContext>();
await using var provider = services.BuildServiceProvider();
await using var scope = provider.CreateAsyncScope();
var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
if ((await db.Database.GetPendingMigrationsAsync()).Any() || db.Database.HasPendingModelChanges())
    throw new InvalidOperationException("DB chưa đủ migration hoặc model có thay đổi tồn đọng; công cụ không chạy migration.");
var roles = await db.Roles.Where(x => x.Name != null).Select(x => x.Name!).ToArrayAsync();
if (RoleNames.All.Any(x => !roles.Contains(x, StringComparer.Ordinal)))
    throw new InvalidOperationException("DB thiếu role chuẩn.");

var project = await db.Projects.SingleOrDefaultAsync(x => x.ProjectCode == activeCode);
if (project is null)
{
    if (await db.Projects.AnyAsync(x => closedCodes.Contains(x.ProjectCode)) ||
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

    var today = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).Date;
    project = NewProject(activeCode, "[TASK12] Công trường thử báo cáo", today);
    var closed = closedCodes.Select(code => NewProject(code, "[TASK12] " + code, today)).ToArray();
    db.Projects.AddRange(new[] { project }.Concat(closed));
    await db.SaveChangesAsync();
    foreach (var current in new[] { project }.Concat(closed))
        foreach (var account in accounts.Where(x => x.Key != "outside"))
            db.ProjectMembers.Add(new ProjectMember
            {
                ProjectId = current.Id, UserId = UserId(account.Key), AssignmentRole = account.Label, IsActive = true
            });
    await db.SaveChangesAsync();
    foreach (var current in new[] { project }.Concat(closed))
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
        var isMain = current.Id == project.Id;
        var task = new TaskEntity { ProjectId = current.Id, WorkItemId = child.Id, Title = "[TASK12] Thi công móng",
            PlannedStartDate = today.AddDays(-3), PlannedEndDate = today.AddDays(10), ActualStartDate = today.AddDays(-2),
            ActualEndDate = isMain ? null : today, Status = isMain ? TaskStatus.InProgress : TaskStatus.Completed,
            PercentComplete = isMain ? 45 : 100, RequiresInspection = isMain,
            Assignments = [new TaskAssignment { UserId = UserId("worker") }] };
        db.Tasks.Add(task);
        await db.SaveChangesAsync();
        if (!isMain)
        {
            if (current.ProjectCode != "T12-UI-CANCELLED")
            {
                var closeDocument = new ProjectDocument { ProjectId = current.Id,
                    DocumentCode = "T12-CLOSE-DOC-" + current.Id, Title = "[TASK12] Hồ sơ bàn giao mẫu",
                    Category = "Technical", FileName = "task12-evidence.txt", StoredFileName = "task12-evidence.txt",
                    ContentType = "text/plain", FileSize = documentBytes.Length, UploadedById = UserId("pm"),
                    CreatedByUserId = UserId("pm"), ApprovalStatus = DocumentApprovalStatus.Approved,
                    ApprovedById = UserId("pd"), ApprovedAt = DateTime.UtcNow,
                    Versions = [new DocumentVersion { VersionNumber = 1, OriginalFileName = "task12-evidence.txt",
                        StoredFileName = "task12-evidence.txt", RelativeStoragePath = "Documents/Task12Seed/task12-evidence.txt",
                        FileExtension = ".txt", ContentType = "text/plain", FileSize = documentBytes.Length,
                        FileSizeBytes = documentBytes.Length, Sha256Hash = Convert.ToHexString(SHA256.HashData(documentBytes)),
                        ApprovalStatus = DocumentApprovalStatus.Approved, UploadedById = UserId("pm"),
                        CreatedByUserId = UserId("pm"), IsCurrent = true }] };
                db.ProjectDocuments.Add(closeDocument);
                await db.SaveChangesAsync();
                var definitions = ProjectHandoverService.DefaultChecklist(HandoverType.ClientHandover);
                db.ProjectHandovers.Add(new ProjectHandover { ProjectId = current.Id,
                    HandoverCode = "T12-CLOSE-" + current.Id, Title = "[TASK12] Bàn giao hoàn thành dự án",
                    HandedOverById = UserId("pm"), ReceivedByName = "Đại diện khách hàng",
                    HandoverType = HandoverType.ClientHandover, Status = HandoverStatus.Accepted,
                    AssignedReceiverId = UserId("cr"), AcceptedById = UserId("cr"), IsConfirmed = true,
                    HandoverDate = today.AddHours(-7), SubmittedAt = DateTime.UtcNow.AddMinutes(-5),
                    ConfirmedAt = DateTime.UtcNow, ReceiverOrganizationSnapshot = organization,
                    Items = [new HandoverItem { TaskId = task.Id, WorkItemId = child.Id,
                        ItemDescription = "Kết cấu móng đã hoàn thành", Unit = "m3", DeliveredQuantity = 9 }],
                    Checklist = definitions.Select((x, i) => new HandoverChecklistItem
                    {
                        SortOrder = i, ItemTitle = x.Title, IsMandatory = true, Domain = x.Domain,
                        RequiredDocumentRole = x.DocumentRole, CheckStatus = ChecklistCheckStatus.Passed,
                        EvidenceNote = "[TASK12] Minh chứng giả lập đã kiểm tra", CheckedById = UserId("sm"), CheckedAt = DateTime.UtcNow
                    }).ToList(),
                    Documents = definitions.Where(x => x.DocumentRole != null).Select(x => new HandoverDocumentLink
                    {
                        ProjectDocumentId = closeDocument.Id, DocumentVersionId = closeDocument.Versions.Single().Id,
                        DocumentRole = x.DocumentRole!, LinkedById = UserId("pm"), LinkedAt = DateTime.UtcNow
                    }).ToList()
                });
            }
            await db.SaveChangesAsync();
            continue;
        }

#pragma warning disable CS0618
        var contract = new Contract { ProjectId = current.Id, ContractNumber = "T12-UI-CONTRACT",
            Title = "[TASK12] Hợp đồng xây dựng mẫu", ClientName = organization,
            CreatedById = UserId("pm"), ContractValue = 1200000000m, OriginalValue = 1200000000m,
            CurrentValue = 1200000000m,
            ContractProjects = [new ContractProject { ProjectId = current.Id, AllocatedValue = 1200000000m }] };
#pragma warning restore CS0618
        var document = new ProjectDocument { ProjectId = current.Id, Contract = contract,
            DocumentCode = "T12-UI-DOC", Title = "[TASK12] Hồ sơ kỹ thuật mẫu", Category = "Technical",
            FileName = "task12-evidence.txt", StoredFileName = "task12-evidence.txt", ContentType = "text/plain",
            FileSize = documentBytes.Length, UploadedById = UserId("pm"), CreatedByUserId = UserId("pm"),
            ApprovalStatus = DocumentApprovalStatus.Approved, ApprovedById = UserId("pd"), ApprovedAt = DateTime.UtcNow,
            Versions = [new DocumentVersion { VersionNumber = 1, OriginalFileName = "task12-evidence.txt",
                StoredFileName = "task12-evidence.txt", RelativeStoragePath = "Documents/Task12Seed/task12-evidence.txt",
                FileExtension = ".txt", ContentType = "text/plain", FileSize = documentBytes.Length,
                FileSizeBytes = documentBytes.Length, Sha256Hash = Convert.ToHexString(SHA256.HashData(documentBytes)),
                ApprovalStatus = DocumentApprovalStatus.Approved, UploadedById = UserId("pm"),
                CreatedByUserId = UserId("pm"), IsCurrent = true }] };
        db.Contracts.Add(contract);
        db.ProjectDocuments.Add(document);
        await db.SaveChangesAsync();
        var docVersion = document.Versions.Single();

        var worker = new Employee { EmployeeCode = "T12-UI-WORKER", UserId = UserId("worker") };
        var leader = new Employee { EmployeeCode = "T12-UI-SM", UserId = UserId("sm") };
        var material = new Material { MaterialCode = "T12-UI-STEEL", Name = "[TASK12] Thép móng", Unit = "kg", CurrentStock = 100 };
        var machine = new Equipment { EquipmentCode = "T12-UI-MACHINE", Name = "[TASK12] Máy đào", Status = EquipmentStatus.InUse };
        db.AddRange(worker, leader, material, machine);
        await db.SaveChangesAsync();
        var team = new ConstructionTeam { ProjectId = current.Id, Name = "[TASK12] Tổ kết cấu", LeaderId = leader.Id };
        db.ConstructionTeams.Add(team);
        await db.SaveChangesAsync();
        db.TeamMembers.Add(new TeamMember { TeamId = team.Id, EmployeeId = worker.Id, RoleInTeam = "Công nhân" });
        var stock = new MaterialTransaction { ProjectId = current.Id, TaskId = task.Id, MaterialId = material.Id,
            Type = MaterialTransactionType.Receipt, Quantity = 100, QuantityBefore = 0, QuantityAfter = 100,
            PerformedById = UserId("ms"), Notes = "[TASK12] Phiếu kho nội bộ", CreatedAt = DateTime.UtcNow };
        var assignment = new EquipmentAssignment { ProjectId = current.Id, TaskId = task.Id, EquipmentId = machine.Id,
            AssignedToId = UserId("worker"), HandedOverById = UserId("sm"), HandoverCondition = EquipmentCondition.Good,
            HandedOverAt = DateTime.UtcNow.AddDays(-1), Notes = "[TASK12] Bàn giao thiết bị" };
        db.MaterialTransactions.Add(stock);
        db.EquipmentAssignments.Add(assignment);
        await db.SaveChangesAsync();
        db.ConstructionLogs.Add(new ConstructionLog { ProjectId = current.Id, CreatedById = UserId("sm"),
            LogCode = "T12-UI-CONFIRMED", LogDate = today, Status = ConstructionLogStatus.Confirmed,
            ConfirmedById = UserId("se"), ConfirmedAt = DateTime.UtcNow,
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
        var now = DateTime.UtcNow;
        db.Incidents.AddRange(
            new Incident { ProjectId = current.Id, TaskId = task.Id, IncidentCode = "T12-UI-PUBLIC",
                Title = "[TASK12] Sự cố công khai", Description = "Kiểm tra bề mặt bê tông",
                ReportedById = UserId("se"), AssignedToId = UserId("sm"), IsInternal = false, OccurredAt = now, CreatedAt = now },
            new Incident { ProjectId = current.Id, TaskId = task.Id, IncidentCode = "T12-UI-INTERNAL",
                Title = "[TASK12] Sự cố nội bộ", Description = "Ghi chú nội bộ QA/QC",
                ReportedById = UserId("se"), AssignedToId = UserId("sm"), IsInternal = true, OccurredAt = now, CreatedAt = now });
        db.RfiRequests.Add(new RfiRequest { ProjectId = current.Id, TaskId = task.Id, RfiCode = "T12-UI-RFI",
            Subject = "[TASK12] Làm rõ bố trí thép", Question = "Xác nhận cấu tạo móng.",
            CreatedById = UserId("se"), CreatedAt = now, IsMaterialsRelated = true });
        var inspection = new InspectionRequest { ProjectId = current.Id, TaskId = task.Id, InspectionCode = "T12-UI-INSPECTION",
            RequestedById = UserId("sm"), InspectedById = UserId("se"), RequestedAt = now,
            InspectedAt = now, Result = InspectionResult.Passed, IsMaterialsRelated = true };
        db.InspectionRequests.Add(inspection);
        var budget = new ProjectBudgetVersion { ProjectId = current.Id, VersionNo = 1, TotalBudgetAmount = 1000000000m,
            EffectiveDate = today.AddHours(-7), Status = BudgetVersionStatus.Approved, ChangeReason = "[TASK12] Dự toán mẫu",
            CreatedById = UserId("pm"), ApprovedById = UserId("pd"), ApprovedAt = now, CreatedAt = now.AddDays(-1),
            Allocations = [new ProjectBudgetAllocation { WorkItemId = child.Id, CategoryType = ExpenseCategory.Materials,
                AllocatedAmount = 700000000m }] };
        db.ProjectBudgetVersions.Add(budget);
        ProjectExpense Expense(string name, decimal amount, ExpenseStatus? status) => new()
        {
            ProjectId = current.Id, WorkItemId = child.Id, TaskId = task.Id, RecordedById = UserId("pm"),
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
var closedProjects = await db.Projects.Where(x => closedCodes.Contains(x.ProjectCode)).OrderBy(x => x.ProjectCode).ToArrayAsync();
if (closedProjects.Length != closedCodes.Length)
    throw new InvalidOperationException("Dữ liệu TASK-12 chưa đầy đủ; không ghi đè.");

var localToday = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).Date;
var acceptedInspection = await db.InspectionRequests.SingleOrDefaultAsync(x => x.InspectionCode == "T12-UI-ACCEPTED");
if (acceptedInspection is null)
{
    if (project.IsArchived || project.Status != ProjectStatus.InProgress ||
        await db.Tasks.AnyAsync(x => x.ProjectId == project.Id && x.Title == "[TASK12] Nghiệm thu cốt thép"))
        throw new InvalidOperationException("Không thể bổ sung nghiệm thu mẫu mà không ghi đè dữ liệu.");
    var work = await db.WorkItems.SingleAsync(x => x.ProjectId == project.Id && x.WbsCode == "T12-01.01");
    var version = await db.DocumentVersions.SingleAsync(x => x.Document.DocumentCode == "T12-UI-DOC" && x.VersionNumber == 1);
    await using var tx = await db.Database.BeginTransactionAsync();
    var task = new TaskEntity
    {
        ProjectId = project.Id, WorkItemId = work.Id, Title = "[TASK12] Nghiệm thu cốt thép",
        PlannedStartDate = localToday.AddDays(-3), PlannedEndDate = localToday, ActualStartDate = localToday.AddDays(-2),
        ActualEndDate = localToday, Status = TaskStatus.Completed, PercentComplete = 100, RequiresInspection = true,
        Assignments = [new TaskAssignment { UserId = UserId("worker") }]
    };
    db.Tasks.Add(task);
    await db.SaveChangesAsync();
    db.InspectionRequests.Add(new InspectionRequest
    {
        ProjectId = project.Id, TaskId = task.Id, InspectionCode = "T12-UI-ACCEPTED",
        RequestedById = UserId("sm"), InspectedById = UserId("se"), AssignedAcceptanceToId = UserId("se"),
        AcceptedById = UserId("se"), AcceptanceDocumentVersionId = version.Id, AcceptanceNote = "[TASK12] Nghiệm thu giả lập",
        RequestedAt = DateTime.UtcNow.AddMinutes(-20), InspectedAt = DateTime.UtcNow.AddMinutes(-10),
        AcceptedAt = DateTime.UtcNow, Result = InspectionResult.Passed,
        History = [new InspectionHistory { Result = InspectionResult.Passed, FromResult = InspectionResult.Pending,
            ToResult = InspectionResult.Passed, InspectedById = UserId("se"), InspectedAt = DateTime.UtcNow.AddMinutes(-10),
            ActionType = "Result", ActorDisplayName = "[TASK12] QA/QC - Supervising Engineer" }]
    });
    await db.SaveChangesAsync();
    await tx.CommitAsync();
}
else if (acceptedInspection.ProjectId != project.Id)
    throw new InvalidOperationException("Mã nghiệm thu TASK-12 đã tồn tại ngoài dự án mẫu.");
var filter = new ProgressSnapshotCreate
{
    ProjectIds = [project.Id], StartDate = new DateTime(localToday.Year, localToday.Month, 1),
    EndDate = localToday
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
foreach (var type in new[] { ProjectReportType.Progress, ProjectReportType.Quality, ProjectReportType.Resources, ProjectReportType.Cost })
    await EnsureSnapshotsAsync(project, type, 2, true);
foreach (var current in closedProjects)
    await EnsureSnapshotsAsync(current, ProjectReportType.Progress, 1, false);
for (var index = 0; index < closedCodes.Length; index++)
{
    var current = closedProjects.Single(x => x.ProjectCode == closedCodes[index]);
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
foreach (var current in new[] { project }.Concat(closedProjects))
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
