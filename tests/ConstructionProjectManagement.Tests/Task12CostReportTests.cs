using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Helpers;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.Services;
using ConstructionProjectManagement.ViewModels;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TaskEntity = ConstructionProjectManagement.Models.Task;
using Task = System.Threading.Tasks.Task;
using System.Text.Json;
using ClosedXML.Excel;
using QuestPDF.Infrastructure;
using UglyToad.PdfPig;

namespace ConstructionProjectManagement.Tests;

public sealed class Task12CostReportTests : IAsyncLifetime
{
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private ApplicationDbContext db = null!;
    private Project project = null!;
    private readonly Dictionary<string, ApplicationUser> users = [];
    private CostReportService Service => new(db, TimeProvider.System, NullLogger<CostReportService>.Instance);
    private CostSnapshotService Snapshots => new(db, Service, TimeProvider.System, NullLogger<CostSnapshotService>.Instance);
    private CostReportFilter Filter => new()
    {
        ProjectId = project.Id, StartDate = new DateTime(2026, 3, 1), EndDate = new DateTime(2026, 3, 3)
    };

    public async Task InitializeAsync()
    {
        await connection.OpenAsync();
        db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options);
        await db.Database.MigrateAsync();
        project = new Project { ProjectCode = "RPT", Name = "Report", ClientName = "Client A", Status = ProjectStatus.InProgress };
        db.Projects.Add(project);
        foreach (var roleName in RoleNames.All)
        {
            var role = new IdentityRole(roleName) { NormalizedName = roleName.ToUpperInvariant() };
            var user = new ApplicationUser { UserName = roleName, IsActive = true, OrganizationName = "Client A" };
            users.Add(roleName, user);
            db.AddRange(role, user);
            db.UserRoles.Add(new IdentityUserRole<string> { UserId = user.Id, RoleId = role.Id });
            project.Members.Add(new ProjectMember { UserId = user.Id, IsActive = true });
        }
        await db.SaveChangesAsync();
    }

    public async Task DisposeAsync()
    {
        await db.DisposeAsync();
        await connection.DisposeAsync();
    }

    [Fact]
    public async Task CostReportUsesInclusiveLocalPeriodAndAllocatesEachExpenseOnce()
    {
        var manager = users[RoleNames.ProjectManager];
        var director = users[RoleNames.ProjectDirector];
        var phase = new ProjectPhase { ProjectId = project.Id, Name = "Phase" };
        db.Add(phase);
        await db.SaveChangesAsync();
        var parent = new WorkItem { ProjectId = project.Id, ProjectPhaseId = phase.Id, WbsCode = "1", Name = "Parent", Level = 1 };
        db.Add(parent);
        await db.SaveChangesAsync();
        var child = new WorkItem { ProjectId = project.Id, ProjectPhaseId = phase.Id, ParentWorkItemId = parent.Id, WbsCode = "1.1", Name = "Child", Level = 2 };
        db.Add(child);
        await db.SaveChangesAsync();
        var task = new TaskEntity { ProjectId = project.Id, WorkItemId = child.Id, Title = "Task" };
        db.Add(task);
        await db.SaveChangesAsync();

        db.ProjectBudgetVersions.AddRange(
            new ProjectBudgetVersion
            {
                ProjectId = project.Id, VersionNo = 1, CreatedById = manager.Id, ApprovedById = director.Id,
                ApprovedAt = new DateTime(2026, 3, 10), EffectiveDate = Task12Rules.DateToUtc(new DateTime(2026, 3, 1)),
                Status = BudgetVersionStatus.Superseded, TotalBudgetAmount = 1000m, ChangeReason = "Baseline",
                Allocations = [new ProjectBudgetAllocation { WorkItemId = child.Id, AllocatedAmount = 600m }]
            },
            new ProjectBudgetVersion
            {
                ProjectId = project.Id, VersionNo = 2, CreatedById = manager.Id, ApprovedById = director.Id,
                ApprovedAt = new DateTime(2026, 3, 10), EffectiveDate = Task12Rules.DateToUtc(new DateTime(2026, 3, 4)),
                Status = BudgetVersionStatus.Approved, TotalBudgetAmount = 2000m, ChangeReason = "Later"
            });
        var original = Expense("Original", 100m, ExpenseStatus.Confirmed, Task12Rules.DateToUtc(new DateTime(2026, 2, 28)));
        original.WorkItemId = parent.Id;
        original.ConfirmedAt = new DateTime(2026, 3, 10);
        db.ProjectExpenses.Add(original);
        await db.SaveChangesAsync();
        var taskExpense = Expense("Task", 40m, ExpenseStatus.Confirmed, new DateTime(2026, 3, 3, 16, 59, 59, DateTimeKind.Utc));
        taskExpense.TaskId = task.Id;
        var correction = Expense("Correction", 10m, ExpenseStatus.Confirmed, Task12Rules.DateToUtc(new DateTime(2026, 3, 2)));
        correction.CorrectionOfExpenseId = original.Id;
        correction.CorrectionDirection = CorrectionDirection.Decrease;
        correction.WorkItemId = parent.Id;
        var legacy = Expense("Legacy", 20m, null, new DateTime(2026, 3, 1));
        legacy.Category = "Legacy";
        var excluded = Expense("After", 500m, ExpenseStatus.Confirmed, Task12Rules.DateToUtc(new DateTime(2026, 3, 4)));
        var rejected = Expense("Rejected", 200m, ExpenseStatus.Rejected, Task12Rules.DateToUtc(new DateTime(2026, 3, 1)));
        db.ProjectExpenses.AddRange(taskExpense, correction, legacy, excluded, rejected);
        await db.SaveChangesAsync();

        var (report, error) = await Service.GetAsync(Filter, manager.Id);
        Assert.Null(error);
        Assert.NotNull(report);
        Assert.Equal(1000m, report.Baseline);
        Assert.Equal(1, report.BaselineVersion);
        Assert.Equal(50m, report.RecordedInPeriod);
        Assert.Equal(30m, report.ConfirmedInPeriod);
        Assert.Equal(130m, report.ConfirmedToCutoff);
        Assert.Equal(-870m, report.Variance);
        Assert.Equal(-87m, report.VariancePercent);
        Assert.Equal(20m, report.UnallocatedRecorded);
        Assert.Equal(30m, Assert.Single(report.Categories, x => x.Category == "Other").Recorded);
        Assert.Equal(20m, Assert.Single(report.Categories, x => x.Category == "Legacy").Recorded);
        var parentRow = Assert.Single(report.WorkItems, x => x.Id == parent.Id);
        var childRow = Assert.Single(report.WorkItems, x => x.Id == child.Id);
        Assert.Equal(-10m, parentRow.DirectRecorded);
        Assert.Equal(30m, parentRow.SubtreeRecorded);
        Assert.Equal(90m, parentRow.DirectConfirmed);
        Assert.Equal(130m, parentRow.SubtreeConfirmed);
        Assert.Equal(600m, parentRow.SubtreeBudget);
        Assert.Equal(40m, childRow.DirectConfirmed);
        Assert.Equal(3, report.Expenses.Count);
    }

    [Fact]
    public async Task ReportRejectsBaselineWithDifferentCurrency()
    {
        var manager = users[RoleNames.ProjectManager];
        db.ProjectBudgetVersions.Add(new ProjectBudgetVersion
        {
            ProjectId = project.Id, VersionNo = 1, CreatedById = manager.Id,
            ApprovedById = users[RoleNames.ProjectDirector].Id, ApprovedAt = DateTime.UtcNow,
            EffectiveDate = Task12Rules.DateToUtc(new DateTime(2026, 3, 1)),
            Status = BudgetVersionStatus.Approved, CurrencyCode = "USD", TotalBudgetAmount = 100m, ChangeReason = "Invalid currency"
        });
        await db.SaveChangesAsync();
        var (report, error) = await Service.GetAsync(Filter, manager.Id);
        Assert.Null(report);
        Assert.NotNull(error);
    }

    [Fact]
    public async Task ReportCanReadWithinAnExistingSnapshotTransaction()
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        var (report, error) = await Service.GetAsync(Filter, users[RoleNames.ProjectManager].Id);
        Assert.Null(error);
        Assert.NotNull(report);
        await transaction.RollbackAsync();
    }

    [Fact]
    public async Task MaintenanceUsesTask09LocalPerformedDateAndIsSeparateFromExpenseTotals()
    {
        var equipment = new Equipment { EquipmentCode = "RPT-EQ", Name = "Equipment" };
        var other = new Project { ProjectCode = "RPT-OTHER", Name = "Other" };
        db.AddRange(equipment, other);
        await db.SaveChangesAsync();
        db.EquipmentMaintenanceLogs.AddRange(
            new EquipmentMaintenanceLog { EquipmentId = equipment.Id, ProjectId = project.Id, MaintenanceType = "Repair",
                PerformedAt = new DateTime(2026, 3, 3, 23, 59, 59), Cost = 72.25m },
            new EquipmentMaintenanceLog { EquipmentId = equipment.Id, ProjectId = project.Id, MaintenanceType = "Periodic",
                PerformedAt = new DateTime(2026, 3, 4), Cost = 100m },
            new EquipmentMaintenanceLog { EquipmentId = equipment.Id, ProjectId = project.Id, MaintenanceType = "Inspection",
                PerformedAt = new DateTime(2026, 3, 1), Cost = null },
            new EquipmentMaintenanceLog { EquipmentId = equipment.Id, ProjectId = other.Id, MaintenanceType = "Repair",
                PerformedAt = new DateTime(2026, 3, 1), Cost = 200m });
        db.ProjectExpenses.Add(Expense("Confirmed", 10m, ExpenseStatus.Confirmed,
            Task12Rules.DateToUtc(new DateTime(2026, 3, 2))));
        await db.SaveChangesAsync();

        var (report, error) = await Service.GetAsync(Filter, users[RoleNames.ProjectManager].Id);
        Assert.Null(error);
        Assert.NotNull(report);
        var reference = Assert.Single(report.Maintenance);
        Assert.Equal(72.25m, reference.Cost);
        Assert.Equal(new DateTime(2026, 3, 3, 23, 59, 59), reference.PerformedAt);
        Assert.Equal(10m, report.RecordedInPeriod);
        Assert.Equal(10m, report.ConfirmedToCutoff);
    }

    [Fact]
    public async Task ReportRechecksRoleScopeActiveAndHidesMoneyFromClientHybrid()
    {
        foreach (var roleName in RoleNames.All)
        {
            var (report, _) = await Service.GetAsync(Filter, users[roleName].Id);
            Assert.Equal(roleName is RoleNames.Admin or RoleNames.ProjectDirector or RoleNames.ProjectManager, report is not null);
            if (report is not null)
            {
                Assert.Null(report.Baseline);
                Assert.Null(report.Variance);
                Assert.Null(report.VariancePercent);
            }
        }
        var manager = users[RoleNames.ProjectManager];
        var crRole = await db.Roles.SingleAsync(x => x.Name == RoleNames.ClientRepresentative);
        db.UserRoles.Add(new IdentityUserRole<string> { UserId = manager.Id, RoleId = crRole.Id });
        await db.SaveChangesAsync();
        Assert.Null((await Service.GetAsync(Filter, manager.Id)).Data);
        var director = users[RoleNames.ProjectDirector];
        var member = await db.ProjectMembers.SingleAsync(x => x.ProjectId == project.Id && x.UserId == director.Id);
        member.IsActive = false;
        await db.SaveChangesAsync();
        Assert.Null((await Service.GetAsync(Filter, director.Id)).Data);
        var admin = users[RoleNames.Admin];
        admin.IsActive = false;
        await db.SaveChangesAsync();
        Assert.Null((await Service.GetAsync(Filter, admin.Id)).Data);
    }

    [Fact]
    public async Task CostPublicationIsFrozenMinimalAndAllowsDirectorClientPreview()
    {
        var manager = users[RoleNames.ProjectManager];
        var director = users[RoleNames.ProjectDirector];
        var client = users[RoleNames.ClientRepresentative];
        var clientRole = await db.Roles.SingleAsync(x => x.Name == RoleNames.ClientRepresentative);
        db.UserRoles.Add(new IdentityUserRole<string> { UserId = director.Id, RoleId = clientRole.Id });
        db.ProjectBudgetVersions.Add(new ProjectBudgetVersion
        {
            ProjectId = project.Id, VersionNo = 1, CreatedById = manager.Id, ApprovedById = director.Id,
            ApprovedAt = new DateTime(2026, 3, 10), EffectiveDate = Task12Rules.DateToUtc(new DateTime(2026, 3, 1)),
            Status = BudgetVersionStatus.Approved, TotalBudgetAmount = 1000m, ChangeReason = "Baseline"
        });
        var confirmed = Expense("Private confirmed detail", 100m, ExpenseStatus.Confirmed,
            Task12Rules.DateToUtc(new DateTime(2026, 2, 28)));
        confirmed.ConfirmedAt = new DateTime(2026, 3, 10);
        db.ProjectExpenses.AddRange(confirmed,
            Expense("Private draft", 400m, ExpenseStatus.Draft, Task12Rules.DateToUtc(new DateTime(2026, 3, 2))),
            Expense("Private submitted", 300m, ExpenseStatus.Submitted, Task12Rules.DateToUtc(new DateTime(2026, 3, 2))),
            Expense("Private legacy", 200m, null, new DateTime(2026, 3, 2)));
        var equipment = new Equipment { EquipmentCode = "PRIVATE", Name = "Private equipment" };
        db.Equipment.Add(equipment);
        await db.SaveChangesAsync();
        db.EquipmentMaintenanceLogs.Add(new EquipmentMaintenanceLog { ProjectId = project.Id, EquipmentId = equipment.Id,
            MaintenanceType = "Private maintenance", PerformedAt = new DateTime(2026, 3, 2), Cost = 9999m });
        await db.SaveChangesAsync();
        var (id, error) = await Snapshots.CreateAsync(new ProgressSnapshotCreate
            { ProjectIds = [project.Id], StartDate = Filter.StartDate, EndDate = Filter.EndDate }, manager.Id);
        Assert.Null(error);
        Assert.Null((await Snapshots.GetAsync(id!.Value, client.Id)).Data);
        Assert.Null((await Snapshots.GetForExportAsync(id.Value, client.Id)).Data);
        var hidden = (await Snapshots.GetForExportAsync(id.Value, director.Id)).Data!;
        Assert.Null(Assert.Single(hidden.Projects).Internal);
        Assert.Null(Assert.Single(hidden.Projects).Client);
        var preview = (await Snapshots.GetClientPreviewAsync(id.Value, director.Id)).Data!;
        var publication = Assert.Single(preview.Projects);
        Assert.Null(publication.Internal);
        Assert.Equal(100m, publication.Client!.ConfirmedToCutoff);
        Assert.Equal(1000m, publication.Client.Baseline);
        Assert.Equal(-900m, publication.Client.Variance);
        Assert.DoesNotContain("Private", JsonSerializer.Serialize(preview));
        Assert.False((await Snapshots.PublishAsync(id.Value, Guid.NewGuid(), director.Id, null)).Succeeded);
        Assert.True((await Snapshots.PublishAsync(id.Value, preview.RowVersion, director.Id, null)).Succeeded);
        db.ProjectExpenses.Add(Expense("Later confirmation", 900m, ExpenseStatus.Confirmed,
            Task12Rules.DateToUtc(new DateTime(2026, 3, 2))));
        await db.SaveChangesAsync();
        var frozen = (await Snapshots.GetForExportAsync(id.Value, client.Id)).Data!;
        Assert.Equal(100m, Assert.Single(frozen.Projects).Client!.ConfirmedToCutoff);
        var exporter = new CostSnapshotExportService();
        var (xlsx, xlsxError) = exporter.Export(frozen, "xlsx");
        Assert.Null(xlsxError);
        using (var workbook = new XLWorkbook(new MemoryStream(xlsx!)))
        {
            var cells = workbook.Worksheet("Chi phi").CellsUsed().Select(x => x.GetString()).ToArray();
            Assert.DoesNotContain(cells, x => x.Contains("Private") || x.Contains("Ghi nhận") || x.Contains("Bảo trì"));
            Assert.Equal(100m, workbook.Worksheet("Chi phi").Cell(6, 2).GetValue<decimal>());
        }
        QuestPDF.Settings.License = LicenseType.Community;
        var (pdf, pdfError) = exporter.Export(frozen, "pdf");
        Assert.Null(pdfError);
        using (var document = PdfDocument.Open(pdf!))
        {
            var text = document.GetPage(1).Text;
            Assert.Contains("Xác nhận lũy kế", text);
            Assert.DoesNotContain("Private", text);
            Assert.DoesNotContain("Ghi nhận", text);
            Assert.DoesNotContain("Bảo trì", text);
        }
        await db.ProjectExpenses.Where(x => x.Id == confirmed.Id).ExecuteUpdateAsync(x => x.SetProperty(e => e.IsDeleted, true));
        Assert.Null((await Snapshots.GetAsync(id.Value, client.Id)).Data);
        Assert.Null((await Snapshots.GetForExportAsync(id.Value, client.Id)).Data);
    }

    [Fact]
    public async Task SnapshotRequiresEntireMultiProjectScopeAndIndependentApproval()
    {
        var manager = users[RoleNames.ProjectManager];
        var director = users[RoleNames.ProjectDirector];
        var client = users[RoleNames.ClientRepresentative];
        var second = new Project { ProjectCode = "COST2", Name = "Second", ClientName = "Client A", Status = ProjectStatus.InProgress };
        foreach (var user in new[] { manager, director, client })
            second.Members.Add(new ProjectMember { UserId = user.Id, IsActive = true });
        db.Projects.Add(second);
        await db.SaveChangesAsync();
        var (id, error) = await Snapshots.CreateAsync(new ProgressSnapshotCreate
            { ProjectIds = [project.Id, second.Id], StartDate = Filter.StartDate, EndDate = Filter.EndDate }, manager.Id);
        Assert.Null(error);
        var read = (await Snapshots.GetAsync(id!.Value, manager.Id)).Data!;
        Assert.False((await Snapshots.PublishAsync(id.Value, read.RowVersion, manager.Id, null)).Succeeded);
        Assert.True((await Snapshots.PublishAsync(id.Value, read.RowVersion, director.Id, null)).Succeeded);
        Assert.Equal(2, (await Snapshots.GetAsync(id.Value, client.Id)).Data!.Projects.Count);
        var membership = await db.ProjectMembers.SingleAsync(x => x.ProjectId == second.Id && x.UserId == client.Id);
        membership.IsActive = false;
        await db.SaveChangesAsync();
        Assert.Null((await Snapshots.GetAsync(id.Value, client.Id)).Data);
        Assert.Null((await Snapshots.GetForExportAsync(id.Value, client.Id)).Data);
    }

    [Fact]
    public async Task PublishedCostRejectsChangedTaskAssociationAndDirectorClientMayCreateWithoutDetail()
    {
        var manager = users[RoleNames.ProjectManager];
        var director = users[RoleNames.ProjectDirector];
        var client = users[RoleNames.ClientRepresentative];
        var role = await db.Roles.SingleAsync(x => x.Name == RoleNames.ClientRepresentative);
        db.UserRoles.Add(new IdentityUserRole<string> { UserId = director.Id, RoleId = role.Id });
        var phase = new ProjectPhase { ProjectId = project.Id, Name = "Phase" };
        db.ProjectPhases.Add(phase);
        await db.SaveChangesAsync();
        var item = new WorkItem { ProjectId = project.Id, ProjectPhaseId = phase.Id, WbsCode = "1", Name = "Item", Level = 1 };
        db.WorkItems.Add(item);
        await db.SaveChangesAsync();
        var task = new TaskEntity { ProjectId = project.Id, WorkItemId = item.Id, Title = "Task" };
        db.Tasks.Add(task);
        await db.SaveChangesAsync();
        var expense = Expense("Private", 50m, ExpenseStatus.Confirmed, Task12Rules.DateToUtc(new DateTime(2026, 3, 2)));
        expense.TaskId = task.Id;
        db.ProjectExpenses.Add(expense);
        await db.SaveChangesAsync();
        var input = new ProgressSnapshotCreate { ProjectIds = [project.Id], StartDate = Filter.StartDate, EndDate = Filter.EndDate };
        var (hybridId, hybridError) = await Snapshots.CreateAsync(input, director.Id);
        Assert.Null(hybridError);
        var hybrid = (await Snapshots.GetAsync(hybridId!.Value, director.Id)).Data!;
        Assert.Null(Assert.Single(hybrid.Projects).Internal);
        Assert.Null(Assert.Single(hybrid.Projects).Client);
        Assert.False((await Snapshots.PublishAsync(hybridId.Value, hybrid.RowVersion, director.Id, null)).Succeeded);
        var (id, error) = await Snapshots.CreateAsync(input, manager.Id);
        Assert.Null(error);
        var preview = (await Snapshots.GetClientPreviewAsync(id!.Value, director.Id)).Data!;
        Assert.True((await Snapshots.PublishAsync(id.Value, preview.RowVersion, director.Id, null)).Succeeded);
        Assert.NotNull((await Snapshots.GetAsync(id.Value, client.Id)).Data);
        await db.Tasks.Where(x => x.Id == task.Id).ExecuteUpdateAsync(x => x.SetProperty(t => t.WorkItemId, (int?)null));
        Assert.Null((await Snapshots.GetForExportAsync(id.Value, client.Id)).Data);
    }

    [Theory]
    [InlineData(ProjectStatus.Completed, false)]
    [InlineData(ProjectStatus.Cancelled, false)]
    [InlineData(ProjectStatus.InProgress, true)]
    public async Task ClosedProjectsPermitInternalExportButNotUnpublishedClient(ProjectStatus status, bool archived)
    {
        var (id, error) = await Snapshots.CreateAsync(new ProgressSnapshotCreate
            { ProjectIds = [project.Id], StartDate = Filter.StartDate, EndDate = Filter.EndDate }, users[RoleNames.ProjectManager].Id);
        Assert.Null(error);
        project = await db.Projects.SingleAsync(x => x.Id == project.Id);
        project.Status = status;
        project.IsArchived = archived;
        await db.SaveChangesAsync();
        Assert.NotNull((await Snapshots.GetForExportAsync(id!.Value, users[RoleNames.ProjectManager].Id)).Data);
        Assert.Null((await Snapshots.GetForExportAsync(id.Value, users[RoleNames.ClientRepresentative].Id)).Data);
    }

    private ProjectExpense Expense(string description, decimal amount, ExpenseStatus? status, DateTime date) => new()
    {
        ProjectId = project.Id, RecordedById = users[RoleNames.ProjectManager].Id, Category = "Other",
        Description = description, Amount = amount, Status = status, ExpenseDate = date
    };
}
