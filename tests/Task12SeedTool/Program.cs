using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.Services;
using ConstructionProjectManagement.ViewModels;
using ClosedXML.Excel;
using DocumentFormat.OpenXml.Packaging;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using System.Security.Cryptography;
using TaskEntity = ConstructionProjectManagement.Models.Task;
using TaskStatus = ConstructionProjectManagement.Models.TaskStatus;
using Task = System.Threading.Tasks.Task;

const string prefix = "demo-seed-";
const string organization = "[DEMO] Chủ đầu tư mẫu";
const string activeCode = "DEMO-ACTIVE";
var closedCodes = new[] { "DEMO-COMPLETED", "DEMO-CANCELLED", "DEMO-ARCHIVED" };
var extraCodes = new[] { "DEMO-NORTH", "DEMO-SOUTH", "DEMO-EAST", "DEMO-WEST", "DEMO-CENTRAL", "DEMO-SCOPE" };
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
    ("outside", "Project Manager ngoài scope", [RoleNames.ProjectManager]),
    ("inactive", "Worker ngừng hoạt động", [RoleNames.Worker])
};
string UserId(string key) => prefix + key;
string Email(string key) => $"{key}.demo@example.invalid";

if (args.Length != 2 || args[0] != "--output-root" || !Path.IsPathFullyQualified(args[1]))
    throw new InvalidOperationException("Cần --output-root với đường dẫn tuyệt đối đến thư mục chưa tồn tại.");
var password = Environment.GetEnvironmentVariable("DEMO_SEED_PASSWORD");
if (string.IsNullOrWhiteSpace(password))
    throw new InvalidOperationException("Cần đặt DEMO_SEED_PASSWORD; không lưu mật khẩu vào mã.");
var projectRoot = Path.GetFullPath(Directory.GetCurrentDirectory());
if (!File.Exists(Path.Combine(projectRoot, "ConstructionProjectManagement.csproj")))
    throw new InvalidOperationException("Chạy công cụ từ thư mục gốc dự án.");
var repoRoot = Path.GetFullPath(args[1]).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
if (Directory.Exists(repoRoot) || File.Exists(repoRoot) ||
    repoRoot.StartsWith(projectRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ||
    repoRoot.Equals(projectRoot, StringComparison.OrdinalIgnoreCase))
    throw new InvalidOperationException("Thư mục đầu ra phải mới và nằm ngoài dự án.");
var parent = Directory.GetParent(repoRoot);
if (parent is null || !parent.Exists)
    throw new InvalidOperationException("Thư mục cha của đầu ra phải tồn tại.");
for (var current = parent; current is not null; current = current.Parent)
    if ((current.Attributes & FileAttributes.ReparsePoint) != 0)
        throw new InvalidOperationException("Không được seed qua đường dẫn liên kết.");
Directory.CreateDirectory(repoRoot);
if ((File.GetAttributes(repoRoot) & FileAttributes.ReparsePoint) != 0 ||
    Directory.EnumerateFileSystemEntries(repoRoot).Any())
    throw new InvalidOperationException("Thư mục đầu ra không còn trống hoặc là đường dẫn liên kết.");
var databasePath = Path.Combine(repoRoot, "Demo.sqlite");
using (new FileStream(databasePath, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { }
var connectionString = new SqliteConnectionStringBuilder
{
    DataSource = databasePath, Mode = SqliteOpenMode.ReadWrite,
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
await db.Database.MigrateAsync();
var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
foreach (var role in RoleNames.All) Require(await roleManager.CreateAsync(new IdentityRole(role)));
if ((await db.Database.GetPendingMigrationsAsync()).Any() || db.Database.HasPendingModelChanges())
    throw new InvalidOperationException("DB chưa đủ migration hoặc model có thay đổi tồn đọng; công cụ không chạy migration.");
var roles = await db.Roles.Where(x => x.Name != null).Select(x => x.Name!).ToArrayAsync();
if (RoleNames.All.Any(x => !roles.Contains(x, StringComparer.Ordinal)))
    throw new InvalidOperationException("DB thiếu role chuẩn.");

var project = await db.Projects.SingleOrDefaultAsync(x => x.ProjectCode == activeCode);
var created = project is null;
var reportDate = DateTime.UtcNow.AddHours(7).Date.AddDays(-1);
QuestPDF.Settings.License = LicenseType.Community;
var documentBytes = Document.Create(document => document.Page(page =>
{
    page.Size(PageSizes.A4);
    page.Margin(40);
    page.Content().Text("Tai lieu minh chung du lieu mau - khong phai chung tu thuc te.");
})).GeneratePdf();
var revisedDocumentBytes = Document.Create(document => document.Page(page =>
{
    page.Size(PageSizes.A4);
    page.Margin(40);
    page.Content().Text("Tai lieu minh chung du lieu mau - phien ban 2.");
})).GeneratePdf();
if (project is null)
{
    if (await db.Projects.AnyAsync() ||
        await db.Users.AnyAsync(x => x.Id.StartsWith(prefix) ||
            x.NormalizedEmail != null && x.NormalizedEmail.EndsWith(".DEMO@EXAMPLE.INVALID")) ||
        await db.Materials.AnyAsync(x => x.MaterialCode.StartsWith("DEMO-")) ||
        await db.Equipment.AnyAsync(x => x.EquipmentCode.StartsWith("DEMO-")))
        throw new InvalidOperationException("Trùng dữ liệu DEMO; từ chối ghi đè.");
    var documentDirectory = Path.Combine(repoRoot, "App_Data", "Documents", "DemoSeed");
    Directory.CreateDirectory(documentDirectory);
    for (var directory = new DirectoryInfo(documentDirectory); directory is not null; directory = directory.Parent)
        if ((directory.Attributes & FileAttributes.ReparsePoint) != 0)
            throw new InvalidOperationException("Không được ghi tài liệu mẫu qua đường dẫn liên kết.");
    var documentPath = Path.Combine(documentDirectory, "demo-evidence.pdf");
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
            EmailConfirmed = true, FullName = "[DEMO] " + account.Label, IsActive = account.Key != "inactive",
            OrganizationName = organization
        };
        Require(await users.CreateAsync(user, password));
        Require(await users.AddToRolesAsync(user, account.Roles));
    }

    var today = reportDate;
    project = NewProject(activeCode, "[DEMO] Công trường thử báo cáo", today);
    var others = closedCodes.Concat(extraCodes).Select(code => NewProject(code, "[DEMO] " + code, today)).ToArray();
    var projects = new[] { project }.Concat(others).ToArray();
    db.Projects.AddRange(projects);
    await db.SaveChangesAsync();
    foreach (var current in projects)
        foreach (var account in accounts.Where(x => x.Key != "inactive" && (x.Key != "outside" || current.ProjectCode == "DEMO-SCOPE")))
            db.ProjectMembers.Add(new ProjectMember
            {
                ProjectId = current.Id, UserId = UserId(account.Key), AssignmentRole = account.Label, IsActive = true
            });
    await db.SaveChangesAsync();
    var departmentId = await db.Departments.Where(item => item.IsActive).OrderBy(item => item.Id)
        .Select(item => item.Id).FirstAsync();
    db.Departments.Add(new Department { Name = "[DEMO] Phòng ngừng hoạt động", IsActive = false });
    var employees = accounts.Select(account => new Employee
    {
        EmployeeCode = "DEMO-" + account.Key.ToUpperInvariant(),
        UserId = UserId(account.Key), Position = account.Label, DepartmentId = departmentId,
        IsActive = account.Key != "inactive"
    }).ToArray();
    db.Employees.AddRange(employees);
    await db.SaveChangesAsync();
    var worker = employees.Single(employee => employee.UserId == UserId("worker"));
    var leader = employees.Single(employee => employee.UserId == UserId("sm"));
    foreach (var member in await db.ProjectMembers.ToListAsync())
        member.EmployeeId = employees.Single(employee => employee.UserId == member.UserId).Id;
    await db.SaveChangesAsync();
    foreach (var current in projects)
    {
        var phase = new ProjectPhase { ProjectId = current.Id, Name = "[DEMO] Thi công", SequenceOrder = 1 };
        db.ProjectPhases.Add(phase);
        await db.SaveChangesAsync();
        var root = new WorkItem { ProjectId = current.Id, ProjectPhaseId = phase.Id, WbsCode = "DEMO-01",
            Name = "[DEMO] Kết cấu", Level = 1, SequenceOrder = 1 };
        db.WorkItems.Add(root);
        await db.SaveChangesAsync();
        var child = new WorkItem { ProjectId = current.Id, ProjectPhaseId = phase.Id, ParentWorkItemId = root.Id,
            WbsCode = "DEMO-01.01", Name = "[DEMO] Móng", Level = 2, SequenceOrder = 1 };
        db.WorkItems.Add(child);
        await db.SaveChangesAsync();
        var isClosed = closedCodes.Contains(current.ProjectCode);
        var taskNames = new[] { "Thi công móng", "Khởi tạo dự án", "Hợp đồng và tài liệu", "Lập WBS",
            "Kế hoạch tiến độ", "Phân công nhân sự", "Quản lý vật tư", "Thiết bị và nhật ký",
            "Kiểm soát chất lượng", "Quản lý chi phí", "Bảo trì và bàn giao", "Nghiệm thu cốt thép" };
        var tasks = taskNames.Select((name, index) =>
        {
            var status = index == 11 ? TaskStatus.PendingInspection : isClosed || index == 0
                ? TaskStatus.Completed : index switch
                {
                    1 => TaskStatus.Pending, 2 => TaskStatus.Assigned, 3 => TaskStatus.InProgress,
                    4 => TaskStatus.PendingInspection, 5 => TaskStatus.NeedsRework,
                    6 => TaskStatus.Cancelled, _ => TaskStatus.InProgress
                };
            return new TaskEntity
            {
                ProjectId = current.Id, WorkItemId = child.Id, Title = $"[DEMO] {index + 1:D2} - {name}",
                Priority = (TaskPriority)(index % 4),
                PlannedStartDate = today.AddDays(-10), PlannedEndDate = today.AddDays(index == 3 ? -1 : 10),
                ActualStartDate = status is TaskStatus.Pending or TaskStatus.Assigned ? null : today.AddDays(-2),
                ActualEndDate = status == TaskStatus.Completed ? today : null,
                Status = status, PercentComplete = status == TaskStatus.Completed ? 100 :
                    status is TaskStatus.Pending or TaskStatus.Assigned ? 0 : 45,
                CancelReason = status == TaskStatus.Cancelled ? "Thay đổi phạm vi mẫu" : null,
                RequiresInspection = index is 0 or 11,
                Assignments = [new TaskAssignment { UserId = UserId("worker") }]
            };
        }).ToArray();
        db.Tasks.AddRange(tasks);
        await db.SaveChangesAsync();
        var task = tasks[0];

#pragma warning disable CS0618
        var contract = new Contract { ProjectId = current.Id, ContractNumber = "DEMO-CONTRACT-" + current.Id,
            Title = "[DEMO] Hợp đồng xây dựng mẫu", ClientName = organization,
            CreatedById = UserId("pm"), ContractValue = 1200000000m, OriginalValue = 1200000000m,
            CurrentValue = 1200000000m, Status = current.ProjectCode == "DEMO-CANCELLED"
                ? ContractStatus.Terminated : isClosed ? ContractStatus.Completed : ContractStatus.InProgress,
            SignedDate = today.AddDays(-20), EffectiveDate = today.AddDays(-19), CreatedAt = today.AddDays(-21),
            ContractProjects = [new ContractProject { ProjectId = current.Id, AllocatedValue = 1200000000m }] };
#pragma warning restore CS0618
        var document = new ProjectDocument { ProjectId = current.Id, Contract = contract,
            DocumentCode = "DEMO-DOC-" + current.Id, Title = "[DEMO] Hồ sơ kỹ thuật mẫu", Category = "Technical",
            FileName = "demo-evidence.pdf", StoredFileName = "demo-evidence.pdf", ContentType = "application/pdf",
            FileSize = documentBytes.Length, UploadedById = UserId("pm"), CreatedByUserId = UserId("pm"),
            ApprovalStatus = DocumentApprovalStatus.Approved, ApprovedById = UserId("pd"), ApprovedAt = today.AddHours(1),
            UploadedAt = today.AddDays(-1),
            Versions = [new DocumentVersion { VersionNumber = 1, OriginalFileName = "demo-evidence.pdf",
                StoredFileName = "demo-evidence.pdf", RelativeStoragePath = "Documents/DemoSeed/demo-evidence.pdf",
                FileExtension = ".pdf", ContentType = "application/pdf", FileSize = documentBytes.Length,
                FileSizeBytes = documentBytes.Length, Sha256Hash = Convert.ToHexString(SHA256.HashData(documentBytes)),
                ApprovalStatus = DocumentApprovalStatus.Approved, UploadedById = UserId("pm"),
                CreatedByUserId = UserId("pm"), UploadedAt = today.AddDays(-1), CreatedAt = today.AddDays(-1),
                IsCurrent = true }] };
        db.Contracts.Add(contract);
        db.ProjectDocuments.Add(document);
        await db.SaveChangesAsync();
        var docVersion = document.Versions.Single();

        var material = new Material { MaterialCode = "DEMO-STEEL-" + current.Id, Name = "[DEMO] Thép móng " + current.Id, Unit = "kg", CurrentStock = 100 };
        var machine = new Equipment { EquipmentCode = "DEMO-MACHINE-" + current.Id, Name = "[DEMO] Máy đào " + current.Id,
            Status = isClosed ? EquipmentStatus.Available : EquipmentStatus.InUse };
        db.AddRange(material, machine);
        await db.SaveChangesAsync();
        var team = new ConstructionTeam { ProjectId = current.Id, Name = "[DEMO] Tổ kết cấu", LeaderId = leader.Id };
        db.ConstructionTeams.Add(team);
        await db.SaveChangesAsync();
        db.TeamMembers.AddRange(
            new TeamMember { TeamId = team.Id, EmployeeId = leader.Id, RoleInTeam = "Đội trưởng" },
            new TeamMember { TeamId = team.Id, EmployeeId = worker.Id, RoleInTeam = "Công nhân" },
            new TeamMember { TeamId = team.Id, EmployeeId = worker.Id, RoleInTeam = "Công nhân",
                IsActive = false, JoinedAt = today.AddMonths(-2), LeftAt = today.AddMonths(-1) });
        db.ConstructionTeams.Add(new ConstructionTeam { ProjectId = current.Id, Name = "[DEMO] Tổ ngừng hoạt động",
            Description = "Phạm vi: công việc đã kết thúc", IsActive = false });
        db.TaskProgressHistories.Add(new TaskProgressHistory
        {
            TaskId = tasks[3].Id, PreviousStatus = TaskStatus.Assigned, NewStatus = TaskStatus.InProgress,
            PreviousPercentComplete = 0, NewPercentComplete = 45, UpdatedById = UserId("sm"),
            UpdatedAt = today.AddDays(-1), Note = "Cập nhật khối lượng mẫu"
        });
        var stock = new MaterialTransaction { ProjectId = current.Id, TaskId = tasks[6].Id, MaterialId = material.Id,
            Type = MaterialTransactionType.Receipt, Quantity = 100, QuantityBefore = 0, QuantityAfter = 100,
            PerformedById = UserId("ms"), Notes = "[DEMO] Phiếu kho nội bộ", CreatedAt = today.AddHours(2) };
        var assignment = new EquipmentAssignment { ProjectId = current.Id, TaskId = tasks[7].Id, EquipmentId = machine.Id,
            AssignedToId = UserId("worker"), HandedOverById = UserId("sm"), HandoverCondition = EquipmentCondition.Good,
            HandedOverAt = today.AddDays(-1), Notes = "[DEMO] Bàn giao thiết bị",
            ReturnedAt = isClosed ? today.AddHours(7) : null, ReturnedById = isClosed ? UserId("worker") : null,
            ReturnCondition = isClosed ? EquipmentCondition.Good : null };
        db.MaterialTransactions.Add(stock);
        db.EquipmentAssignments.Add(assignment);
        await db.SaveChangesAsync();
        db.ConstructionLogs.Add(new ConstructionLog { ProjectId = current.Id, CreatedById = UserId("sm"),
            LogCode = "DEMO-CONFIRMED-" + current.Id, LogDate = today, Status = ConstructionLogStatus.Confirmed,
            CreatedAt = today.AddHours(2), ConfirmedById = UserId("se"), ConfirmedAt = today.AddHours(4),
            Activities = [new ConstructionLogActivity { TaskId = task.Id, WorkItemId = child.Id,
                ActivityDescription = "[DEMO] Đổ bê tông móng", PlannedQuantity = 20, ActualQuantity = 9, Unit = "m3" }],
            Workforces = [new ConstructionLogWorkforce { ConstructionTeamId = team.Id,
                EmployeeNameSnapshot = team.Name, RoleOrTrade = "Công nhân kết cấu", Headcount = 6 }],
            Materials = [new ConstructionLogMaterial { MaterialId = material.Id, MaterialTransactionId = stock.Id,
                MaterialNameSnapshot = material.Name, QuantityUsed = 20, Unit = "kg" }],
            Equipments = [new ConstructionLogEquipment { EquipmentId = machine.Id, EquipmentAssignmentId = assignment.Id,
                EquipmentNameSnapshot = machine.Name, OperatingHours = 4 }] });
        db.EquipmentMaintenanceLogs.Add(new EquipmentMaintenanceLog { ProjectId = current.Id, EquipmentId = machine.Id,
            MaintenanceType = "Repair", PerformedAt = today, Cost = 12500000m, Notes = "[DEMO] Tham chiếu bảo trì",
            CreatedByUserId = UserId("sm") });
        var now = today.AddHours(3);
        db.Incidents.AddRange(
            new Incident { ProjectId = current.Id, TaskId = tasks[8].Id, IncidentCode = "DEMO-PUBLIC",
                Title = "[DEMO] Sự cố công khai", Description = "Kiểm tra bề mặt bê tông",
                ReportedById = UserId("se"), AssignedToId = UserId("sm"), IsInternal = false, OccurredAt = now, CreatedAt = now,
                Status = isClosed ? IncidentStatus.Closed : IncidentStatus.Open, ResolvedAt = isClosed ? now.AddHours(1) : null,
                Resolution = isClosed ? "Đã xử lý" : null },
            new Incident { ProjectId = current.Id, TaskId = tasks[8].Id, IncidentCode = "DEMO-INTERNAL",
                Title = "[DEMO] Sự cố nội bộ", Description = "Ghi chú nội bộ QA/QC",
                ReportedById = UserId("se"), AssignedToId = UserId("sm"), IsInternal = true, OccurredAt = now, CreatedAt = now,
                Status = isClosed ? IncidentStatus.Closed : IncidentStatus.Open, ResolvedAt = isClosed ? now.AddHours(1) : null,
                Resolution = isClosed ? "Đã xử lý" : null });
        db.RfiRequests.Add(new RfiRequest { ProjectId = current.Id, TaskId = tasks[8].Id, RfiCode = "DEMO-RFI",
            Subject = "[DEMO] Làm rõ bố trí thép", Question = "Xác nhận cấu tạo móng.",
            CreatedById = UserId("se"), CreatedAt = now, IsMaterialsRelated = true,
            Status = isClosed ? RfiStatus.Closed : RfiStatus.Open, ClosedAt = isClosed ? now.AddHours(1) : null,
            ClosedById = isClosed ? UserId("se") : null });
        var inspection = new InspectionRequest { ProjectId = current.Id, TaskId = task.Id, InspectionCode = "DEMO-INSPECTION",
            RequestedById = UserId("sm"), InspectedById = UserId("se"), RequestedAt = now,
            InspectedAt = now, Result = InspectionResult.Passed, IsMaterialsRelated = true,
            AcceptedAt = now, AcceptedById = UserId("se"), AcceptanceDocumentVersionId = docVersion.Id };
        db.InspectionRequests.Add(inspection);
        if (current.ProjectCode == activeCode)
            db.QualityDocumentLinks.Add(new QualityDocumentLink
            {
                InspectionRequest = inspection, ProjectDocumentId = document.Id, DocumentVersionId = docVersion.Id,
                LinkedById = UserId("se"), LinkedAt = now, Note = "[DEMO] Biên bản nghiệm thu mẫu."
            });
        var budget = new ProjectBudgetVersion { ProjectId = current.Id, VersionNo = 1, TotalBudgetAmount = 1000000000m,
            EffectiveDate = today.AddHours(-7), Status = BudgetVersionStatus.Approved, ChangeReason = "[DEMO] Dự toán mẫu",
            CreatedById = UserId("pm"), ApprovedById = UserId("pd"), ApprovedAt = now, CreatedAt = now.AddDays(-1),
            Allocations = [new ProjectBudgetAllocation { WorkItemId = child.Id, CategoryType = ExpenseCategory.Materials,
                AllocatedAmount = 700000000m }] };
        db.ProjectBudgetVersions.Add(budget);
        ProjectExpense Expense(string name, decimal amount, ExpenseStatus? status) => new()
        {
            ProjectId = current.Id, WorkItemId = child.Id, TaskId = tasks[9].Id, RecordedById = UserId("pm"),
            ExpenseCode = status.HasValue ? "DEMO-" + status : null, Category = "Materials",
            CategoryType = ExpenseCategory.Materials, Discipline = ExpenseDiscipline.Materials,
            Description = "[DEMO] " + name, Amount = amount, ExpenseDate = status.HasValue ? today.AddHours(-7) : today,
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
            HandoverCode = "DEMO-HANDOVER", Title = "[DEMO] Bàn giao nội bộ móng",
            HandedOverById = UserId("sm"), ReceivedByName = "Chỉ huy công trường", HandoverType = HandoverType.InternalHandover,
            Status = HandoverStatus.Draft, HandoverDate = today.AddHours(-7),
            Items = [new HandoverItem { TaskId = task.Id, WorkItemId = child.Id, ItemDescription = "Kết cấu móng", Unit = "m3", DeliveredQuantity = 9 }],
            Checklist = [new HandoverChecklistItem { ItemTitle = "Kiểm tra phạm vi", Domain = ChecklistDomain.Site, IsMandatory = true }],
            Documents = [new HandoverDocumentLink { ProjectDocumentId = document.Id, DocumentVersionId = docVersion.Id,
                DocumentRole = "TransferMinute", LinkedById = UserId("pm"), LinkedAt = now }],
            Inspections = [new HandoverInspectionLink { InspectionRequest = inspection, LinkedById = UserId("pm"), LinkedAt = now }] });
        await db.SaveChangesAsync();
    }
    var demoProject = projects.Single(item => item.ProjectCode == activeCode);
    var demoTask = await db.Tasks.Where(item => item.ProjectId == demoProject.Id && item.Status == TaskStatus.InProgress)
        .OrderBy(item => item.Id).FirstAsync();
    var demoDocument = await db.ProjectDocuments.Include(item => item.Versions)
        .SingleAsync(item => item.ProjectId == demoProject.Id);
    var demoVersion = demoDocument.Versions.Single();
    var demoContract = await db.Contracts.SingleAsync(item => item.Id == demoDocument.ContractId);
    var clientParty = new ContractParty { Code = "DEMO-CLIENT", Name = organization, PartyRole = ContractPartyRole.Client };
    demoContract.ClientParty = clientParty;
    demoContract.OriginalValue = 1150000000m;
    var managerUserId = UserId("pm");
    var managerMember = await db.ProjectMembers.SingleAsync(item =>
        item.ProjectId == demoProject.Id && item.UserId == managerUserId);
    db.ProjectMemberRoleAssignments.Add(new ProjectMemberRoleAssignment
    {
        ProjectMemberId = managerMember.Id, ProjectRoleCode = ProjectRoleCode.ProjectManager,
        StartedAt = today.AddMonths(-1)
    });
    var demoIncident = await db.Incidents.SingleAsync(item =>
        item.ProjectId == demoProject.Id && item.IncidentCode == "DEMO-PUBLIC");
    var demoRfi = await db.RfiRequests.SingleAsync(item =>
        item.ProjectId == demoProject.Id && item.RfiCode == "DEMO-RFI");
    var predecessor = await db.Tasks.Where(item => item.ProjectId == demoProject.Id && item.Id != demoTask.Id)
        .OrderBy(item => item.Id).FirstAsync();
    db.TaskDependencies.Add(new TaskDependency
    {
        TaskId = demoTask.Id, PredecessorTaskId = predecessor.Id, CreatedById = UserId("pm"), CreatedAt = today
    });
    db.TaskComments.Add(new TaskComment
    {
        TaskId = demoTask.Id, AuthorId = UserId("sm"), Content = "[DEMO] Theo dõi tiến độ thi công.",
        ProgressSnapshot = demoTask.PercentComplete, CreatedAt = today
    });
    db.RfiTaskLinks.Add(new RfiTaskLink
    {
        RfiRequestId = demoRfi.Id, TaskId = demoTask.Id, Note = "[DEMO] Công việc liên quan."
    });
    db.QualityDocumentLinks.Add(new QualityDocumentLink
    {
        IncidentId = demoIncident.Id, ProjectDocumentId = demoDocument.Id, DocumentVersionId = demoVersion.Id,
        LinkedById = UserId("se"), LinkedAt = today, Note = "[DEMO] Minh chứng sự cố."
    });
    db.PunchListItems.Add(new PunchListItem
    {
        IncidentId = demoIncident.Id, Description = "[DEMO] Kiểm tra và khắc phục bề mặt bê tông.",
        AssignedToId = UserId("worker"), DueDate = today.AddDays(2), Status = PunchListStatus.Open,
        History = [new PunchListHistory
        {
            FromStatus = PunchListStatus.Open, ToStatus = PunchListStatus.Open, ActionType = "Created",
            ChangedById = UserId("sm"), ActorDisplayName = "[DEMO] Site Manager", ChangedAt = today
        }]
    });
    foreach (var status in new[] { PunchListStatus.InProgress, PunchListStatus.Resolved, PunchListStatus.Verified })
    {
        var item = new PunchListItem
        {
            IncidentId = demoIncident.Id, Description = "[DEMO] Khắc phục chất lượng: " + status,
            AssignedToId = UserId("worker"), DueDate = today.AddDays(2), Status = status,
            Resolution = status is PunchListStatus.Resolved or PunchListStatus.Verified ? "[DEMO] Đã khắc phục." : null,
            VerifiedById = status == PunchListStatus.Verified ? UserId("pm") : null,
            VerifiedAt = status == PunchListStatus.Verified ? today.AddHours(6) : null,
            VerificationNote = status == PunchListStatus.Verified ? "[DEMO] Đã kiểm tra độc lập." : null
        };
        item.History.Add(new PunchListHistory
        {
            FromStatus = PunchListStatus.Open, ToStatus = PunchListStatus.Open, ActionType = "Created",
            ChangedById = UserId("pm"), ActorDisplayName = "[DEMO] Project Manager", ChangedAt = today.AddHours(3)
        });
        item.History.Add(new PunchListHistory
        {
            FromStatus = PunchListStatus.Open, ToStatus = PunchListStatus.InProgress, ActionType = "Updated",
            ChangedById = UserId("pm"), ActorDisplayName = "[DEMO] Project Manager", ChangedAt = today.AddHours(4)
        });
        if (status is PunchListStatus.Resolved or PunchListStatus.Verified)
            item.History.Add(new PunchListHistory
            {
                FromStatus = PunchListStatus.InProgress, ToStatus = PunchListStatus.Resolved, ActionType = "Updated",
                ChangedById = UserId("worker"), ActorDisplayName = "[DEMO] Worker",
                ChangedAt = today.AddHours(5), Note = item.Resolution
            });
        if (status == PunchListStatus.Verified)
            item.History.Add(new PunchListHistory
            {
                FromStatus = PunchListStatus.Resolved, ToStatus = PunchListStatus.Verified, ActionType = "Updated",
                ChangedById = UserId("pm"), ActorDisplayName = "[DEMO] Project Manager",
                ChangedAt = today.AddHours(6), Note = item.VerificationNote
            });
        db.PunchListItems.Add(item);
    }
    db.IncidentHistories.Add(new IncidentHistory
    {
        IncidentId = demoIncident.Id, FromStatus = IncidentStatus.Open, ToStatus = IncidentStatus.Open,
        ActionType = "Created", ChangedById = UserId("se"), ActorDisplayName = "[DEMO] Supervising Engineer",
        ChangedAt = today.AddHours(3), Note = "[DEMO] Ghi nhận sự cố."
    });
    db.RfiHistories.Add(new RfiHistory
    {
        RfiRequestId = demoRfi.Id, FromStatus = RfiStatus.Open, ToStatus = RfiStatus.Open,
        ActionType = "Created", ChangedById = UserId("se"), ActorDisplayName = "[DEMO] Supervising Engineer",
        ChangedAt = today.AddHours(3), Note = "[DEMO] Gửi yêu cầu làm rõ."
    });
    var demoInspection = await db.InspectionRequests.SingleAsync(item =>
        item.ProjectId == demoProject.Id && item.InspectionCode == "DEMO-INSPECTION");
    db.InspectionHistories.Add(new InspectionHistory
    {
        InspectionRequestId = demoInspection.Id, Result = InspectionResult.Passed,
        FromResult = InspectionResult.Pending, ToResult = InspectionResult.Passed,
        InspectedById = UserId("se"), InspectedAt = today.AddHours(3), ActionType = "Inspect",
        ActorDisplayName = "[DEMO] Supervising Engineer", SummaryVietnamese = "[DEMO] Đã kiểm tra đạt."
    });
    var demoLog = await db.ConstructionLogs.SingleAsync(item =>
        item.ProjectId == demoProject.Id && item.LogCode == "DEMO-CONFIRMED-" + demoProject.Id);
    db.ConstructionLogHistories.Add(new ConstructionLogHistory
    {
        ConstructionLogId = demoLog.Id, ActorId = UserId("se"), ActorNameSnapshot = "[DEMO] Supervising Engineer",
        Action = "Confirm", FromStatus = ConstructionLogStatus.Submitted, ToStatus = ConstructionLogStatus.Confirmed,
        SummaryVietnamese = "[DEMO] Xác nhận nhật ký.", OccurredAt = today.AddHours(4)
    });
    var demoExpense = await db.ProjectExpenses.SingleAsync(item =>
        item.ProjectId == demoProject.Id && item.ExpenseCode == "DEMO-Draft");
    db.ExpenseHistories.Add(new ExpenseHistory
    {
        ProjectExpenseId = demoExpense.Id, ActionType = "Created", ToStatus = nameof(ExpenseStatus.Draft),
        AmountSnapshot = demoExpense.Amount, ActorId = UserId("pm"), ActorNameSnapshot = "[DEMO] Project Manager",
        CreatedAt = today
    });
    var demoHandover = await db.ProjectHandovers.SingleAsync(item =>
        item.ProjectId == demoProject.Id && item.HandoverCode == "DEMO-HANDOVER");
    db.HandoverHistories.Add(new HandoverHistory
    {
        ProjectHandoverId = demoHandover.Id, ActionType = "Created", ToStatus = nameof(HandoverStatus.Draft),
        ActorId = UserId("sm"), ActorNameSnapshot = "[DEMO] Site Manager", CreatedAt = today
    });
    db.ChecklistTemplateVersions.Add(new ChecklistTemplateVersion
    {
        ProjectId = demoProject.Id, HandoverType = HandoverType.InternalHandover, VersionNo = 1,
        DefinitionJson = System.Text.Json.JsonSerializer.Serialize(ProjectHandoverService.DefaultChecklist(HandoverType.InternalHandover)),
        PublishedById = UserId("pm"), PublishedAt = today, Reason = "[DEMO] Mẫu checklist bàn giao."
    });
    db.ContractAuditLogs.Add(new ContractAuditLog
    {
        ContractId = demoContract.Id, Action = "Created", PerformedById = UserId("pm"),
        PerformedAt = today.AddDays(-21), Comment = "[DEMO] Tạo hợp đồng mẫu."
    });
    db.DocumentAuditLogs.Add(new DocumentAuditLog
    {
        DocumentId = demoDocument.Id, DocumentCode = demoDocument.DocumentCode, VersionNumber = 1,
        Action = "Created", PerformedById = UserId("pm"), ActorUserId = UserId("pm"),
        ActorDisplayName = "[DEMO] Project Manager", ActorRole = RoleNames.ProjectManager,
        PerformedAt = today.AddDays(-1), CreatedAt = today.AddDays(-1)
    });
    db.DocumentApprovalLogs.Add(new DocumentApprovalLog
    {
        DocumentId = demoDocument.Id, DocumentVersionId = demoVersion.Id, StepNumber = 2,
        Action = "Approve", ActorUserId = UserId("pd"), ActorRole = RoleNames.ProjectDirector,
        CreatedAt = today.AddHours(1), CommentOrReason = "[DEMO] Phê duyệt tài liệu."
    });
    var demoEquipment = await db.Equipment.SingleAsync(item => item.EquipmentCode == "DEMO-MACHINE-" + demoProject.Id);
    db.EquipmentAuditLogs.Add(new EquipmentAuditLog
    {
        EquipmentId = demoEquipment.Id, Action = "Created", NewValue = demoEquipment.Name,
        ActorUserId = UserId("ms"), ActorRole = RoleNames.MaterialsStaff, ProjectId = demoProject.Id, OccurredAt = today
    });
    db.HrAuditLogs.Add(new HrAuditLog
    {
        EntityType = nameof(Employee), EntityId = worker.Id, Action = "Created", PerformedByUserId = UserId("pm"),
        PerformedAt = today.AddMonths(-2), Detail = "[DEMO] Tạo hồ sơ nhân sự."
    });
    db.TaskAuditLogs.Add(new TaskAuditLog
    {
        TaskId = demoTask.Id, Action = "ProgressUpdated", FieldName = nameof(TaskEntity.PercentComplete),
        OldValue = "0", NewValue = "45", PerformedById = UserId("sm"), PerformedAt = today.AddDays(-1)
    });
    await File.WriteAllBytesAsync(Path.Combine(documentDirectory, "demo-evidence-v2.pdf"), revisedDocumentBytes);
    foreach (var status in Enum.GetValues<DocumentApprovalStatus>())
    {
        var multiVersion = status == DocumentApprovalStatus.Draft;
        DocumentVersion Version(int number, byte[] bytes, string file, bool current) => new()
        {
            VersionNumber = number, OriginalFileName = file, StoredFileName = file,
            RelativeStoragePath = "Documents/DemoSeed/" + file, FileExtension = ".pdf",
            ContentType = "application/pdf", FileSize = bytes.Length, FileSizeBytes = bytes.Length,
            Sha256Hash = Convert.ToHexString(SHA256.HashData(bytes)), ApprovalStatus = status,
            UploadedById = UserId("pm"), CreatedByUserId = UserId("pm"), IsCurrent = current
        };
        var currentFile = multiVersion ? "demo-evidence-v2.pdf" : "demo-evidence.pdf";
        var currentBytes = multiVersion ? revisedDocumentBytes : documentBytes;
        var document = new ProjectDocument
        {
            ProjectId = demoProject.Id, DocumentCode = "DEMO-DOC-" + status,
            Title = "[DEMO] Tài liệu " + status, Category = "Technical",
            FileName = currentFile, StoredFileName = currentFile, ContentType = "application/pdf",
            FileSize = currentBytes.Length, UploadedById = UserId("pm"), CreatedByUserId = UserId("pm"),
            CurrentVersionNumber = multiVersion ? 2 : 1, ApprovalStatus = status,
            ApprovedById = status == DocumentApprovalStatus.Approved ? UserId("pd") : null,
            ApprovedAt = status == DocumentApprovalStatus.Approved ? today : null,
            RejectionReason = status == DocumentApprovalStatus.Rejected ? "Cần bổ sung nội dung." : null
        };
        if (multiVersion) document.Versions.Add(Version(1, documentBytes, "demo-evidence.pdf", false));
        document.Versions.Add(Version(multiVersion ? 2 : 1, currentBytes, currentFile, true));
        db.ProjectDocuments.Add(document);
    }
    byte[] spreadsheetBytes;
    using (var workbook = new XLWorkbook())
    using (var stream = new MemoryStream())
    {
        var sheet = workbook.AddWorksheet("Du lieu mau");
        sheet.Cell(1, 1).Value = "Tai lieu minh chung demo";
        sheet.Cell(2, 1).Value = 42;
        workbook.SaveAs(stream);
        spreadsheetBytes = stream.ToArray();
    }
    byte[] wordBytes;
    using (var stream = new MemoryStream())
    {
        using (var word = WordprocessingDocument.Create(stream, DocumentFormat.OpenXml.WordprocessingDocumentType.Document))
        {
            var part = word.AddMainDocumentPart();
            part.Document = new DocumentFormat.OpenXml.Wordprocessing.Document(
                new DocumentFormat.OpenXml.Wordprocessing.Body(
                    new DocumentFormat.OpenXml.Wordprocessing.Paragraph(
                        new DocumentFormat.OpenXml.Wordprocessing.Run(
                            new DocumentFormat.OpenXml.Wordprocessing.Text("Tai lieu minh chung demo")))));
            part.Document.Save();
        }
        wordBytes = stream.ToArray();
    }
    var pngBytes = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAIAAAACCAIAAAD91JpzAAAAEklEQVR4nGPUqXVjYGBgYgADAAtEAPMkxE4IAAAAAElFTkSuQmCC");
    var webpBytes = Convert.FromBase64String("UklGRjQAAABXRUJQVlA4ICgAAACQAQCdASoCAAIAAUAmJaACdLoAA5gA/u92113i0o1/8gx7BfG7dgAA");
    var sampleDirectory = Path.Combine(projectRoot, "tests", "Task12SeedTool", "SeedFiles");
    var jpegBytes = await File.ReadAllBytesAsync(Path.Combine(sampleDirectory, "demo.jpg"));
    var fileSamples = new[]
    {
        (".xlsx", spreadsheetBytes), (".docx", wordBytes), (".png", pngBytes),
        (".doc", await File.ReadAllBytesAsync(Path.Combine(sampleDirectory, "demo.doc"))),
        (".xls", await File.ReadAllBytesAsync(Path.Combine(sampleDirectory, "demo.xls"))),
        (".ppt", await File.ReadAllBytesAsync(Path.Combine(sampleDirectory, "demo.ppt"))),
        (".pptx", await File.ReadAllBytesAsync(Path.Combine(sampleDirectory, "demo.pptx"))),
        (".jpg", jpegBytes), (".jpeg", jpegBytes)
    };
    foreach (var (extension, bytes) in fileSamples)
    {
        var fileName = "demo-evidence" + extension;
        using var stream = new MemoryStream(bytes);
        var upload = new Microsoft.AspNetCore.Http.FormFile(stream, 0, bytes.Length, "file", fileName);
        var validation = ConstructionProjectManagement.Helpers.FileValidationHelper.Validate(upload);
        if (!validation.Valid) throw new InvalidOperationException($"Tệp {fileName}: {validation.Error}");
        await File.WriteAllBytesAsync(Path.Combine(documentDirectory, fileName), bytes);
        var contentType = ConstructionProjectManagement.Helpers.FileValidationHelper.GetContentType(extension);
        db.ProjectDocuments.Add(new ProjectDocument
        {
            ProjectId = demoProject.Id, DocumentCode = "DEMO-FILE-" + extension.TrimStart('.').ToUpperInvariant(),
            Title = "[DEMO] Minh chứng " + extension, Category = "Technical",
            FileName = fileName, StoredFileName = fileName, ContentType = contentType, FileSize = bytes.Length,
            UploadedById = UserId("pm"), CreatedByUserId = UserId("pm"),
            Versions = [new DocumentVersion
            {
                VersionNumber = 1, OriginalFileName = fileName, StoredFileName = fileName,
                RelativeStoragePath = "Documents/DemoSeed/" + fileName, FileExtension = extension,
                ContentType = contentType, FileSize = bytes.Length, FileSizeBytes = bytes.Length,
                Sha256Hash = Convert.ToHexString(SHA256.HashData(bytes)), UploadedById = UserId("pm"),
                CreatedByUserId = UserId("pm"), IsCurrent = true
            }]
        });
    }
    var demoMaterial = await db.Materials.SingleAsync(item => item.MaterialCode == "DEMO-STEEL-" + demoProject.Id);
    db.MaterialAuditLogs.Add(new MaterialAuditLog
    {
        EntityType = nameof(Material), EntityId = demoMaterial.Id, ProjectId = demoProject.Id,
        Action = "Created", PerformedByUserId = UserId("ms"), PerformedAt = today,
        Detail = "[DEMO] Tạo vật tư và ghi nhận tồn kho."
    });
    var demoWorkItem = await db.WorkItems.SingleAsync(item => item.ProjectId == demoProject.Id && item.WbsCode == "DEMO-01.01");
    foreach (var status in Enum.GetValues<WbsItemStatus>())
        db.WorkItems.Add(new WorkItem
        {
            ProjectId = demoProject.Id, ProjectPhaseId = demoWorkItem.ProjectPhaseId,
            ParentWorkItemId = demoWorkItem.Id, Level = 3, SequenceOrder = (int)status + 1,
            WbsCode = "DEMO-01.01." + ((int)status + 1).ToString("D2"), Name = "[DEMO] Hạng mục " + status,
            Status = status, IsArchived = status == WbsItemStatus.Archived,
            ArchivedAt = status == WbsItemStatus.Archived ? today : null,
            ArchivedByUserId = status == WbsItemStatus.Archived ? UserId("pm") : null,
            StatusBeforeArchive = status == WbsItemStatus.Archived ? WbsItemStatus.Completed : null
        });
    foreach (var status in new[] { EquipmentStatus.Maintenance, EquipmentStatus.Damaged, EquipmentStatus.Lost, EquipmentStatus.Decommissioned })
        db.Equipment.Add(new Equipment
        {
            EquipmentCode = "DEMO-" + status.ToString().ToUpperInvariant(),
            Name = "[DEMO] Thiết bị " + status, Status = status,
            IsActive = status != EquipmentStatus.Decommissioned
        });
    foreach (var status in Enum.GetValues<MaterialRequestStatus>())
    {
        var approved = status is MaterialRequestStatus.Approved or MaterialRequestStatus.Issued;
        var issued = status == MaterialRequestStatus.Issued;
        var request = new MaterialRequest
        {
            ProjectId = demoProject.Id, TaskId = demoTask.Id, RequestedById = UserId("sm"),
            RequestedAt = today, Status = status, ApprovedById = approved ? UserId("pm") : null,
            ApprovedAt = approved ? today.AddHours(1) : null,
            RejectedById = status == MaterialRequestStatus.Rejected ? UserId("pm") : null,
            RejectedAt = status == MaterialRequestStatus.Rejected ? today.AddHours(1) : null,
            RejectionReason = status == MaterialRequestStatus.Rejected ? "Điều chỉnh nhu cầu mẫu." : null,
            IssuedById = issued ? UserId("ms") : null, IssuedAt = issued ? today.AddHours(2) : null,
            ReceiverName = issued ? "Đại diện đội thi công" : null,
            Items = [new MaterialRequestItem { MaterialId = demoMaterial.Id, QuantityRequested = 5, QuantityIssued = issued ? 5 : 0 }]
        };
        if (issued)
        {
            request.Transactions.Add(new MaterialTransaction
            {
                MaterialId = demoMaterial.Id, ProjectId = demoProject.Id, TaskId = demoTask.Id,
                Quantity = -5, QuantityBefore = 100, QuantityAfter = 95, Type = MaterialTransactionType.Issue,
                PerformedById = UserId("ms"), CreatedAt = today.AddHours(2)
            });
            demoMaterial.CurrentStock = 95;
        }
        db.MaterialRequests.Add(request);
    }
    foreach (var status in new[] { ProjectStatus.Draft, ProjectStatus.Planning, ProjectStatus.OnHold })
        db.Projects.Add(new Project
        {
            ProjectCode = "DEMO-STATE-" + status, Name = "[DEMO] Dự án " + status,
            Status = status, StartDate = today, ExpectedEndDate = today.AddMonths(3)
        });
#pragma warning disable CS0618
    foreach (var status in Enum.GetValues<ContractStatus>())
        db.Contracts.Add(new Contract
        {
            ProjectId = demoProject.Id, ContractNumber = "DEMO-STATUS-" + status,
            Title = "[DEMO] Hợp đồng " + status, Status = status, CreatedById = UserId("pm"),
            OriginalValue = 100000000m, CurrentValue = 100000000m, ContractValue = 100000000m,
            EffectiveDate = today.AddMonths(-1), EndDate = status == ContractStatus.Completed ? today.AddDays(-1) : today.AddDays(10),
            ContractProjects = [new ContractProject { ProjectId = demoProject.Id, AllocatedValue = 100000000m }]
        });
#pragma warning restore CS0618
    var logDirectory = Path.Combine(repoRoot, "App_Data", "ConstructionLogs");
    Directory.CreateDirectory(logDirectory);
    await File.WriteAllBytesAsync(Path.Combine(logDirectory, "demo-site.pdf"), documentBytes);
    await File.WriteAllBytesAsync(Path.Combine(logDirectory, "demo-site.png"), pngBytes);
    await File.WriteAllBytesAsync(Path.Combine(logDirectory, "demo-site.webp"), webpBytes);
    demoLog.Attachments.Add(new ConstructionLogAttachment
    {
        FileName = "demo-site.png", StorageName = "demo-site.png", ContentType = "image/png",
        FileSize = pngBytes.Length, UploadedById = UserId("sm"), Caption = "[DEMO] Ảnh hiện trường"
    });
    demoLog.Attachments.Add(new ConstructionLogAttachment
    {
        FileName = "demo-site.webp", StorageName = "demo-site.webp", ContentType = "image/webp",
        FileSize = webpBytes.Length, UploadedById = UserId("sm"), Caption = "[DEMO] Ảnh hiện trường"
    });
    foreach (var status in Enum.GetValues<ConstructionLogStatus>().Where(value => value != ConstructionLogStatus.Confirmed))
        db.ConstructionLogs.Add(new ConstructionLog
        {
            ProjectId = demoProject.Id, CreatedById = UserId("sm"), LogDate = today,
            LogCode = "DEMO-LOG-" + status, Status = status, SiteArea = "Khu móng",
            Weather = "Nắng", WorkPerformed = "Kiểm tra công tác thi công mẫu",
            ConfirmedById = status == ConstructionLogStatus.Locked ? UserId("se") : null,
            ConfirmedAt = status == ConstructionLogStatus.Locked ? today.AddHours(3) : null,
            ApprovedById = status == ConstructionLogStatus.Locked ? UserId("pd") : null,
            ApprovedAt = status == ConstructionLogStatus.Locked ? today.AddHours(4) : null,
            Attachments = [new ConstructionLogAttachment
            {
                FileName = "demo-site.pdf", StorageName = "demo-site.pdf", ContentType = "application/pdf",
                FileSize = documentBytes.Length, UploadedById = UserId("sm"), Caption = "Minh chứng hiện trường"
            }]
        });
    foreach (var status in new[] { IncidentStatus.InProgress, IncidentStatus.Resolved })
        db.Incidents.Add(new Incident
        {
            ProjectId = demoProject.Id, TaskId = demoTask.Id, IncidentCode = "DEMO-" + status,
            Title = "[DEMO] Sự cố " + status, Description = "Theo dõi sự cố mẫu", ReportedById = UserId("se"),
            AssignedToId = UserId("sm"), Status = status, Severity = IncidentSeverity.High,
            CreatedAt = today, OccurredAt = today, DueAt = today.AddDays(1),
            Resolution = status == IncidentStatus.Resolved ? "Đã xử lý" : null,
            ResolvedAt = status == IncidentStatus.Resolved ? today.AddHours(5) : null
        });
    foreach (var severity in Enum.GetValues<IncidentSeverity>())
        db.Incidents.Add(new Incident
        {
            ProjectId = demoProject.Id, TaskId = demoTask.Id, IncidentCode = "DEMO-SEVERITY-" + severity,
            Title = "[DEMO] Sự cố mức " + severity, Description = "[DEMO] Theo dõi mức độ sự cố.",
            ReportedById = UserId("se"), AssignedToId = UserId("sm"), Status = IncidentStatus.Open,
            Severity = severity, Priority = (IncidentPriority)(int)severity, Category = IncidentCategory.Quality,
            CreatedAt = today, OccurredAt = today, DueAt = today.AddDays(1)
        });
    db.RfiRequests.Add(new RfiRequest
    {
        ProjectId = demoProject.Id, TaskId = demoTask.Id, RfiCode = "DEMO-ANSWERED",
        Subject = "[DEMO] Làm rõ thiết kế", Question = "Xác nhận phương án mẫu.",
        CreatedById = UserId("se"), AssignedToId = UserId("pm"), CreatedAt = today,
        Status = RfiStatus.Answered, RespondedById = UserId("pm"), RespondedAt = today.AddHours(2),
        Response = "Đã xác nhận phương án.",
        Responses = [new RfiResponse { RevisionNo = 1, ResponseText = "Đã xác nhận phương án.",
            RespondedById = UserId("pm"), ActorDisplayName = "Quản lý dự án", RespondedAt = today.AddHours(2) }]
    });
    db.InspectionRequests.AddRange(new[] { InspectionResult.Pending, InspectionResult.Failed }.Select(result =>
        new InspectionRequest
        {
            ProjectId = demoProject.Id, TaskId = demoTask.Id, InspectionCode = "DEMO-" + result,
            RequestedById = UserId("sm"), RequestedAt = today, Result = result,
            InspectedById = result == InspectionResult.Failed ? UserId("se") : null,
            InspectedAt = result == InspectionResult.Failed ? today.AddHours(4) : null,
            CorrectiveAction = result == InspectionResult.Failed ? "Khắc phục trước khi nghiệm thu lại." : null
        }));
    var amendment = new ContractAmendment
    {
        ContractId = demoDocument.ContractId!.Value, AmendmentNumber = "DEMO-ADD-01",
        Title = "[DEMO] Điều chỉnh phạm vi", ChangeDescription = "Bổ sung công việc mẫu.",
        EffectiveDate = today, ValueAdjustment = 50000000m, CreatedById = UserId("pm"),
        ApprovalStatus = AmendmentApprovalStatus.Approved, ApprovedById = UserId("pd"),
        ApprovedAt = today, IsApplied = true
    };
    db.ContractAmendments.Add(amendment);
    db.ContractValueHistories.Add(new ContractValueHistory
    {
        ContractId = demoContract.Id, Amendment = amendment, PreviousValue = 1150000000m,
        AdjustmentAmount = 50000000m, NewValue = 1200000000m, RecordedAt = today,
        RecordedById = UserId("pd"), Note = "[DEMO] Phê duyệt phụ lục."
    });
    db.ProjectExpenses.Add(new ProjectExpense
    {
        ProjectId = demoProject.Id, Category = "Materials", CategoryType = ExpenseCategory.Materials,
        Discipline = ExpenseDiscipline.Materials, Description = "[DEMO] Chi phí bị từ chối", Amount = 1000000m,
        ExpenseCode = "DEMO-REJECTED", ExpenseDate = today, Status = ExpenseStatus.Rejected,
        RecordedById = UserId("pm"), RejectionReason = "Chứng từ chưa đầy đủ."
    });
    db.ProjectHandovers.AddRange(new[] { HandoverStatus.Submitted, HandoverStatus.Rejected }.Select(status =>
        new ProjectHandover
        {
            ProjectId = demoProject.Id, Title = "[DEMO] Bàn giao " + status,
            HandoverCode = "DEMO-" + status, HandoverType = HandoverType.InternalHandover,
            Status = status, HandedOverById = UserId("sm"), ReceivedByName = "Đại diện dự án",
            HandoverDate = today, SubmittedAt = today,
            RejectionReason = status == HandoverStatus.Rejected ? "Cần bổ sung hồ sơ." : null,
            Documents = [new HandoverDocumentLink { ProjectDocumentId = demoDocument.Id,
                DocumentVersionId = demoVersion.Id, DocumentRole = "TransferMinute", LinkedById = UserId("pm"), LinkedAt = today }]
        }));
    await db.SaveChangesAsync();
    await tx.CommitAsync();
    db.ChangeTracker.Clear();
}

foreach (var account in accounts)
{
    var user = await users.FindByIdAsync(UserId(account.Key));
    if (user is null || user.Email != Email(account.Key) || !await users.CheckPasswordAsync(user, password))
        throw new InvalidOperationException("Dữ liệu DEMO hoặc mật khẩu không khớp; không ghi đè.");
    var actualRoles = await users.GetRolesAsync(user);
    if (!actualRoles.Order().SequenceEqual(account.Roles.Order()))
        throw new InvalidOperationException("Role DEMO đã thay đổi; không ghi đè.");
}
var evidencePath = Path.Combine(repoRoot, "App_Data", "Documents", "DemoSeed", "demo-evidence.pdf");
if (!File.Exists(evidencePath) || (File.GetAttributes(evidencePath) & FileAttributes.ReparsePoint) != 0 ||
    !(await File.ReadAllBytesAsync(evidencePath)).SequenceEqual(documentBytes))
    throw new InvalidOperationException("Tài liệu minh chứng DEMO không còn nguyên vẹn.");
project = await db.Projects.SingleAsync(x => x.ProjectCode == activeCode);
var allProjects = await db.Projects.Where(x => allCodes.Contains(x.ProjectCode)).OrderBy(x => x.ProjectCode).ToArrayAsync();
if (allProjects.Length != allCodes.Length)
    throw new InvalidOperationException("Dữ liệu DEMO chưa đầy đủ; không ghi đè.");
if (!created)
{
    foreach (var current in allProjects)
        if (await db.Tasks.CountAsync(x => x.ProjectId == current.Id) != 12 ||
            await db.ReportSnapshots.CountAsync(x => x.ProjectId == current.Id && x.GeneratedById == prefix + "pm") < 8 ||
            !await db.InspectionRequests.AnyAsync(x => x.ProjectId == current.Id && x.InspectionCode == "DEMO-ACCEPTED"))
            throw new InvalidOperationException($"Bộ seed {current.ProjectCode} chưa hoàn chỉnh hoặc đã thay đổi; không ghi đè.");
    Console.WriteLine("Bộ seed đã tồn tại; không thay đổi dữ liệu.");
    return;
}
var filter = new ProgressSnapshotCreate
{
    ProjectIds = [project.Id], StartDate = reportDate.AddDays(-1),
    EndDate = reportDate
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
    var task = await db.Tasks.SingleAsync(x => x.ProjectId == current.Id && x.Title == "[DEMO] 12 - Nghiệm thu cốt thép");
    var document = await db.ProjectDocuments.Include(x => x.Versions)
        .SingleAsync(x => x.ProjectId == current.Id && x.DocumentCode == "DEMO-DOC-" + current.Id);
    var version = document.Versions.Single();
    var requestedAt = reportDate.AddHours(5);
    var recordedAt = DateTime.UtcNow;
    var inspection = new InspectionRequest
    {
        ProjectId = current.Id, TaskId = task.Id, InspectionCode = "DEMO-ACCEPTED",
        RequestedById = UserId("sm"), InspectedById = UserId("se"), AssignedAcceptanceToId = UserId("se"),
        AcceptedById = UserId("se"), AcceptanceDocumentVersionId = version.Id,
        AcceptanceNote = "[DEMO] Nghiệm thu nhập bổ sung sau khi chốt báo cáo",
        RequestedAt = requestedAt, InspectedAt = recordedAt, AcceptedAt = recordedAt, Result = InspectionResult.Passed
    };
    db.InspectionRequests.Add(inspection);
    if (current.ProjectCode == activeCode)
        db.QualityDocumentLinks.Add(new QualityDocumentLink
        {
            InspectionRequest = inspection, ProjectDocumentId = document.Id, DocumentVersionId = version.Id,
            LinkedById = UserId("se"), LinkedAt = recordedAt, Note = "[DEMO] Biên bản nghiệm thu mẫu."
        });
    task.Status = TaskStatus.Completed;
    task.PercentComplete = 100;
    task.ActualEndDate = recordedAt;
    if (closedCodes.Contains(current.ProjectCode) && current.ProjectCode != "DEMO-CANCELLED")
    {
        var definitions = ProjectHandoverService.DefaultChecklist(HandoverType.ClientHandover);
        db.ProjectHandovers.Add(new ProjectHandover
        {
            ProjectId = current.Id, HandoverCode = "DEMO-CLOSE-" + current.Id,
            Title = "[DEMO] Bàn giao hoàn thành dự án", HandedOverById = UserId("pm"),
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
                EvidenceNote = "[DEMO] Minh chứng giả lập đã kiểm tra", CheckedById = UserId("sm"), CheckedAt = recordedAt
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
            var result = await new CompletionService(db).ArchiveProjectAsync(current.Id, UserId("pm"), "[DEMO] Dự án mẫu đã bàn giao");
            if (!result.Succeeded) throw new InvalidOperationException($"Không lưu trữ được dự án mẫu: {result.Error}");
        }
        else current.Status = index == 0 ? ProjectStatus.Completed : ProjectStatus.Cancelled;
    }
}
await db.SaveChangesAsync();
await db.Database.OpenConnectionAsync();
try
{
    await using var command = db.Database.GetDbConnection().CreateCommand();
    command.CommandText = "PRAGMA integrity_check";
    await using (var result = await command.ExecuteReaderAsync())
    {
        while (await result.ReadAsync())
            if (!string.Equals(result.GetString(0), "ok", StringComparison.Ordinal))
                throw new InvalidOperationException("Kiểm tra toàn vẹn SQLite thất bại: " + result.GetString(0));
    }
    command.CommandText = "PRAGMA foreign_key_check";
    await using (var result = await command.ExecuteReaderAsync())
        if (await result.ReadAsync())
            throw new InvalidOperationException("Kiểm tra khóa ngoại SQLite thất bại tại bảng " + result.GetString(0));
}
finally
{
    await db.Database.CloseConnectionAsync();
}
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
