using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.Services;
using ConstructionProjectManagement.ViewModels;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;
using TaskEntity = ConstructionProjectManagement.Models.Task;
using Task = System.Threading.Tasks.Task;

namespace ConstructionProjectManagement.Tests;

public sealed class Task12HandoverReportTests
{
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
        var costs = new ProjectCostService(db, new ProjectDocumentService(db, new TestEnvironment()),
            TimeProvider.System, NullLogger<ProjectCostService>.Instance);
        var handovers = new ProjectHandoverService(db, costs, TimeProvider.System, NullLogger<ProjectHandoverService>.Instance);
        var reports = new HandoverReportService(db, handovers, TimeProvider.System);
        var filter = new HandoverReportFilter { ProjectId = project.Id, StartDate = new DateTime(2026, 3, 1),
            EndDate = new DateTime(2026, 3, 3) };
        var managerReport = (await reports.GetAsync(filter, manager.Id)).Data!;
        Assert.Equal(3, managerReport.Handovers.Count);
        Assert.Contains(managerReport.Handovers, x => x.Title == "Legacy" && x.IsLegacy && x.IsConfirmed);
        var workerReport = (await reports.GetAsync(filter, worker.Id)).Data!;
        Assert.Equal("Assigned", Assert.Single(workerReport.Handovers).Title);
        worker.OrganizationName = "Other client";
        await db.SaveChangesAsync();
        Assert.Null((await reports.GetAsync(filter, worker.Id)).Data);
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
