using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Controllers;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.Services;
using ConstructionProjectManagement.ViewModels;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using System.Security.Claims;
using TaskEntity = ConstructionProjectManagement.Models.Task;
using Task = System.Threading.Tasks.Task;

namespace ConstructionProjectManagement.Tests;

public sealed class Task12HandoverReportTests
{
    [Fact]
    public async Task HandoverDetails_FilterLinkedInspectionsByQualityAccessAndScope()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options);
        await db.Database.MigrateAsync();
        var users = new[] { RoleNames.ProjectManager, RoleNames.Worker, RoleNames.MaterialsStaff, RoleNames.ClientRepresentative }
            .ToDictionary(role => role, role => new ApplicationUser
            {
                UserName = role, IsActive = true, OrganizationName = "Client A"
            });
        var project = new Project { ProjectCode = "H-DETAIL", Name = "Project", ClientName = "Client A", Status = ProjectStatus.InProgress };
        var otherProject = new Project { ProjectCode = "H-OTHER", Name = "Other", Status = ProjectStatus.InProgress };
        db.Users.AddRange(users.Values);
        db.Projects.AddRange(project, otherProject);
        foreach (var (roleName, user) in users)
        {
            var role = new IdentityRole(roleName) { NormalizedName = roleName.ToUpperInvariant() };
            db.Roles.Add(role);
            db.UserRoles.Add(new IdentityUserRole<string> { UserId = user.Id, RoleId = role.Id });
            project.Members.Add(new ProjectMember { UserId = user.Id, IsActive = true });
        }
        await db.SaveChangesAsync();
        var phase = new ProjectPhase { ProjectId = project.Id, Name = "Phase", SequenceOrder = 1 };
        db.ProjectPhases.Add(phase);
        await db.SaveChangesAsync();
        var wbs = new WorkItem { ProjectId = project.Id, ProjectPhaseId = phase.Id, WbsCode = "1", Name = "Scope", SequenceOrder = 1, Level = 1 };
        var outsideWbs = new WorkItem { ProjectId = project.Id, ProjectPhaseId = phase.Id, WbsCode = "2", Name = "Outside", SequenceOrder = 2, Level = 1 };
        db.WorkItems.AddRange(wbs, outsideWbs);
        await db.SaveChangesAsync();
        TaskEntity NewTask(int projectId, int? workItemId, string title) => new()
        {
            ProjectId = projectId, WorkItemId = workItemId, Title = title,
            PlannedStartDate = DateTime.Today, PlannedEndDate = DateTime.Today
        };
        var assigned = NewTask(project.Id, wbs.Id, "Assigned");
        assigned.Assignments.Add(new TaskAssignment { UserId = users[RoleNames.Worker].Id });
        var materialTask = NewTask(project.Id, wbs.Id, "Materials");
        var outsideTask = NewTask(project.Id, outsideWbs.Id, "Outside");
        var otherTask = NewTask(otherProject.Id, null, "Other project");
        db.Tasks.AddRange(assigned, materialTask, outsideTask, otherTask);
        await db.SaveChangesAsync();
        var manager = users[RoleNames.ProjectManager];
        var handover = new ProjectHandover
        {
            ProjectId = project.Id, WorkItemId = wbs.Id, Title = "Handover", Notes = "General note",
            HandedOverById = manager.Id, ReceivedByName = "Receiver", HandoverType = HandoverType.ClientHandover,
            Status = HandoverStatus.Draft,
            Items = [
                new HandoverItem { TaskId = assigned.Id, ItemDescription = "Assigned item", Notes = "Assigned note" },
                new HandoverItem { TaskId = materialTask.Id, ItemDescription = "Other item", Notes = "Other note" }
            ],
            Checklist = [new HandoverChecklistItem { ItemTitle = "Materials", Domain = ChecklistDomain.Materials }]
        };
        db.ProjectHandovers.Add(handover);
        InspectionRequest Inspection(TaskEntity task, string code, InspectionResult result, bool accepted, bool materials = false) => new()
        {
            ProjectId = task.ProjectId, TaskId = task.Id, RequestedById = manager.Id, InspectionCode = code,
            Result = result, AcceptedAt = accepted ? DateTime.UtcNow : null, IsMaterialsRelated = materials
        };
        var assignedInspection = Inspection(assigned, "ASSIGNED", InspectionResult.Passed, true);
        var materialInspection = Inspection(materialTask, "MATERIAL", InspectionResult.Passed, true, true);
        var failed = Inspection(assigned, "FAILED", InspectionResult.Failed, true);
        var notAccepted = Inspection(assigned, "UNACCEPTED", InspectionResult.Passed, false);
        var outside = Inspection(outsideTask, "OUTSIDE", InspectionResult.Passed, true);
        var other = Inspection(otherTask, "OTHER", InspectionResult.Passed, true);
        db.InspectionRequests.AddRange(assignedInspection, materialInspection, failed, notAccepted, outside, other);
        await db.SaveChangesAsync();
        foreach (var inspection in new[] { assignedInspection, materialInspection, failed, notAccepted, outside, other })
            db.Set<HandoverInspectionLink>().Add(new HandoverInspectionLink
            {
                ProjectHandoverId = handover.Id, InspectionRequestId = inspection.Id, LinkedById = manager.Id
            });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var costs = new ProjectCostService(db, new ProjectDocumentService(db, new TestEnvironment()),
            TimeProvider.System, NullLogger<ProjectCostService>.Instance);
        var service = new ProjectHandoverService(db, costs, TimeProvider.System, NullLogger<ProjectHandoverService>.Instance);

        var managerDetail = (await service.GetAsync(handover.Id, manager.Id)).Data!;
        Assert.Equal(new[] { "ASSIGNED", "MATERIAL" }, managerDetail.Inspections.Select(x => x.Code).ToArray());
        Assert.Equal("Assigned", managerDetail.Inspections[0].TaskTitle);
        Assert.Equal("General note", managerDetail.Notes);
        Assert.Equal(2, managerDetail.Items.Count);
        var workerDetail = (await service.GetAsync(handover.Id, users[RoleNames.Worker].Id)).Data!;
        Assert.Equal("ASSIGNED", Assert.Single(workerDetail.Inspections).Code);
        Assert.Null(workerDetail.Notes);
        Assert.Equal("Assigned note", Assert.Single(workerDetail.Items).Notes);
        var materialsDetail = (await service.GetAsync(handover.Id, users[RoleNames.MaterialsStaff].Id)).Data!;
        Assert.Equal("MATERIAL", Assert.Single(materialsDetail.Inspections).Code);
        var clientDetail = (await service.GetAsync(handover.Id, users[RoleNames.ClientRepresentative].Id)).Data!;
        Assert.Equal(2, clientDetail.Inspections.Count);
    }

    [Fact]
    public async Task RespectsLegacyDatesAndInternalWorkerRightsInClientScope()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options);
        await db.Database.MigrateAsync();
        var manager = new ApplicationUser { UserName = "manager", IsActive = true, OrganizationName = "Client A" };
        var worker = new ApplicationUser { UserName = "worker", IsActive = true, OrganizationName = "Client A" };
        var project = new Project { ProjectCode = "H-REPORT", Name = "H", ClientName = "Client A", Status = ProjectStatus.InProgress };
        var managerRole = new IdentityRole(RoleNames.ProjectManager) { NormalizedName = RoleNames.ProjectManager.ToUpperInvariant() };
        var workerRole = new IdentityRole(RoleNames.Worker) { NormalizedName = RoleNames.Worker.ToUpperInvariant() };
        var clientRole = new IdentityRole(RoleNames.ClientRepresentative) { NormalizedName = RoleNames.ClientRepresentative.ToUpperInvariant() };
        db.AddRange(manager, worker, project, managerRole, workerRole, clientRole);
        db.UserRoles.AddRange(
            new IdentityUserRole<string> { UserId = manager.Id, RoleId = managerRole.Id },
            new IdentityUserRole<string> { UserId = worker.Id, RoleId = workerRole.Id },
            new IdentityUserRole<string> { UserId = worker.Id, RoleId = clientRole.Id });
        project.Members.Add(new ProjectMember { UserId = manager.Id, IsActive = true });
        project.Members.Add(new ProjectMember { UserId = worker.Id, IsActive = true });
        await db.SaveChangesAsync();
        var phase = new ProjectPhase { ProjectId = project.Id, Name = "Phase", SequenceOrder = 1 };
        db.ProjectPhases.Add(phase);
        await db.SaveChangesAsync();
        var assignedWbs = new WorkItem { ProjectId = project.Id, ProjectPhaseId = phase.Id, WbsCode = "1",
            Name = "Assigned", SequenceOrder = 1, Level = 1 };
        var otherWbs = new WorkItem { ProjectId = project.Id, ProjectPhaseId = phase.Id, WbsCode = "2",
            Name = "Other", SequenceOrder = 2, Level = 1 };
        db.WorkItems.AddRange(assignedWbs, otherWbs);
        await db.SaveChangesAsync();
        var task = new TaskEntity { ProjectId = project.Id, WorkItemId = assignedWbs.Id, Title = "Assigned",
            PlannedStartDate = new DateTime(2026, 3, 1), PlannedEndDate = new DateTime(2026, 3, 3),
            Assignments = [new TaskAssignment { UserId = worker.Id }] };
        db.Tasks.Add(task);
        await db.SaveChangesAsync();
        db.ProjectHandovers.AddRange(
            new ProjectHandover { ProjectId = project.Id, WorkItemId = assignedWbs.Id, Title = "Assigned",
                HandedOverById = manager.Id, ReceivedByName = "Receiver", Status = HandoverStatus.Draft,
                HandoverDate = new DateTime(2026, 2, 28, 17, 0, 0),
                Items = [new HandoverItem { TaskId = task.Id, ItemDescription = "Assigned item" }] },
            new ProjectHandover { ProjectId = project.Id, WorkItemId = otherWbs.Id, Title = "Client only",
                HandedOverById = manager.Id, ReceivedByName = "Receiver", HandoverType = HandoverType.ClientHandover,
                Status = HandoverStatus.Draft, HandoverDate = new DateTime(2026, 3, 3, 16, 59, 59) },
            new ProjectHandover { ProjectId = project.Id, WorkItemId = otherWbs.Id, Title = "Legacy",
                HandedOverById = manager.Id, ReceivedByName = "Receiver", Status = null, IsConfirmed = true,
                HandoverDate = new DateTime(2026, 3, 3) },
            new ProjectHandover { ProjectId = project.Id, Title = "Outside",
                HandedOverById = manager.Id, ReceivedByName = "Receiver", Status = HandoverStatus.Draft,
                HandoverDate = new DateTime(2026, 3, 3, 17, 0, 0) });
        await db.SaveChangesAsync();
        var document = new ProjectDocument
        {
            ProjectId = project.Id, DocumentCode = "H-DOC", Title = "Biên bản thực tế", Category = "Other",
            FileName = "minutes.pdf", StoredFileName = "minutes.pdf", ContentType = "application/pdf",
            UploadedById = manager.Id, CreatedByUserId = manager.Id, ApprovalStatus = DocumentApprovalStatus.Approved,
            Versions = [new DocumentVersion
            {
                VersionNumber = 7, OriginalFileName = "minutes.pdf", StoredFileName = "minutes.pdf",
                RelativeStoragePath = "Documents/minutes.pdf", ContentType = "application/pdf",
                UploadedById = manager.Id, CreatedByUserId = manager.Id, ApprovalStatus = DocumentApprovalStatus.Approved
            }]
        };
        db.ProjectDocuments.Add(document);
        await db.SaveChangesAsync();
        var assigned = await db.ProjectHandovers.SingleAsync(x => x.Title == "Assigned");
        db.Set<HandoverDocumentLink>().Add(new HandoverDocumentLink
        {
            ProjectHandoverId = assigned.Id, ProjectDocumentId = document.Id,
            DocumentVersionId = document.Versions.Single().Id, DocumentRole = "TransferMinute", LinkedById = manager.Id
        });
        await db.SaveChangesAsync();
        var costs = new ProjectCostService(db, new ProjectDocumentService(db, new TestEnvironment()),
            TimeProvider.System, NullLogger<ProjectCostService>.Instance);
        var handovers = new ProjectHandoverService(db, costs, TimeProvider.System, NullLogger<ProjectHandoverService>.Instance);
        await using (var freshDb = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options))
        {
            var freshCosts = new ProjectCostService(freshDb, new ProjectDocumentService(freshDb, new TestEnvironment()),
                TimeProvider.System, NullLogger<ProjectCostService>.Instance);
            var freshHandovers = new ProjectHandoverService(freshDb, freshCosts, TimeProvider.System,
                NullLogger<ProjectHandoverService>.Instance);
            var detail = (await freshHandovers.GetAsync(assigned.Id, manager.Id)).Data!;
            Assert.Equal("H-REPORT - H", detail.DisplayProject);
            Assert.Equal("H-REPORT", detail.ProjectCode);
            Assert.Equal("H", detail.ProjectName);
            var workerDetail = (await freshHandovers.GetAsync(assigned.Id, worker.Id)).Data!;
            Assert.Equal(detail.DisplayProject, workerDetail.DisplayProject);
            Assert.Equal("H", new HandoverReadViewModel { ProjectName = "H", ProjectCode = "" }.DisplayProject);
        }
        var reports = new HandoverReportService(db, handovers, TimeProvider.System);
        var filter = new HandoverReportFilter { ProjectId = project.Id, StartDate = new DateTime(2026, 3, 1),
            EndDate = new DateTime(2026, 3, 3) };
        var managerReport = (await reports.GetAsync(filter, manager.Id)).Data!;
        Assert.Equal(3, managerReport.Handovers.Count);
        Assert.Contains(managerReport.Handovers, x => x.Title == "Legacy" && x.IsLegacy && x.IsConfirmed);
        var visibleDocument = Assert.Single(managerReport.Handovers.Single(x => x.Title == "Assigned").Documents);
        Assert.Equal("Biên bản thực tế", visibleDocument.Title);
        Assert.Equal(7, visibleDocument.VersionNumber);
        using var users = new UserManager<ApplicationUser>(
            new UserStore<ApplicationUser, IdentityRole, ApplicationDbContext>(db),
            Options.Create(new IdentityOptions()), new PasswordHasher<ApplicationUser>(), [], [],
            new UpperInvariantLookupNormalizer(), new IdentityErrorDescriber(),
            new ServiceCollection().BuildServiceProvider(), NullLogger<UserManager<ApplicationUser>>.Instance);
        var controller = new HandoverController(db, handovers, users)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, manager.Id)], "test"))
            } }
        };
        var filtered = Assert.IsType<ViewResult>(await controller.Index(CancellationToken.None,
            keyword: project.Name, projectId: project.Id, handoverType: HandoverType.ClientHandover, handoverStatus: "Draft"));
        Assert.Equal("Client only", Assert.Single(Assert.IsType<PagedTableViewModel<HandoverReadViewModel>>(filtered.Model).Items).Title);
        filtered = Assert.IsType<ViewResult>(await controller.Index(CancellationToken.None, handoverStatus: "Legacy"));
        Assert.Equal("Legacy", Assert.Single(Assert.IsType<PagedTableViewModel<HandoverReadViewModel>>(filtered.Model).Items).Title);
        Assert.IsType<BadRequestObjectResult>(await controller.Index(CancellationToken.None, handoverStatus: "invalid"));
        var workerReport = (await reports.GetAsync(filter, worker.Id)).Data!;
        Assert.Equal("Assigned", Assert.Single(workerReport.Handovers).Title);
        Assert.Empty(workerReport.Handovers.Single().Documents);
        var second = new Project { ProjectCode = "H-SECOND", Name = "Second", ClientName = "Client A", Status = ProjectStatus.InProgress };
        var outside = new Project { ProjectCode = "H-OUTSIDE", Name = "Outside", ClientName = "Client A", Status = ProjectStatus.InProgress };
        second.Members.Add(new ProjectMember { UserId = manager.Id, IsActive = true });
        db.Projects.AddRange(second, outside);
        await db.SaveChangesAsync();
        db.ProjectHandovers.AddRange(
            new ProjectHandover { ProjectId = second.Id, Title = "Second project", HandedOverById = manager.Id,
                ReceivedByName = "Receiver", Status = HandoverStatus.Draft, HandoverDate = new DateTime(2026, 3, 2) },
            new ProjectHandover { ProjectId = outside.Id, Title = "Hidden project", HandedOverById = manager.Id,
                ReceivedByName = "Receiver", Status = HandoverStatus.Draft, HandoverDate = new DateTime(2026, 3, 2) });
        await db.SaveChangesAsync();
        var all = (await reports.GetAllAsync(filter.StartDate, filter.EndDate, manager.Id)).Data!;
        Assert.Equal(4, all.Handovers.Count);
        Assert.Contains(all.Handovers, x => x.Title == "Second project" && x.DisplayProject == "H-SECOND - Second");
        Assert.DoesNotContain(all.Handovers, x => x.Title == "Hidden project" || x.Title == "Outside");
        var workerAll = (await reports.GetAllAsync(filter.StartDate, filter.EndDate, worker.Id)).Data!;
        Assert.Equal("Assigned", Assert.Single(workerAll.Handovers).Title);
        var invalid = await reports.GetAllAsync(filter.EndDate, filter.StartDate, manager.Id);
        Assert.Null(invalid.Data);
        Assert.Equal("Kỳ báo cáo không hợp lệ.", invalid.Error);
        worker.OrganizationName = "Other client";
        await db.SaveChangesAsync();
        Assert.Null((await reports.GetAsync(filter, worker.Id)).Data);
        Assert.Empty((await reports.GetAllAsync(filter.StartDate, filter.EndDate, worker.Id)).Data!.Handovers);
    }

    private sealed class TestEnvironment : IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = "Tests";
        public string EnvironmentName { get; set; } = "Testing";
        public string ContentRootPath { get; set; } = "";
        public string WebRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
    }
}
