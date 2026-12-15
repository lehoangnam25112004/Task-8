using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Helpers;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.Services;
using ConstructionProjectManagement.ViewModels;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using TaskEntity = ConstructionProjectManagement.Models.Task;
using TaskStatus = ConstructionProjectManagement.Models.TaskStatus;
using Task = System.Threading.Tasks.Task;

namespace ConstructionProjectManagement.Tests;

public sealed class Task11QualityTests : IAsyncLifetime
{
    [Fact]
    public void QualitySearch_RejectsUndefinedEnumFilters()
    {
        var search = new QualitySearchViewModel
        {
            IncidentStatus = (IncidentStatus)999, IncidentSeverity = (IncidentSeverity)999,
            RfiStatus = (RfiStatus)999, InspectionResult = (InspectionResult)999
        };
        var results = new List<ValidationResult>();
        Assert.False(Validator.TryValidateObject(search, new ValidationContext(search), results, validateAllProperties: true));
        Assert.Equal(4, results.Count);
        search.IncidentStatus = IncidentStatus.Open;
        search.IncidentSeverity = IncidentSeverity.High;
        search.RfiStatus = RfiStatus.Closed;
        search.InspectionResult = InspectionResult.Pending;
        Assert.True(Validator.TryValidateObject(search, new ValidationContext(search), [], validateAllProperties: true));
    }

    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private ApplicationDbContext db = null!;
    private Project project = null!;
    private Project other = null!;
    private TaskEntity task = null!;
    private ApplicationUser creator = null!;
    private readonly Dictionary<string, ApplicationUser> actors = [];
    private readonly string root = Path.Combine(Path.GetTempPath(), $"cpms-task11-{Guid.NewGuid():N}");
    private QualityService Service(ApplicationDbContext? context = null) => new(context ?? db,
        new ProjectDocumentService(context ?? db, new TestEnvironment(root)));

    public async Task InitializeAsync()
    {
        await connection.OpenAsync();
        db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options);
        await db.Database.MigrateAsync();
        project = new Project { ProjectCode = "T11-A", Name = "A", ClientName = "Client A", Status = ProjectStatus.InProgress };
        other = new Project { ProjectCode = "T11-B", Name = "B", ClientName = "Client B", Status = ProjectStatus.InProgress };
        creator = new ApplicationUser { Id = "creator", UserName = "creator", FullName = "Người yêu cầu", IsActive = true };
        db.AddRange(project, other, creator);
        foreach (var name in RoleNames.All)
        {
            var role = new IdentityRole(name) { NormalizedName = name.ToUpperInvariant() };
            var actor = new ApplicationUser { UserName = name, FullName = name, IsActive = true, OrganizationName = "Client A" };
            actors.Add(name, actor);
            db.AddRange(role, actor);
            db.UserRoles.Add(new IdentityUserRole<string> { UserId = actor.Id, RoleId = role.Id });
        }
        await db.SaveChangesAsync();
        foreach (var actor in actors.Values.Append(creator))
            db.ProjectMembers.Add(new ProjectMember { ProjectId = project.Id, UserId = actor.Id, IsActive = true });
        task = new TaskEntity
        {
            ProjectId = project.Id, Title = "Task11", RequiresInspection = true,
            Status = TaskStatus.PendingInspection, PercentComplete = 100, PlannedEndDate = DateTime.UtcNow.AddDays(30),
            Assignments = [new TaskAssignment { UserId = actors["Worker"].Id }]
        };
        db.Tasks.Add(task);
        await db.SaveChangesAsync();
    }

    public async Task DisposeAsync()
    {
        await db.DisposeAsync();
        await connection.DisposeAsync();
        if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
    }

    [Theory]
    [InlineData("Admin", true, true, true)]
    [InlineData("Project Director", true, true, true)]
    [InlineData("Project Manager", true, true, true)]
    [InlineData("Site Manager", true, true, false)]
    [InlineData("Supervising Engineer", true, true, true)]
    [InlineData("Materials Staff", true, false, false)]
    [InlineData("Worker", true, false, false)]
    [InlineData("Client Representative", false, false, true)]
    public async Task EightRoles_IncidentCreateInspectionRecordAndFormalAcceptance(
        string role, bool incidentAllowed, bool inspectionAllowed, bool acceptanceAllowed)
    {
        var actor = actors[role];
        var service = Service();
        var created = await service.CreateIncidentAsync(new IncidentCreateViewModel
        {
            ProjectId = project.Id, Title = "Material incident", Description = "Details",
            Category = IncidentCategory.Materials, OccurredAt = DateTime.UtcNow.AddMinutes(-1)
        }, actor.Id, [role]);
        Assert.Equal(incidentAllowed, created.Succeeded);
        Assert.Equal(incidentAllowed ? 1 : 0, await db.IncidentHistories.CountAsync());
        var request = await InspectionAsync();
        var recorded = await service.RecordInspectionAsync(request.Id, new InspectionResultViewModel
        { RowVersion = request.RowVersion, Result = InspectionResult.Passed }, actor.Id, [role]);
        Assert.Equal(inspectionAllowed, recorded.Succeeded);
        Assert.Equal(inspectionAllowed ? TaskStatus.Completed : TaskStatus.PendingInspection, task.Status);
        Assert.Equal(inspectionAllowed ? 1 : 0, await db.InspectionHistories.CountAsync());
        if (!inspectionAllowed)
        {
            var independent = await service.RecordInspectionAsync(request.Id, new InspectionResultViewModel
            { RowVersion = request.RowVersion, Result = InspectionResult.Passed }, actors["Supervising Engineer"].Id, ["Supervising Engineer"]);
            Assert.True(independent.Succeeded, independent.Error);
        }
        request.AssignedAcceptanceToId = actors["Client Representative"].Id;
        await db.SaveChangesAsync();
        var version = await DocumentAsync(project.Id);
        var linked = await service.LinkDocumentAsync(new QualityDocumentLinkViewModel
        { Kind = QualityRecordKind.Inspection, RecordId = request.Id, RowVersion = request.RowVersion, DocumentVersionId = version.Id },
            actors["Project Manager"].Id, ["Project Manager"]);
        Assert.True(linked.Succeeded, linked.Error);
        var accepted = await service.AcceptInspectionAsync(request.Id, new AcceptanceViewModel
        { RowVersion = request.RowVersion, DocumentVersionId = version.Id, Note = "Xác nhận độc lập / lý do ngoại lệ." }, actor.Id, [role]);
        Assert.Equal(acceptanceAllowed, accepted.Succeeded);
        Assert.Equal(acceptanceAllowed, request.AcceptedAt.HasValue);
        Assert.Equal(TaskStatus.Completed, task.Status);
        Assert.Equal(100m, task.PercentComplete);
    }

    [Theory]
    [InlineData("Admin", true, true, true)]
    [InlineData("Project Director", true, true, true)]
    [InlineData("Project Manager", true, true, true)]
    [InlineData("Site Manager", true, true, true)]
    [InlineData("Supervising Engineer", true, true, true)]
    [InlineData("Materials Staff", false, true, false)]
    [InlineData("Worker", false, false, false)]
    [InlineData("Client Representative", true, true, true)]
    public async Task EightRoles_RfiCreateAssignedResponseAndClose(string role, bool create, bool respond, bool close)
    {
        var actor = actors[role];
        var result = await Service().CreateRfiAsync(new RfiCreateViewModel
        { ProjectId = project.Id, Subject = "Question", Question = "Details", DueAt = DateTime.UtcNow.AddDays(3) }, actor.Id, [role]);
        Assert.Equal(create, result.Succeeded);
        var rfi = new RfiRequest
        { ProjectId = project.Id, Subject = "Material RFI", Question = "Q", CreatedById = creator.Id,
            AssignedToId = actor.Id, IsMaterialsRelated = true };
        db.RfiRequests.Add(rfi);
        await db.SaveChangesAsync();
        var response = await Service().RespondRfiAsync(rfi.Id,
            new RfiRespondViewModel { Response = "Technical answer", RowVersion = rfi.RowVersion }, actor.Id, [role]);
        Assert.Equal(respond, response.Succeeded);
        Assert.Equal(respond ? 1 : 0, await db.RfiResponses.CountAsync(item => item.RfiRequestId == rfi.Id));
        if (!respond)
        {
            Assert.True((await Service().RespondRfiAsync(rfi.Id, new RfiRespondViewModel
            { Response = "Independent answer", RowVersion = rfi.RowVersion }, actors["Project Manager"].Id, ["Project Manager"])).Succeeded);
        }
        var revision = await db.RfiResponses.SingleAsync(item => item.RfiRequestId == rfi.Id);
        var closed = await Service().UpdateRfiAsync(rfi.Id, new RfiActionViewModel
        { Action = RfiActionType.Close, ResponseId = revision.Id, RowVersion = rfi.RowVersion, Note = "Đã đủ thông tin / ngoại lệ." }, actor.Id, [role]);
        Assert.Equal(close, closed.Succeeded);
        Assert.Equal(close ? RfiStatus.Closed : RfiStatus.Answered, rfi.Status);
        Assert.Equal(close, revision.IsAccepted);
    }

    [Theory]
    [InlineData("Admin")]
    [InlineData("Project Director")]
    [InlineData("Project Manager")]
    [InlineData("Site Manager")]
    [InlineData("Supervising Engineer")]
    public async Task IndependentInspection_RejectsRequesterIncludingLegacy(string role)
    {
        var request = await InspectionAsync(actors[role].Id);
        var result = await Service().RecordInspectionAsync(request.Id, new InspectionResultViewModel
        { RowVersion = request.RowVersion, Result = InspectionResult.Passed }, actors[role].Id, [role]);
        Assert.False(result.Succeeded);
        Assert.Contains("tự kiểm tra", result.Error);
        Assert.Equal(InspectionResult.Pending, request.Result);
        Assert.Empty(await db.InspectionHistories.ToListAsync());
        Assert.Empty(await db.TaskProgressHistories.ToListAsync());
    }

    [Fact]
    public async Task Scope_MaterialWorkerClientAndMultiRoleUnionUseActualRelationships()
    {
        var materials = new Incident { ProjectId = project.Id, TaskId = task.Id, Title = "M", Description = "M",
            Category = IncidentCategory.Materials, ReportedById = creator.Id, IsInternal = true };
        var publicIncident = new Incident { ProjectId = project.Id, Title = "P", Description = "P",
            Category = IncidentCategory.Safety, ReportedById = creator.Id, IsInternal = false };
        var outside = new Incident { ProjectId = other.Id, Title = "Outside", Description = "O", ReportedById = creator.Id, IsInternal = false };
        db.Incidents.AddRange(materials, publicIncident, outside);
        db.ProjectMembers.Add(new ProjectMember { ProjectId = other.Id, UserId = actors["Client Representative"].Id, IsActive = true });
        await db.SaveChangesAsync();
        async Task<int[]> Visible(string role, params string[] extra)
        {
            var access = await QualityAccess.LoadAsync(db, actors[role].Id, new[] { role }.Concat(extra).ToArray());
            return await access!.Incidents(db.Incidents).Select(item => item.Id).ToArrayAsync();
        }
        Assert.Equal([materials.Id], await Visible("Materials Staff"));
        Assert.Equal([materials.Id], await Visible("Worker"));
        Assert.Equal([publicIncident.Id], await Visible("Client Representative"));
        Assert.Equal(new[] { materials.Id, publicIncident.Id }.Order(), (await Visible("Client Representative", "Admin")).Order());
        actors["Client Representative"].OrganizationName = "wrong organization";
        await db.SaveChangesAsync();
        Assert.Empty(await Visible("Client Representative", "Admin"));
    }

    [Fact]
    public async Task IncidentLifecycle_RequiresScopeEvidenceRootCauseIndependentCloseAndReopenReason()
    {
        var pm = actors["Project Manager"].Id;
        var worker = actors["Worker"].Id;
        Assert.True((await Service().CreateIncidentAsync(new IncidentCreateViewModel
        { ProjectId = project.Id, TaskId = task.Id, Title = "Safety", Description = "Incident",
            Severity = IncidentSeverity.High, OccurredAt = DateTime.UtcNow.AddMinutes(-1) }, pm, ["Project Manager"])).Succeeded);
        var incident = await db.Incidents.SingleAsync();
        var assign = new IncidentActionViewModel
        { Action = IncidentActionType.Assign, RowVersion = incident.RowVersion, AssignedToId = worker, DueAt = DateTime.UtcNow.AddDays(1) };
        Assert.False((await Service().UpdateIncidentAsync(incident.Id, assign, worker, ["Worker"])).Succeeded);
        Assert.True((await Service().UpdateIncidentAsync(incident.Id, assign, pm, ["Project Manager"])).Succeeded);
        var resolve = new IncidentActionViewModel
        { Action = IncidentActionType.Resolve, RowVersion = incident.RowVersion, Note = "Khắc phục" };
        Assert.False((await Service().UpdateIncidentAsync(incident.Id, resolve, worker, ["Worker"])).Succeeded);
        resolve.RootCause = "Nguyên nhân gốc";
        Assert.False((await Service().UpdateIncidentAsync(incident.Id, resolve, worker, ["Worker"])).Succeeded);
        var version = await DocumentAsync(project.Id);
        Assert.True((await Service().LinkDocumentAsync(new QualityDocumentLinkViewModel
        { Kind = QualityRecordKind.Incident, RecordId = incident.Id, RowVersion = incident.RowVersion, DocumentVersionId = version.Id },
            pm, ["Project Manager"])).Succeeded);
        resolve.RowVersion = incident.RowVersion;
        Assert.True((await Service().UpdateIncidentAsync(incident.Id, resolve, worker, ["Worker"])).Succeeded);
        var close = new IncidentActionViewModel { Action = IncidentActionType.Close, RowVersion = incident.RowVersion, Note = "Xác minh" };
        Assert.False((await Service().UpdateIncidentAsync(incident.Id, close, worker, ["Worker", "Project Manager"])).Succeeded);
        Assert.True((await Service().UpdateIncidentAsync(incident.Id, close, pm, ["Project Manager"])).Succeeded);
        var reopen = new IncidentActionViewModel { Action = IncidentActionType.Reopen, RowVersion = incident.RowVersion };
        Assert.False((await Service().UpdateIncidentAsync(incident.Id, reopen, pm, ["Project Manager"])).Succeeded);
        reopen.Note = "Tái phát sự cố";
        Assert.True((await Service().UpdateIncidentAsync(incident.Id, reopen, pm, ["Project Manager"])).Succeeded);
        Assert.Equal(IncidentStatus.InProgress, incident.Status);
        Assert.Equal(["Created", "Assign", "DocumentLinked", "Resolve", "Close", "Reopen"],
            (await db.IncidentHistories.OrderBy(item => item.Id).ToListAsync()).Select(item => item.ActionType));
    }

    [Fact]
    public async Task Rfi_VersionsClarificationAndLatestAcceptancePreserveEarlierContent()
    {
        var pm = actors["Project Manager"].Id;
        var rfi = new RfiRequest { ProjectId = project.Id, Subject = "RFI", Question = "Q", CreatedById = creator.Id };
        db.RfiRequests.Add(rfi);
        await db.SaveChangesAsync();
        Assert.True((await Service().RespondRfiAsync(rfi.Id, new RfiRespondViewModel
        { Response = "First", RowVersion = rfi.RowVersion }, pm, ["Project Manager"])).Succeeded);
        var first = await db.RfiResponses.SingleAsync();
        Assert.False((await Service().UpdateRfiAsync(rfi.Id, new RfiActionViewModel
        { Action = RfiActionType.Clarify, RowVersion = rfi.RowVersion }, pm, ["Project Manager"])).Succeeded);
        Assert.True((await Service().UpdateRfiAsync(rfi.Id, new RfiActionViewModel
        { Action = RfiActionType.Clarify, RowVersion = rfi.RowVersion, Note = "Clarify detail" }, pm, ["Project Manager"])).Succeeded);
        Assert.True((await Service().RespondRfiAsync(rfi.Id, new RfiRespondViewModel
        { Response = "Second", RowVersion = rfi.RowVersion }, pm, ["Project Manager"])).Succeeded);
        Assert.False((await Service().UpdateRfiAsync(rfi.Id, new RfiActionViewModel
        { Action = RfiActionType.Close, RowVersion = rfi.RowVersion, ResponseId = first.Id }, pm, ["Project Manager"])).Succeeded);
        var second = await db.RfiResponses.SingleAsync(item => item.RevisionNo == 2);
        Assert.True((await Service().UpdateRfiAsync(rfi.Id, new RfiActionViewModel
        { Action = RfiActionType.Close, RowVersion = rfi.RowVersion, ResponseId = second.Id }, pm, ["Project Manager"])).Succeeded);
        Assert.Equal("First", first.ResponseText);
        Assert.False(first.IsAccepted);
        Assert.True(second.IsAccepted);
        Assert.Equal(pm, rfi.ClosedById);
        Assert.Equal(4, await db.RfiHistories.CountAsync());
    }

    [Fact]
    public async Task Validation_RejectsFutureOccurrenceUndefinedEnumDeadlineAndCrossProjectLinks()
    {
        var pm = actors["Project Manager"].Id;
        var incident = new IncidentCreateViewModel
        { ProjectId = project.Id, Title = "I", Description = "D", OccurredAt = DateTime.UtcNow.AddDays(1) };
        Assert.False((await Service().CreateIncidentAsync(incident, pm, ["Project Manager"])).Succeeded);
        incident.OccurredAt = DateTime.UtcNow.AddDays(-1);
        incident.Category = (IncidentCategory)99;
        Assert.False((await Service().CreateIncidentAsync(incident, pm, ["Project Manager"])).Succeeded);
        incident.Category = IncidentCategory.Other;
        incident.Title = new string('x', 201);
        Assert.False((await Service().CreateIncidentAsync(incident, pm, ["Project Manager"])).Succeeded);
        var otherTask = new TaskEntity { ProjectId = other.Id, Title = "Outside" };
        db.Tasks.Add(otherTask);
        await db.SaveChangesAsync();
        var rfi = new RfiCreateViewModel { ProjectId = project.Id, Subject = "Q", Question = "D" };
        Assert.False((await Service().CreateRfiAsync(rfi, pm, ["Project Manager"])).Succeeded);
        rfi.DueAt = DateTime.UtcNow.AddDays(-1);
        Assert.False((await Service().CreateRfiAsync(rfi, pm, ["Project Manager"])).Succeeded);
        rfi.DueAt = DateTime.UtcNow.AddDays(1);
        rfi.TaskIds = [otherTask.Id];
        Assert.False((await Service().CreateRfiAsync(rfi, pm, ["Project Manager"])).Succeeded);
        Assert.Empty(await db.Incidents.ToListAsync());
        Assert.Empty(await db.RfiRequests.ToListAsync());
        Assert.Empty(await db.RfiHistories.ToListAsync());
    }

    [Fact]
    public async Task Assignment_RejectsInactiveRevokedAndWrongSpecialtyResponders()
    {
        var pm = actors["Project Manager"].Id;
        var rfi = new RfiCreateViewModel { ProjectId = project.Id, Subject = "Q", Question = "D",
            DueAt = DateTime.UtcNow.AddDays(1), AssignedToId = actors["Materials Staff"].Id };
        Assert.False((await Service().CreateRfiAsync(rfi, pm, ["Project Manager"])).Succeeded);
        rfi.IsMaterialsRelated = true;
        actors["Materials Staff"].IsActive = false;
        await db.SaveChangesAsync();
        Assert.False((await Service().CreateRfiAsync(rfi, pm, ["Project Manager"])).Succeeded);
        actors["Materials Staff"].IsActive = true;
        (await db.ProjectMembers.SingleAsync(item => item.UserId == actors["Materials Staff"].Id)).IsActive = false;
        await db.SaveChangesAsync();
        Assert.False((await Service().CreateRfiAsync(rfi, pm, ["Project Manager"])).Succeeded);
        Assert.Empty(await db.RfiRequests.ToListAsync());
    }

    [Theory]
    [InlineData(ProjectStatus.Completed, false)]
    [InlineData(ProjectStatus.Cancelled, false)]
    [InlineData(ProjectStatus.InProgress, true)]
    public async Task ClosedProjects_BlockAllWritesButRetainScopedReading(ProjectStatus status, bool archived)
    {
        var request = await InspectionAsync();
        project.Status = status;
        project.IsArchived = archived;
        await db.SaveChangesAsync();
        var access = await QualityAccess.LoadAsync(db, actors["Admin"].Id, ["Admin"]);
        Assert.Single(await access!.Inspections(db.InspectionRequests).ToListAsync());
        Assert.False((await Service().RecordInspectionAsync(request.Id, new InspectionResultViewModel
        { RowVersion = request.RowVersion, Result = InspectionResult.Passed }, actors["Admin"].Id, ["Admin"])).Succeeded);
        Assert.False((await Service().CreateRfiAsync(new RfiCreateViewModel
        { ProjectId = project.Id, Subject = "Q", Question = "D", DueAt = DateTime.UtcNow.AddDays(1) },
            actors["Admin"].Id, ["Admin"])).Succeeded);
        Assert.Empty(await db.RfiHistories.ToListAsync());
    }

    [Fact]
    public async Task PunchList_RequiresIndependentVerificationBeforeAcceptanceAndSupportsReassignment()
    {
        var request = await InspectionAsync();
        var pm = actors["Project Manager"].Id;
        var worker = actors["Worker"].Id;
        var service = Service();
        Assert.True((await service.RecordInspectionAsync(request.Id, new InspectionResultViewModel
        { RowVersion = request.RowVersion, Result = InspectionResult.Passed }, pm, ["Project Manager"])).Succeeded);
        Assert.True((await service.SavePunchItemAsync(new PunchListViewModel
        { Kind = QualityRecordKind.Inspection, RecordId = request.Id, RowVersion = request.RowVersion, Description = "Finish detail" },
            pm, ["Project Manager"])).Succeeded);
        var item = await db.PunchListItems.SingleAsync();
        Assert.True((await service.SavePunchItemAsync(new PunchListViewModel
        { Kind = QualityRecordKind.Inspection, RecordId = request.Id, ItemId = item.Id, RowVersion = request.RowVersion,
            Status = PunchListStatus.InProgress, AssignedToId = worker, DueDate = DateTime.UtcNow.AddDays(1) }, pm, ["Project Manager"])).Succeeded);
        var version = await DocumentAsync(project.Id);
        Assert.True((await service.LinkDocumentAsync(new QualityDocumentLinkViewModel
        { Kind = QualityRecordKind.Inspection, RecordId = request.Id, RowVersion = request.RowVersion, DocumentVersionId = version.Id },
            pm, ["Project Manager"])).Succeeded);
        Assert.False((await service.AcceptInspectionAsync(request.Id, new AcceptanceViewModel
        { RowVersion = request.RowVersion, DocumentVersionId = version.Id }, pm, ["Project Manager"])).Succeeded);
        Assert.True((await service.SavePunchItemAsync(new PunchListViewModel
        { Kind = QualityRecordKind.Inspection, RecordId = request.Id, ItemId = item.Id, RowVersion = request.RowVersion,
            Status = PunchListStatus.Resolved, Note = "Fixed" }, worker, ["Worker"])).Succeeded);
        Assert.False((await service.SavePunchItemAsync(new PunchListViewModel
        { Kind = QualityRecordKind.Inspection, RecordId = request.Id, ItemId = item.Id, RowVersion = request.RowVersion,
            Status = PunchListStatus.Verified, Note = "Self verify" }, worker, ["Worker", "Project Manager"])).Succeeded);
        Assert.True((await service.SavePunchItemAsync(new PunchListViewModel
        { Kind = QualityRecordKind.Inspection, RecordId = request.Id, ItemId = item.Id, RowVersion = request.RowVersion,
            Status = PunchListStatus.Verified, Note = "Independent check" }, pm, ["Project Manager"])).Succeeded);
        Assert.True((await service.AcceptInspectionAsync(request.Id, new AcceptanceViewModel
        { RowVersion = request.RowVersion, DocumentVersionId = version.Id }, pm, ["Project Manager"])).Succeeded);
        Assert.Equal(4, await db.PunchListHistories.CountAsync());
        Assert.False((await service.SavePunchItemAsync(new PunchListViewModel
        { Kind = QualityRecordKind.Inspection, RecordId = request.Id, ItemId = item.Id, RowVersion = request.RowVersion,
            Status = PunchListStatus.InProgress, AssignedToId = pm, DueDate = DateTime.UtcNow.AddDays(1) }, pm, ["Project Manager"])).Succeeded);
    }

    [Fact]
    public async Task DocumentsAndAcceptance_RejectWrongProjectDraftSelfApprovalAndUnassignedClient()
    {
        var request = await InspectionAsync();
        var pm = actors["Project Manager"].Id;
        var cr = actors["Client Representative"].Id;
        var service = Service();
        Assert.True((await service.RecordInspectionAsync(request.Id, new InspectionResultViewModel
        { RowVersion = request.RowVersion, Result = InspectionResult.Passed }, pm, ["Project Manager"])).Succeeded);
        var outside = await DocumentAsync(other.Id);
        var draft = await DocumentAsync(project.Id, DocumentApprovalStatus.Draft);
        Assert.False((await service.LinkDocumentAsync(new QualityDocumentLinkViewModel
        { Kind = QualityRecordKind.Inspection, RecordId = request.Id, RowVersion = request.RowVersion, DocumentVersionId = outside.Id },
            actors["Admin"].Id, ["Admin"])).Succeeded);
        Assert.True((await service.LinkDocumentAsync(new QualityDocumentLinkViewModel
        { Kind = QualityRecordKind.Inspection, RecordId = request.Id, RowVersion = request.RowVersion, DocumentVersionId = draft.Id },
            pm, ["Project Manager"])).Succeeded);
        Assert.False((await service.AcceptInspectionAsync(request.Id, new AcceptanceViewModel
        { RowVersion = request.RowVersion, DocumentVersionId = draft.Id }, pm, ["Project Manager"])).Succeeded);
        var approved = await DocumentAsync(project.Id);
        Assert.True((await service.LinkDocumentAsync(new QualityDocumentLinkViewModel
        { Kind = QualityRecordKind.Inspection, RecordId = request.Id, RowVersion = request.RowVersion, DocumentVersionId = approved.Id },
            pm, ["Project Manager"])).Succeeded);
        Assert.False((await service.AcceptInspectionAsync(request.Id, new AcceptanceViewModel
        { RowVersion = request.RowVersion, DocumentVersionId = approved.Id }, cr, ["Client Representative"])).Succeeded);
        Assert.True((await service.AssignAcceptanceAsync(request.Id, new InspectionAssignmentViewModel
        { RowVersion = request.RowVersion, AssignedAcceptanceToId = cr }, pm, ["Project Manager"])).Succeeded);
        Assert.True((await service.AcceptInspectionAsync(request.Id, new AcceptanceViewModel
        { RowVersion = request.RowVersion, DocumentVersionId = approved.Id }, cr, ["Client Representative"])).Succeeded);
        Assert.False((await service.AcceptInspectionAsync(request.Id, new AcceptanceViewModel
        { RowVersion = request.RowVersion, DocumentVersionId = approved.Id }, cr, ["Client Representative"])).Succeeded);
    }

    [Fact]
    public async Task TwoActualDbContexts_ConcurrentRfiResponsesOnlyCommitOneRevisionAndHistory()
    {
        var rfi = new RfiRequest { ProjectId = project.Id, Subject = "Concurrent", Question = "Q", CreatedById = creator.Id };
        db.RfiRequests.Add(rfi);
        await db.SaveChangesAsync();
        await using var second = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options);
        var stale = await second.RfiRequests.SingleAsync(item => item.Id == rfi.Id);
        var pm = actors["Project Manager"].Id;
        Assert.True((await Service().RespondRfiAsync(rfi.Id, new RfiRespondViewModel
        { RowVersion = rfi.RowVersion, Response = "Winner" }, pm, ["Project Manager"])).Succeeded);
        var conflict = await Service(second).RespondRfiAsync(rfi.Id, new RfiRespondViewModel
        { RowVersion = stale.RowVersion, Response = "Stale" }, pm, ["Project Manager"]);
        Assert.False(conflict.Succeeded);
        Assert.Contains("cập nhật", conflict.Error);
        await using var verify = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options);
        Assert.Equal("Winner", (await verify.RfiRequests.SingleAsync()).Response);
        Assert.Single(await verify.RfiResponses.ToListAsync());
        Assert.Single(await verify.RfiHistories.ToListAsync());
    }

    [Fact]
    public async Task Histories_AreAppendOnlyIncludingInspectionAndResponseContent()
    {
        var rfi = new RfiRequest { ProjectId = project.Id, Subject = "Q", Question = "D", CreatedById = creator.Id };
        db.RfiRequests.Add(rfi);
        await db.SaveChangesAsync();
        Assert.True((await Service().RespondRfiAsync(rfi.Id, new RfiRespondViewModel
        { Response = "Original", RowVersion = rfi.RowVersion }, actors["Project Manager"].Id, ["Project Manager"])).Succeeded);
        (await db.RfiResponses.SingleAsync()).ResponseText = "Tampered";
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
        db.ChangeTracker.Clear();
        db.RfiHistories.Remove(await db.RfiHistories.SingleAsync());
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
        db.ChangeTracker.Clear();
        var request = await InspectionAsync();
        Assert.True((await Service().RecordInspectionAsync(request.Id, new InspectionResultViewModel
        { RowVersion = request.RowVersion, Result = InspectionResult.Passed }, actors["Project Manager"].Id, ["Project Manager"])).Succeeded);
        (await db.InspectionHistories.SingleAsync()).Notes = "Tampered";
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task ClosedProjectPrint_IsReadOnlyAndNotConfusedWithSelfApproval()
    {
        var pm = actors["Project Manager"].Id;
        var request = await InspectionAsync(pm);
        Assert.True((await Service().RecordInspectionAsync(request.Id, new InspectionResultViewModel
        { RowVersion = request.RowVersion, Result = InspectionResult.Passed }, actors["Supervising Engineer"].Id, ["Supervising Engineer"])).Succeeded);
        project.Status = ProjectStatus.Completed;
        await db.SaveChangesAsync();
        var access = await QualityAccess.LoadAsync(db, pm, ["Project Manager"]);
        Assert.True(access!.CanPrint(request));
        Assert.False(access.CanAccept(request));
        Assert.False((await QualityAccess.LoadAsync(db, actors["Site Manager"].Id, ["Site Manager"]))!.CanPrint(request));
    }

    [Fact]
    public async Task VietnameseTimezoneAndScopedDashboardDoNotChangeOtherModules()
    {
        Assert.Equal(new DateTime(2026, 11, 28, 1, 30, 0, DateTimeKind.Utc),
            QualityTime.ToUtc(new DateTime(2026, 11, 28, 8, 30, 0, DateTimeKind.Unspecified)));
        var stock = new Material { MaterialCode = "M", Name = "Material", Unit = "kg", CurrentStock = 25 };
        var equipment = new Equipment { EquipmentCode = "E", Name = "Equipment", Status = EquipmentStatus.Available };
        db.AddRange(stock, equipment);
        await db.SaveChangesAsync();
        var stamp = task.ConcurrencyStamp;
        var pm = actors["Project Manager"].Id;
        Assert.True((await Service().CreateIncidentAsync(new IncidentCreateViewModel
        { ProjectId = project.Id, Title = "I", Description = "D", Category = IncidentCategory.Materials,
            OccurredAt = DateTime.UtcNow.AddMinutes(-1), TaskId = task.Id }, pm, ["Project Manager"])).Succeeded);
        Assert.True((await Service().CreateRfiAsync(new RfiCreateViewModel
        { ProjectId = project.Id, Subject = "Q", Question = "D", DueAt = DateTime.UtcNow.AddDays(1) }, pm, ["Project Manager"])).Succeeded);
        var access = await TaskAccess.LoadAsync(db, actors["Materials Staff"].Id, ["Materials Staff"]);
        var summary = await new DashboardService(db).GetSummaryAsync(access!);
        Assert.Equal(1, summary.OpenIncidentCount);
        Assert.Equal(0, summary.OpenRfiCount);
        Assert.Equal(25m, stock.CurrentStock);
        Assert.Equal(EquipmentStatus.Available, equipment.Status);
        Assert.Equal(stamp, task.ConcurrencyStamp);
        Assert.Equal(100m, task.PercentComplete);
        Assert.Empty(await db.MaterialTransactions.ToListAsync());
        Assert.Empty(await db.EquipmentMaintenanceLogs.ToListAsync());
        Assert.Empty(await db.TaskProgressHistories.ToListAsync());
    }

    private async Task<InspectionRequest> InspectionAsync(string? requester = null)
    {
        var request = new InspectionRequest { ProjectId = project.Id, TaskId = task.Id,
            RequestedById = requester ?? creator.Id, IsMaterialsRelated = true };
        db.InspectionRequests.Add(request);
        await db.SaveChangesAsync();
        return request;
    }

    private async Task<DocumentVersion> DocumentAsync(int projectId, DocumentApprovalStatus status = DocumentApprovalStatus.Approved)
    {
        var document = new ProjectDocument
        {
            ProjectId = projectId, DocumentCode = $"DOC-{Guid.NewGuid():N}", Title = "Biên bản", Category = "Other",
            FileName = "minutes.pdf", StoredFileName = "minutes.pdf", ContentType = "application/pdf",
            UploadedById = creator.Id, CreatedByUserId = creator.Id, ApprovalStatus = status,
            Versions = [new DocumentVersion
            { VersionNumber = 1, OriginalFileName = "minutes.pdf", StoredFileName = "minutes.pdf",
                RelativeStoragePath = "Documents/minutes.pdf", ContentType = "application/pdf",
                UploadedById = creator.Id, CreatedByUserId = creator.Id, ApprovalStatus = status }]
        };
        db.ProjectDocuments.Add(document);
        await db.SaveChangesAsync();
        return document.Versions.Single();
    }

    private sealed class TestEnvironment(string path) : IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = "Tests";
        public string EnvironmentName { get; set; } = "Testing";
        public string ContentRootPath { get; set; } = path;
        public string WebRootPath { get; set; } = path;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
    }
}
