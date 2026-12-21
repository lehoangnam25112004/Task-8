using System.Security.Claims;
using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Helpers;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.Services;
using ConstructionProjectManagement.ViewModels;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using TaskEntity = ConstructionProjectManagement.Models.Task;
using Task = System.Threading.Tasks.Task;

namespace ConstructionProjectManagement.Tests;

public sealed class Task10ConstructionLogTests(
    Task10ConstructionLogTests.Task10DatabaseFixture fixture) :
    IClassFixture<Task10ConstructionLogTests.Task10DatabaseFixture>
{
    [Theory]
    [InlineData("AttachmentUnlinked", "{\"Attachments\":[{\"Id\":42,\"StorageName\":\"secret-hash\"}],\"LegacyStorageName\":null}",
        "Tệp minh chứng: Đã gỡ liên kết 1 tệp đính kèm; tệp gốc vẫn được giữ lại.")]
    [InlineData("AttachmentUnlinked", "{\"Attachments\":[{},{}],\"LegacyStorageName\":\"secret-hash\"}",
        "Tệp minh chứng: Đã gỡ liên kết 3 tệp đính kèm; tệp gốc vẫn được giữ lại.")]
    [InlineData("AttachmentUnlinked", "{\"Attachments\":[],\"LegacyStorageName\":\"\"}", "Không có thông tin bổ sung.")]
    [InlineData("AttachmentUnlinked", "{\"Attachments\":[null],\"LegacyStorageName\":null}", "Không có thông tin bổ sung.")]
    [InlineData("AttachmentUnlinked", "{\"Attachments\":[{}],\"LegacyStorageName\":{}}", "Không có thông tin bổ sung.")]
    [InlineData("AttachmentUnlinked", "{invalid secret-hash", "Không có thông tin bổ sung.")]
    [InlineData("Created", "{\"Attachments\":[{\"Id\":42}]}", "Không có thông tin bổ sung.")]
    [InlineData("Updated", "{\"Before\":{\"Status\":0},\"After\":{\"Status\":1,\"ProjectId\":42}}",
        "Trạng thái chuyển từ Nháp sang Chờ kiểm tra.")]
    [InlineData("Created", "{\"Before\":null,\"After\":{\"Status\":\"Locked\"}}", "Trạng thái sau thao tác: Đã khóa.")]
    [InlineData("Updated", "{\"After\":{\"Status\":999}}", "Không có thông tin bổ sung.")]
    [InlineData("Updated", null, "Không có thông tin bổ sung.")]
    public void AuditSnapshot_ProducesSafeBusinessSummary(string action, string? json, string expected)
    {
        var history = new ConstructionLogHistory { Action = action, SnapshotJson = json };
        var summary = ConstructionLogAuditDisplay.DescribeSnapshot(history);
        Assert.Equal(expected, summary);
        Assert.DoesNotContain("secret-hash", summary);
        Assert.DoesNotContain("ProjectId", summary);
    }

    [Fact]
    public void DetailTables_FilterAndPageEachCollectionIndependently()
    {
        var log = new ConstructionLog { CreatedById = "actor", AttachmentStorageName = "legacy", AttachmentFileName = "legacy.pdf" };
        var equipment = new Equipment { EquipmentCode = "EQ", Name = "Equipment" };
        for (var index = 0; index < 25; index++)
        {
            var matches = index < 22;
            log.Activities.Add(new() { ActivityDescription = "MATCH", ExecutionStatus = matches ? "InProgress" : "Completed" });
            log.Workforces.Add(new() { RoleOrTrade = "MATCH", ConstructionTeamId = matches ? 1 : null, EmployeeId = matches ? null : 1 });
            log.Equipments.Add(new() { Equipment = equipment, StopReason = "MATCH", ConditionStatus = matches ? "Good" : "Stopped" });
            log.Materials.Add(new() { MaterialNameSnapshot = "MATCH", Unit = "kg", UsageType = matches ? "Used" : "Other" });
            log.Attachments.Add(new() { Id = index + 1, FileName = "MATCH.pdf", ContentType = "application/pdf",
                ProjectDocumentId = matches ? null : 1 });
            log.Histories.Add(new() { Id = index + 1, SummaryVietnamese = "MATCH", Action = matches ? "Created" : "Updated" });
        }
        var context = new DefaultHttpContext();
        context.Request.QueryString = new QueryString("?activityStatus=InProgress&activityKeyword=MATCH&activityPage=2" +
            "&workforceKind=team&workforceKeyword=MATCH&workforcePage=2" +
            "&equipmentCondition=Good&equipmentKeyword=MATCH&equipmentPage=2" +
            "&materialUsage=Used&materialKeyword=MATCH&materialPage=2" +
            "&evidenceType=upload&evidenceKeyword=MATCH&evidencePage=2" +
            "&auditAction=Created&auditKeyword=MATCH&auditPage=2");
        Assert.True(ConstructionLogDetailsTables.TryCreate(log, context.Request.Query, out var tables));
        Assert.All(new[] { tables.Activities.Pagination, tables.Workforces.Pagination, tables.Equipment.Pagination,
            tables.Materials.Pagination, tables.Evidence.Pagination, tables.Audit.Pagination }, page =>
            { Assert.Equal(22, page.TotalCount); Assert.Equal(2, page.Page); Assert.Equal(2, page.TotalPages); });
        Assert.Equal(2, tables.Activities.Items.Count);
        Assert.Equal(2, tables.Workforces.Items.Count);
        Assert.Equal(2, tables.Equipment.Items.Count);
        Assert.Equal(2, tables.Materials.Items.Count);
        Assert.Equal(2, tables.Evidence.Items.Count);
        Assert.Equal(2, tables.Audit.Items.Count);
        Assert.Equal(26, tables.AllEvidence.Count);

        log.Workforces.Add(new() { RoleOrTrade = "Both", ConstructionTeamId = 1, EmployeeId = 1 });
        context.Request.QueryString = new QueryString("?workforceKind=team&workforceKeyword=Both");
        Assert.True(ConstructionLogDetailsTables.TryCreate(log, context.Request.Query, out tables));
        Assert.Single(tables.Workforces.Items);
        context.Request.QueryString = new QueryString("?workforceKind=employee&workforceKeyword=Both");
        Assert.True(ConstructionLogDetailsTables.TryCreate(log, context.Request.Query, out tables));
        Assert.Single(tables.Workforces.Items);
        context.Request.QueryString = new QueryString("?evidenceType=upload");
        Assert.True(ConstructionLogDetailsTables.TryCreate(log, context.Request.Query, out tables));
        Assert.Equal(23, tables.Evidence.Pagination.TotalCount);
        Assert.Contains(tables.Evidence.Items, item => item.Attachment is null);
        context.Request.QueryString = new QueryString("?evidenceType=document");
        Assert.True(ConstructionLogDetailsTables.TryCreate(log, context.Request.Query, out tables));
        Assert.Equal(3, tables.Evidence.Pagination.TotalCount);
        context.Request.QueryString = new QueryString("?auditPage=0");
        Assert.False(ConstructionLogDetailsTables.TryCreate(log, context.Request.Query, out _));
        context.Request.QueryString = new QueryString("?evidenceType=invalid");
        Assert.False(ConstructionLogDetailsTables.TryCreate(log, context.Request.Query, out _));
    }

    [Fact]
    public void DetailTables_FilterWbsTeamRoleEquipmentCategoryAndAuditActorBeforePaging()
    {
        var log = new ConstructionLog { CreatedById = "actor-a" };
        var wbs = new WorkItem { Id = 11, WbsCode = "WBS-A", Name = "Hạng mục A" };
        var otherWbs = new WorkItem { Id = 12, WbsCode = "WBS-B", Name = "Hạng mục B" };
        var team = new ConstructionTeam { Id = 21, Name = "Đội A" };
        var otherTeam = new ConstructionTeam { Id = 22, Name = "Đội B" };
        var equipment = new Equipment { EquipmentCode = "EQ-A", Name = "Máy A", Category = "Crane" };
        var otherEquipment = new Equipment { EquipmentCode = "EQ-B", Name = "Máy B", Category = "Truck" };
        for (var index = 0; index < 23; index++)
        {
            log.Activities.Add(new() { ActivityDescription = "MATCH", ExecutionStatus = "InProgress", WorkItemId = 11, WorkItem = wbs });
            log.Workforces.Add(new() { RoleOrTrade = "Welder", ConstructionTeamId = 21, ConstructionTeam = team });
            log.Equipments.Add(new() { Equipment = equipment, ConditionStatus = "Good" });
            log.Histories.Add(new() { Id = index + 1, ActorId = "actor-a", ActorNameSnapshot = "Người A",
                SummaryVietnamese = "MATCH", Action = "Created" });
        }
        log.Activities.Add(new() { ActivityDescription = "MATCH", ExecutionStatus = "InProgress", WorkItemId = 12, WorkItem = otherWbs });
        log.Workforces.Add(new() { RoleOrTrade = "Welder", ConstructionTeamId = 22, ConstructionTeam = otherTeam });
        log.Workforces.Add(new() { RoleOrTrade = "Foreman", ConstructionTeamId = 21, ConstructionTeam = team });
        log.Equipments.Add(new() { Equipment = otherEquipment, ConditionStatus = "Good" });
        log.Histories.Add(new() { ActorId = "actor-b", ActorNameSnapshot = "Người B", SummaryVietnamese = "MATCH", Action = "Created" });
        var context = new DefaultHttpContext();
        context.Request.QueryString = new QueryString("?activityStatus=InProgress&activityWbs=11&activityPage=2" +
            "&workforceKind=team&workforceTeam=21&workforceRole=Welder&workforcePage=2" +
            "&equipmentCondition=Good&equipmentCategory=Crane&equipmentPage=2" +
            "&auditAction=Created&auditActor=actor-a&auditPage=2");
        Assert.True(ConstructionLogDetailsTables.TryCreate(log, context.Request.Query, out var tables));
        Assert.All(new[] { tables.Activities.Pagination, tables.Workforces.Pagination, tables.Equipment.Pagination,
            tables.Audit.Pagination }, page =>
            { Assert.Equal(23, page.TotalCount); Assert.Equal(2, page.Page); Assert.Equal(3, page.LastItem - page.FirstItem + 1); });
        Assert.Contains(tables.Activities.Pagination.Filters.Single(filter => filter.Name == "activityWbs").Options,
            option => option.Value == "11" && option.Label.Contains("WBS-A"));
        Assert.Contains(tables.Workforces.Pagination.Filters.Single(filter => filter.Name == "workforceTeam").Options,
            option => option.Value == "21" && option.Label == "Đội A");
        Assert.Contains(tables.Audit.Pagination.Filters.Single(filter => filter.Name == "auditActor").Options,
            option => option.Value == "actor-a" && option.Label == "Người A");
        context.Request.QueryString = new QueryString("?activityWbs=unknown&workforceRole=missing&equipmentCategory=missing&auditActor=missing");
        Assert.True(ConstructionLogDetailsTables.TryCreate(log, context.Request.Query, out tables));
        Assert.Empty(tables.Activities.Items);
        Assert.Empty(tables.Workforces.Items);
        Assert.Empty(tables.Equipment.Items);
        Assert.Empty(tables.Audit.Items);
    }

    [Theory]
    [InlineData("image", "photo.JPG", true)]
    [InlineData("image", "photo.jpeg", true)]
    [InlineData("image", "photo.PNG", true)]
    [InlineData("image", "photo.webp", true)]
    [InlineData("pdf", "report.PDF", true)]
    [InlineData("excel", "report.XLS", true)]
    [InlineData("excel", "report.xlsx", true)]
    [InlineData("powerpoint", "slides.PPT", true)]
    [InlineData("powerpoint", "slides.pptx", true)]
    [InlineData("other", "document.DOCX", true)]
    [InlineData("other", "no-extension", true)]
    [InlineData("other", "report.pdf", false)]
    public void DetailTables_FilterEvidenceByFormatAndSource(string format, string fileName, bool matches)
    {
        var log = new ConstructionLog
        {
            CreatedById = "actor", AttachmentStorageName = "legacy", AttachmentFileName = fileName,
            Attachments = [new ConstructionLogAttachment { Id = 1, FileName = fileName, ProjectDocumentId = 123 },
                new ConstructionLogAttachment { Id = 2, FileName = "different.pdf" }]
        };
        var context = new DefaultHttpContext();
        context.Request.QueryString = new QueryString($"?evidenceFormat={format}&evidenceType=document&evidenceKeyword={Uri.EscapeDataString(fileName)}");
        Assert.True(ConstructionLogDetailsTables.TryCreate(log, context.Request.Query, out var tables));
        Assert.Equal(matches ? 1 : 0, tables.Evidence.Pagination.TotalCount);
        Assert.Equal(3, tables.AllEvidence.Count);
        context.Request.QueryString = new QueryString($"?evidenceFormat={format}&evidenceType=upload&evidenceKeyword={Uri.EscapeDataString(fileName)}");
        Assert.True(ConstructionLogDetailsTables.TryCreate(log, context.Request.Query, out tables));
        Assert.Equal(matches ? 1 : 0, tables.Evidence.Pagination.TotalCount);
        context.Request.QueryString = new QueryString("?evidenceFormat=invalid");
        Assert.False(ConstructionLogDetailsTables.TryCreate(log, context.Request.Query, out _));
    }

    [Fact]
    public async Task TC10_01_ProjectScope_IsolatesLogsAcrossProjects()
    {
        await using var db = fixture.CreateDb();
        var (projectA, _) = await AddProjectAsync(db, "A");
        var (projectB, _) = await AddProjectAsync(db, "B");
        var (pm, principal) = await AddActorAsync(db, RoleNames.ProjectManager, projectA);
        var logA = await AddLogAsync(db, projectA, pm.Id);
        var logB = await AddLogAsync(db, projectB, pm.Id);
        var service = Service(db);

        var page = await service.GetPagedLogsAsync(principal, new ConstructionLogFilterViewModel());
        Assert.Contains(page.Logs, item => item.Id == logA.Id);
        Assert.DoesNotContain(page.Logs, item => item.Id == logB.Id);
        Assert.Null(await service.GetLogDetailsAsync(principal, logB.Id));
    }

    [Fact]
    public async Task TC10_02_ClientRepresentative_OnlySeesSubmittedAndAbove()
    {
        await using var db = fixture.CreateDb();
        var (project, _) = await AddProjectAsync(db, "CLIENT-A", "Khách hàng A");
        var (client, principal) = await AddActorAsync(
            db, RoleNames.ClientRepresentative, project, organization: "Khách hàng A");
        var draft = await AddLogAsync(db, project, client.Id, ConstructionLogStatus.Draft);
        var submitted = await AddLogAsync(db, project, client.Id, ConstructionLogStatus.Submitted);
        var revision = await AddLogAsync(db, project, client.Id, ConstructionLogStatus.RevisionRequired);
        var confirmed = await AddLogAsync(db, project, client.Id, ConstructionLogStatus.Confirmed);
        var locked = await AddLogAsync(db, project, client.Id, ConstructionLogStatus.Locked);
        var service = Service(db);

        var page = await service.GetPagedLogsAsync(principal, new ConstructionLogFilterViewModel());
        Assert.DoesNotContain(page.Logs, item => item.Id == draft.Id || item.Id == revision.Id);
        Assert.Contains(page.Logs, item => item.Id == submitted.Id);
        Assert.Contains(page.Logs, item => item.Id == confirmed.Id);
        Assert.Contains(page.Logs, item => item.Id == locked.Id);
        Assert.Null(await service.GetLogDetailsAsync(principal, draft.Id));
    }

    [Fact]
    public async Task TC10_03_MultiRoleWithClient_EnforcesClientOrganizationScope()
    {
        await using var db = fixture.CreateDb();
        var (matchingProject, _) = await AddProjectAsync(db, "CLIENT-MATCH", "Khách hàng A");
        var (otherProject, _) = await AddProjectAsync(db, "CLIENT-OTHER", "Khách hàng B");
        var (actor, principal) = await AddActorAsync(
            db, RoleNames.ProjectDirector, matchingProject, RoleNames.ClientRepresentative, "Khách hàng A");
        db.ProjectMembers.Add(new ProjectMember
        {
            ProjectId = otherProject.Id, UserId = actor.Id, IsActive = true
        });
        await db.SaveChangesAsync();
        var matchingLog = await AddLogAsync(db, matchingProject, actor.Id, ConstructionLogStatus.Submitted);
        var otherLog = await AddLogAsync(db, otherProject, actor.Id, ConstructionLogStatus.Submitted);

        var page = await Service(db).GetPagedLogsAsync(principal, new ConstructionLogFilterViewModel());
        Assert.Contains(page.Logs, item => item.Id == matchingLog.Id);
        Assert.DoesNotContain(page.Logs, item => item.Id == otherLog.Id);
    }

    [Fact]
    public async Task TC10_04_InactiveUserOrRevokedMembership_IsBlockedOnPost()
    {
        await using var db = fixture.CreateDb();
        var (project, _) = await AddProjectAsync(db, "MEMBERSHIP");
        var (inactive, inactivePrincipal) = await AddActorAsync(db, RoleNames.SiteManager, project);
        inactive.IsActive = false;
        await db.SaveChangesAsync();
        Assert.False((await Service(db).SaveDraftAsync(inactivePrincipal, Draft(project.Id))).Succeeded);

        var (revoked, revokedPrincipal) = await AddActorAsync(db, RoleNames.ProjectManager, project);
        var membership = await db.ProjectMembers.SingleAsync(member => member.UserId == revoked.Id);
        membership.IsActive = false;
        await db.SaveChangesAsync();
        Assert.False((await Service(db).SaveDraftAsync(revokedPrincipal, Draft(project.Id))).Succeeded);
    }

    [Fact]
    public async Task TC10_05_WorkerAndMaterialsStaff_ScopedPermissions()
    {
        await using var db = fixture.CreateDb();
        var (project, _) = await AddProjectAsync(db, "WORKER-MS");
        var (worker, workerPrincipal) = await AddActorAsync(db, RoleNames.Worker, project);
        var service = Service(db);
        var workerSave = await service.SaveDraftAsync(workerPrincipal, Draft(project.Id));
        Assert.True(workerSave.Succeeded, workerSave.Error);
        var workerLog = await db.ConstructionLogs.SingleAsync(log => log.CreatedById == worker.Id);
        Assert.False((await service.TransitionStatusAsync(
            workerPrincipal, workerLog.Id, LogWorkflowAction.Submit, null)).Succeeded);

        var (manager, managerPrincipal) = await AddActorAsync(db, RoleNames.SiteManager, project);
        var managerLog = await AddLogAsync(db, project, manager.Id);
        var (materialsStaff, materialsPrincipal) = await AddActorAsync(db, RoleNames.MaterialsStaff, project);
        var materialEdit = Draft(project.Id, managerLog.Id, managerLog.RowVersion);
        materialEdit.Weather = string.Empty;
        materialEdit.WorkPerformed = string.Empty;
        materialEdit.MaterialsUsed = "Xi măng bổ sung";
        materialEdit.Materials.Add(new ConstructionLogMaterialInputViewModel
        {
            MaterialNameSnapshot = "Xi măng",
            QuantityUsed = 50,
            Unit = "bao"
        });
        var result = await service.SaveDraftAsync(materialsPrincipal, materialEdit);
        Assert.True(result.Succeeded, result.Error);
        var updated = await db.ConstructionLogs.Include(log => log.Materials)
            .SingleAsync(log => log.Id == managerLog.Id);
        Assert.Equal("Công việc cũ", updated.WorkPerformed);
        Assert.Equal("Xi măng bổ sung", updated.MaterialsUsed);
        Assert.Single(updated.Materials);
        Assert.False((await service.SaveDraftAsync(materialsPrincipal, Draft(project.Id))).Succeeded);
    }

    [Fact]
    public async Task TC10_06_FullWorkflow_DraftToLockedAndReopen()
    {
        await using var db = fixture.CreateDb();
        var (project, _) = await AddProjectAsync(db, "WORKFLOW");
        var (siteManager, sm) = await AddActorAsync(db, RoleNames.SiteManager, project);
        var (engineer, se) = await AddActorAsync(db, RoleNames.SupervisingEngineer, project);
        var (manager, pm) = await AddActorAsync(db, RoleNames.ProjectManager, project);
        var service = Service(db);

        Assert.True((await service.SaveDraftAsync(sm, Draft(project.Id))).Succeeded);
        var log = await db.ConstructionLogs.SingleAsync(item => item.CreatedById == siteManager.Id);
        Assert.True((await service.TransitionStatusAsync(sm, log.Id, LogWorkflowAction.Submit, null)).Succeeded);
        Assert.True((await service.TransitionStatusAsync(se, log.Id, LogWorkflowAction.RequestRevision, "Bổ sung số liệu")).Succeeded);

        log = await db.ConstructionLogs.SingleAsync(item => item.Id == log.Id);
        var edit = Draft(project.Id, log.Id, log.RowVersion);
        edit.WorkPerformed = "Đã cập nhật khối lượng";
        Assert.True((await service.SaveDraftAsync(sm, edit)).Succeeded);
        Assert.True((await service.TransitionStatusAsync(sm, log.Id, LogWorkflowAction.Submit, null)).Succeeded);
        Assert.True((await service.TransitionStatusAsync(se, log.Id, LogWorkflowAction.Confirm, null)).Succeeded);
        Assert.True((await service.TransitionStatusAsync(pm, log.Id, LogWorkflowAction.ApproveLock, null)).Succeeded);
        Assert.True((await service.TransitionStatusAsync(pm, log.Id, LogWorkflowAction.Reopen, "Đính chính")).Succeeded);

        var saved = await db.ConstructionLogs.Include(item => item.Histories)
            .SingleAsync(item => item.Id == log.Id);
        Assert.Equal(ConstructionLogStatus.RevisionRequired, saved.Status);
        Assert.Equal(ConstructionLogStatus.RevisionRequired, saved.Histories.OrderByDescending(item => item.Id).First().ToStatus);
        Assert.Equal(8, saved.Histories.Count);
        Assert.All(saved.Histories, item => Assert.False(string.IsNullOrWhiteSpace(item.SummaryVietnamese)));
    }

    [Fact]
    public async Task TC10_07_CreatorCannotSelfConfirmOrSelfApprove()
    {
        await using var db = fixture.CreateDb();
        var (project, _) = await AddProjectAsync(db, "SELF-APPROVAL");
        var (engineer, se) = await AddActorAsync(db, RoleNames.SupervisingEngineer, project);
        var service = Service(db);
        Assert.True((await service.SaveDraftAsync(se, Draft(project.Id))).Succeeded);
        var log = await db.ConstructionLogs.SingleAsync(item => item.CreatedById == engineer.Id);
        Assert.True((await service.TransitionStatusAsync(se, log.Id, LogWorkflowAction.Submit, null)).Succeeded);
        Assert.False((await service.TransitionStatusAsync(se, log.Id, LogWorkflowAction.Confirm, null)).Succeeded);

        var (manager, pm) = await AddActorAsync(db, RoleNames.ProjectManager, project);
        Assert.True((await service.SaveDraftAsync(pm, Draft(project.Id))).Succeeded);
        var managerLog = await db.ConstructionLogs.SingleAsync(item => item.CreatedById == manager.Id);
        Assert.True((await service.TransitionStatusAsync(pm, managerLog.Id, LogWorkflowAction.Submit, null)).Succeeded);
        Assert.True((await service.TransitionStatusAsync(se, managerLog.Id, LogWorkflowAction.Confirm, null)).Succeeded);
        Assert.False((await service.TransitionStatusAsync(pm, managerLog.Id, LogWorkflowAction.ApproveLock, null)).Succeeded);
    }

    [Fact]
    public async Task TC10_08_DateValidation_BlocksFutureDateAndRequiresLateReason()
    {
        await using var db = fixture.CreateDb();
        var (project, _) = await AddProjectAsync(db, "DATES");
        var (_, principal) = await AddActorAsync(db, RoleNames.SiteManager, project);
        var service = Service(db);
        var tomorrow = Draft(project.Id);
        tomorrow.LogDate = VietnamToday().AddDays(1);
        Assert.False((await service.SaveDraftAsync(principal, tomorrow)).Succeeded);

        var late = Draft(project.Id);
        late.LogDate = VietnamToday().AddDays(-3);
        Assert.False((await service.SaveDraftAsync(principal, late)).Succeeded);
        late.LateReason = "Mất kết nối tại công trường";
        Assert.True((await service.SaveDraftAsync(principal, late)).Succeeded);
        Assert.True(await db.ConstructionLogs.AnyAsync(log => log.IsLateEntry && log.LateReason == late.LateReason));
    }

    [Theory]
    [InlineData(ProjectStatus.Completed, false)]
    [InlineData(ProjectStatus.Cancelled, false)]
    [InlineData(ProjectStatus.InProgress, false)]
    [InlineData(ProjectStatus.InProgress, true)]
    public async Task TC10_09_ClosedOrArchivedProject_IsReadOnly(ProjectStatus status, bool archived)
    {
        await using var db = fixture.CreateDb();
        var (project, _) = await AddProjectAsync(db, "READONLY");
        var (manager, principal) = await AddActorAsync(db, RoleNames.ProjectManager, project);
        var log = await AddLogAsync(db, project, manager.Id);
        project.Status = status;
        project.IsArchived = archived;
        await db.SaveChangesAsync();
        var service = Service(db);

        Assert.Equal(!archived && status is not (ProjectStatus.Completed or ProjectStatus.Cancelled),
            (await service.SaveDraftAsync(principal, Draft(project.Id, log.Id, log.RowVersion))).Succeeded);
        if (archived || status is ProjectStatus.Completed or ProjectStatus.Cancelled)
        {
            Assert.NotNull(await service.GetLogDetailsAsync(principal, log.Id));
            Assert.False((await service.TransitionStatusAsync(
                principal, log.Id, LogWorkflowAction.Submit, null)).Succeeded);
        }
    }

    [Fact]
    public async Task TC10_10_SavingMaterialInLog_DoesNotDeductWarehouseStock()
    {
        await using var db = fixture.CreateDb();
        var (project, _) = await AddProjectAsync(db, "MATERIAL-NO-STOCK");
        var (actor, principal) = await AddActorAsync(db, RoleNames.SiteManager, project);
        var material = new Material
        {
            MaterialCode = "M-" + Guid.NewGuid().ToString("N")[..8],
            Name = "Vật tư thử nghiệm", Unit = "bao", CurrentStock = 100
        };
        db.Materials.Add(material);
        await db.SaveChangesAsync();
        db.MaterialTransactions.Add(new MaterialTransaction
        {
            MaterialId = material.Id, ProjectId = project.Id, Quantity = 100,
            QuantityBefore = 0, QuantityAfter = 100,
            Type = MaterialTransactionType.Receipt, PerformedById = actor.Id
        });
        await db.SaveChangesAsync();
        var transactionCount = await db.MaterialTransactions.CountAsync();
        var before = material.CurrentStock;
        var model = Draft(project.Id);
        model.Materials.Add(new ConstructionLogMaterialInputViewModel
        {
            MaterialId = material.Id, MaterialNameSnapshot = material.Name,
            QuantityUsed = 50, Unit = material.Unit
        });

        var result = await Service(db).SaveDraftAsync(principal, model);
        Assert.True(result.Succeeded, result.Error);
        Assert.Equal(before, (await db.Materials.SingleAsync(item => item.Id == material.Id)).CurrentStock);
        Assert.Equal(transactionCount, await db.MaterialTransactions.CountAsync());
    }

    [Fact]
    public async Task EditingMaterial_PreservesOriginalTransactionAndRejectsTampering()
    {
        await using var db = fixture.CreateDb();
        var (project, _) = await AddProjectAsync(db, "MATERIAL-LINK");
        var (actor, principal) = await AddActorAsync(db, RoleNames.SiteManager, project);
        var log = await AddLogAsync(db, project, actor.Id);
        var otherLog = await AddLogAsync(db, project, actor.Id);
        var material = new Material
        {
            MaterialCode = "M-" + Guid.NewGuid().ToString("N")[..8], Name = "Vật tư", Unit = "kg"
        };
        db.Materials.Add(material);
        await db.SaveChangesAsync();
        var transactions = Enumerable.Range(0, 2).Select(_ => new MaterialTransaction
        {
            MaterialId = material.Id, ProjectId = project.Id, Quantity = 10,
            QuantityBefore = 0, QuantityAfter = 10, Type = MaterialTransactionType.Receipt,
            PerformedById = actor.Id
        }).ToArray();
        db.MaterialTransactions.AddRange(transactions);
        await db.SaveChangesAsync();
        var original = new ConstructionLogMaterial
        {
            ConstructionLogId = log.Id, MaterialId = material.Id, MaterialTransactionId = transactions[0].Id,
            MaterialNameSnapshot = material.Name, QuantityUsed = 1, Unit = material.Unit
        };
        var foreign = new ConstructionLogMaterial
        {
            ConstructionLogId = otherLog.Id, MaterialId = material.Id,
            MaterialNameSnapshot = material.Name, QuantityUsed = 1, Unit = material.Unit
        };
        db.ConstructionLogMaterials.AddRange(original, foreign);
        await db.SaveChangesAsync();
        var model = Draft(project.Id, log.Id, log.RowVersion);
        var row = new ConstructionLogMaterialInputViewModel
        {
            Id = original.Id, MaterialId = material.Id, MaterialNameSnapshot = material.Name,
            QuantityUsed = 2, Unit = material.Unit
        };
        model.Materials.Add(row);
        var service = Service(db);

        row.MaterialTransactionId = transactions[1].Id;
        Assert.False((await service.SaveDraftAsync(principal, model)).Succeeded);
        row.MaterialTransactionId = null;
        row.Id = foreign.Id;
        Assert.False((await service.SaveDraftAsync(principal, model)).Succeeded);
        row.Id = original.Id;
        model.Materials.Add(new ConstructionLogMaterialInputViewModel { Id = original.Id });
        Assert.False((await service.SaveDraftAsync(principal, model)).Succeeded);
        model.Materials.RemoveAt(1);
        row.MaterialId = null;
        Assert.False((await service.SaveDraftAsync(principal, model)).Succeeded);
        row.MaterialId = material.Id;

        var saved = await service.SaveDraftAsync(principal, model);
        Assert.True(saved.Succeeded, saved.Error);
        db.ChangeTracker.Clear();
        var result = Assert.Single(await db.ConstructionLogMaterials.AsNoTracking()
            .Where(item => item.ConstructionLogId == log.Id).ToListAsync());
        Assert.Equal(transactions[0].Id, result.MaterialTransactionId);
        Assert.Equal(2, result.QuantityUsed);
    }

    [Fact]
    public async Task WorkerOnly_CannotModifyMaterialRowsThroughPost()
    {
        await using var db = fixture.CreateDb();
        var (project, _) = await AddProjectAsync(db, "WORKER-MATERIAL");
        var (worker, principal) = await AddActorAsync(db, RoleNames.Worker, project);
        var log = await AddLogAsync(db, project, worker.Id);
        db.ConstructionLogMaterials.Add(new ConstructionLogMaterial
        {
            ConstructionLogId = log.Id, MaterialNameSnapshot = "Vật tư gốc", QuantityUsed = 1, Unit = "kg"
        });
        await db.SaveChangesAsync();
        var model = Draft(project.Id, log.Id, log.RowVersion);
        model.Materials.Add(new ConstructionLogMaterialInputViewModel
        {
            MaterialNameSnapshot = "Vật tư giả", QuantityUsed = 5, Unit = "kg"
        });

        var result = await Service(db).SaveDraftAsync(principal, model);
        Assert.True(result.Succeeded, result.Error);
        db.ChangeTracker.Clear();
        var material = Assert.Single(await db.ConstructionLogMaterials.AsNoTracking()
            .Where(item => item.ConstructionLogId == log.Id).ToListAsync());
        Assert.Equal("Vật tư gốc", material.MaterialNameSnapshot);
        Assert.Equal(1, material.QuantityUsed);
    }

    [Fact]
    public async Task TC10_11_SavingEquipmentInLog_DoesNotChangeEquipmentLifecycle()
    {
        await using var db = fixture.CreateDb();
        var (project, _) = await AddProjectAsync(db, "EQUIPMENT-NO-LIFECYCLE");
        var (actor, principal) = await AddActorAsync(db, RoleNames.SiteManager, project);
        var equipment = new Equipment
        {
            EquipmentCode = "EQ-" + Guid.NewGuid().ToString("N")[..8], Name = "Máy thử nghiệm",
            Status = EquipmentStatus.Available
        };
        db.Equipment.Add(equipment);
        await db.SaveChangesAsync();
        var assignment = new EquipmentAssignment
        {
            EquipmentId = equipment.Id, ProjectId = project.Id, AssignedToId = actor.Id
        };
        db.EquipmentAssignments.Add(assignment);
        await db.SaveChangesAsync();
        var model = Draft(project.Id);
        model.Equipments.Add(new ConstructionLogEquipmentInputViewModel
        {
            EquipmentId = equipment.Id, EquipmentAssignmentId = assignment.Id,
            ConditionStatus = "Hỏng dừng ca", DowntimeHours = 2, StopReason = "Mất nguồn"
        });

        var result = await Service(db).SaveDraftAsync(principal, model);
        Assert.True(result.Succeeded, result.Error);
        Assert.Equal(EquipmentStatus.Available,
            (await db.Equipment.SingleAsync(item => item.Id == equipment.Id)).Status);
        Assert.Empty(await db.EquipmentMaintenanceLogs.ToListAsync());
    }

    [Fact]
    public async Task TC10_12_CrossProjectReference_IsRejected()
    {
        await using var db = fixture.CreateDb();
        var (projectA, _) = await AddProjectAsync(db, "REFERENCE-A");
        var (projectB, _) = await AddProjectAsync(db, "REFERENCE-B");
        var (actor, principal) = await AddActorAsync(db, RoleNames.ProjectManager, projectA);
        var foreignTask = new TaskEntity
        {
            ProjectId = projectB.Id, Title = "Task B", PlannedStartDate = DateTime.Today,
            PlannedEndDate = DateTime.Today
        };
        var equipment = new Equipment
        {
            EquipmentCode = "EQ-" + Guid.NewGuid().ToString("N")[..8], Name = "Máy B"
        };
        var material = new Material
        {
            MaterialCode = "M-" + Guid.NewGuid().ToString("N")[..8], Name = "Vật tư B", Unit = "kg"
        };
        db.AddRange(foreignTask, equipment, material);
        await db.SaveChangesAsync();
        var assignment = new EquipmentAssignment
        {
            EquipmentId = equipment.Id, ProjectId = projectB.Id, AssignedToId = actor.Id
        };
        var transaction = new MaterialTransaction
        {
            MaterialId = material.Id, ProjectId = projectB.Id, Quantity = 1,
            QuantityBefore = 0, QuantityAfter = 1,
            Type = MaterialTransactionType.Receipt, PerformedById = actor.Id
        };
        db.AddRange(assignment, transaction);
        await db.SaveChangesAsync();
        var service = Service(db);

        var taskModel = Draft(projectA.Id);
        taskModel.Activities.Add(new ConstructionLogActivityInputViewModel
        {
            TaskId = foreignTask.Id, ActivityDescription = "Task thuộc dự án B"
        });
        Assert.False((await service.SaveDraftAsync(principal, taskModel)).Succeeded);

        var equipmentModel = Draft(projectA.Id);
        equipmentModel.Equipments.Add(new ConstructionLogEquipmentInputViewModel
        {
            EquipmentId = equipment.Id, EquipmentAssignmentId = assignment.Id
        });
        Assert.False((await service.SaveDraftAsync(principal, equipmentModel)).Succeeded);

        var materialModel = Draft(projectA.Id);
        materialModel.Materials.Add(new ConstructionLogMaterialInputViewModel
        {
            MaterialId = material.Id, MaterialTransactionId = transaction.Id,
            MaterialNameSnapshot = material.Name, QuantityUsed = 1, Unit = material.Unit
        });
        Assert.False((await service.SaveDraftAsync(principal, materialModel)).Succeeded);
    }

    [Fact]
    public async Task TC10_13_OptimisticConcurrency_PreventsSilentOverwrite()
    {
        await using var db = fixture.CreateDb();
        var (project, _) = await AddProjectAsync(db, "CONCURRENCY");
        var (_, principal) = await AddActorAsync(db, RoleNames.ProjectManager, project);
        var service = Service(db);
        var create = Draft(project.Id);
        Assert.True((await service.SaveDraftAsync(principal, create)).Succeeded);
        var log = await db.ConstructionLogs.SingleAsync(item => item.ProjectId == project.Id);
        var firstEdit = Draft(project.Id, log.Id, log.RowVersion);
        var staleEdit = Draft(project.Id, log.Id, log.RowVersion);
        firstEdit.WorkPerformed = "Phiên một";
        staleEdit.WorkPerformed = "Phiên hai";
        Assert.True((await service.SaveDraftAsync(principal, firstEdit)).Succeeded);
        Assert.False((await service.SaveDraftAsync(principal, staleEdit)).Succeeded);
        var saved = await db.ConstructionLogs.SingleAsync(item => item.Id == log.Id);
        Assert.Equal("Phiên một", saved.WorkPerformed);
        Assert.Equal(2, saved.RowVersion);
    }

    [Fact]
    public async Task TC10_14_AttachmentSecurity_ValidatesMagicBytesAndCleansOrphanFile()
    {
        await using var db = fixture.CreateDb();
        var (project, _) = await AddProjectAsync(db, "ATTACHMENTS");
        var (_, principal) = await AddActorAsync(db, RoleNames.SiteManager, project);
        var badModel = Draft(project.Id);
        badModel.EvidenceFiles.Add(FormFile("fake.jpg", [0x4D, 0x5A, 0x00]));
        Assert.False((await Service(db).SaveDraftAsync(principal, badModel)).Succeeded);

        await db.Database.ExecuteSqlRawAsync("""
            CREATE TRIGGER "FailTask10History"
            BEFORE INSERT ON "ConstructionLogHistories"
            BEGIN SELECT RAISE(ABORT, 'test persistence failure'); END;
            """);
        var validPng = Draft(project.Id);
        validPng.EvidenceFiles.Add(FormFile("valid.png", [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]));
        try
        {
            await Assert.ThrowsAsync<DbUpdateException>(() =>
                Service(db).SaveDraftAsync(principal, validPng));
            var directory = Path.Combine(fixture.ContentRootPath, "App_Data", "ConstructionLogs");
            Assert.False(Directory.Exists(directory) && Directory.EnumerateFiles(directory).Any());
        }
        finally
        {
            await db.Database.ExecuteSqlRawAsync("DROP TRIGGER IF EXISTS \"FailTask10History\"");
        }
    }

    [Fact]
    public async Task TC10_15_RegressionSuite_PreservesLegacyEquipmentLink()
    {
        await using var db = fixture.CreateDb();
        var (projectA, _) = await AddProjectAsync(db, "LEGACY-A");
        var (projectB, _) = await AddProjectAsync(db, "LEGACY-B");
        var (admin, _) = await AddActorAsync(db, RoleNames.Admin);
        var (_, pm) = await AddActorAsync(db, RoleNames.ProjectManager, projectA);
        var equipment = new Equipment
        {
            EquipmentCode = "EQ-" + Guid.NewGuid().ToString("N")[..8], Name = "Legacy"
        };
        db.Equipment.Add(equipment);
        await db.SaveChangesAsync();
        db.EquipmentAssignments.Add(new EquipmentAssignment
        {
            EquipmentId = equipment.Id, ProjectId = projectB.Id, AssignedToId = admin.Id
        });
        await db.SaveChangesAsync();

        var legacy = new ConstructionLogEditViewModel
        {
            ProjectId = projectB.Id, LogDate = VietnamToday(),
            Weather = "Nắng", WorkPerformed = "Ghi nhận cũ", EquipmentId = equipment.Id
        };
        var legacyService = Service(db);
        Assert.True((await legacyService.SaveAsync(legacy, admin.Id)).Succeeded);
        var saved = await db.ConstructionLogs.SingleAsync(item => item.ProjectId == projectB.Id);
        legacy.Id = saved.Id;
        legacy.EquipmentId = null;
        legacy.WorkPerformed = "Sửa văn bản cũ";
        Assert.True((await legacyService.SaveAsync(legacy, pm.FindFirst(ClaimTypes.NameIdentifier)!.Value)).Succeeded);
        Assert.Equal(equipment.Id, saved.EquipmentId);
        Assert.Equal("Sửa văn bản cũ", saved.WorkPerformed);
    }

    [Fact]
    public async Task LateEntry_UsesExactVietnameseEndOfDayBoundary()
    {
        await using var db = fixture.CreateDb();
        var (project, _) = await AddProjectAsync(db, "CLOCK");
        var (_, principal) = await AddActorAsync(db, RoleNames.SiteManager, project);
        var logDate = new DateTime(2025, 1, 10);
        var boundary = new DateTimeOffset(2025, 1, 12, 0, 0, 0, TimeSpan.FromHours(7)).AddTicks(-1);
        var clock = new TestClock { Now = boundary.AddTicks(-1) };
        var env = new TestEnvironment(fixture.ContentRootPath);
        var service = new ConstructionLogService(db, env, new ConstructionLogAccessService(db),
            new ProjectDocumentService(db, env), clock);

        var model = Draft(project.Id);
        model.LogDate = logDate;
        Assert.True((await service.SaveDraftAsync(principal, model)).Succeeded);
        clock.Now = boundary;
        Assert.True((await service.SaveDraftAsync(principal, model)).Succeeded);
        clock.Now = boundary.AddTicks(1);
        var rejected = await service.SaveDraftAsync(principal, model);
        Assert.False(rejected.Succeeded);
        Assert.Contains("muộn", rejected.Error);
        model.LateReason = "Mất kết nối";
        Assert.True((await service.SaveDraftAsync(principal, model)).Succeeded);
        Assert.Equal(1, await db.ConstructionLogs.CountAsync(item => item.ProjectId == project.Id && item.IsLateEntry));
    }

    [Fact]
    public async Task IndependentEditingSessions_RejectRealDatabaseConcurrencyConflict()
    {
        await using var setup = fixture.CreateDb();
        var (project, _) = await AddProjectAsync(setup, "TWO-SESSIONS");
        var (user, principal) = await AddActorAsync(setup, RoleNames.ProjectManager, project);
        var log = await AddLogAsync(setup, project, user.Id);
        await using var firstDb = fixture.CreateDb();
        await using var secondDb = fixture.CreateDb();
        var firstRead = await firstDb.ConstructionLogs.SingleAsync(item => item.Id == log.Id);
        var secondRead = await secondDb.ConstructionLogs.SingleAsync(item => item.Id == log.Id);
        var first = Draft(project.Id, log.Id, firstRead.RowVersion);
        var second = Draft(project.Id, log.Id, secondRead.RowVersion);
        first.WorkPerformed = "Phiên thứ nhất";
        second.WorkPerformed = "Phiên thứ hai";
        Assert.True((await Service(firstDb).SaveDraftAsync(principal, first)).Succeeded);
        var conflict = await Service(secondDb).SaveDraftAsync(principal, second);
        Assert.False(conflict.Succeeded);
        Assert.Contains("vừa được", conflict.Error);
        await using var verify = fixture.CreateDb();
        var saved = await verify.ConstructionLogs.SingleAsync(item => item.Id == log.Id);
        Assert.Equal("Phiên thứ nhất", saved.WorkPerformed);
        Assert.Equal(2, saved.RowVersion);
        Assert.Equal(1, await verify.ConstructionLogHistories.CountAsync(item => item.ConstructionLogId == log.Id));
    }

    [Fact]
    public async Task Dropdowns_RejectForgedValuesAndPreserveExistingLegacyValues()
    {
        await using var db = fixture.CreateDb();
        var (project, _) = await AddProjectAsync(db, "DROPDOWNS");
        var (user, principal) = await AddActorAsync(db, RoleNames.SiteManager, project);
        var service = Service(db);
        var invalid = Draft(project.Id);
        invalid.ShiftName = "Không hợp lệ";
        Assert.False((await service.SaveDraftAsync(principal, invalid)).Succeeded);
        invalid.ShiftName = "Ca ngày";
        invalid.WeatherCondition = "Không hợp lệ";
        Assert.False((await service.SaveDraftAsync(principal, invalid)).Succeeded);
        invalid.WeatherCondition = null;
        invalid.Activities.Add(new() { ActivityDescription = "Việc", ExecutionStatus = "Invalid" });
        Assert.False((await service.SaveDraftAsync(principal, invalid)).Succeeded);
        invalid.Activities.Clear();
        invalid.Materials.Add(new() { MaterialNameSnapshot = "Vật tư", Unit = "kg", QuantityUsed = 1, UsageType = "Invalid" });
        Assert.False((await service.SaveDraftAsync(principal, invalid)).Succeeded);

        var legacy = await AddLogAsync(db, project, user.Id);
        legacy.ShiftName = "Ca cũ";
        await db.SaveChangesAsync();
        var edit = Draft(project.Id, legacy.Id, legacy.RowVersion);
        edit.ShiftName = "Ca cũ";
        Assert.True((await service.SaveDraftAsync(principal, edit)).Succeeded);
    }

    [Fact]
    public async Task DayShiftFilter_IncludesLegacyEmptyShift()
    {
        await using var db = fixture.CreateDb();
        var (project, _) = await AddProjectAsync(db, "LEGACY-SHIFT");
        var (user, principal) = await AddActorAsync(db, RoleNames.SiteManager, project);
        var log = await AddLogAsync(db, project, user.Id);
        log.ShiftName = "";
        await db.SaveChangesAsync();
        var page = await Service(db).GetPagedLogsAsync(principal,
            new ConstructionLogFilterViewModel { ProjectId = project.Id, ShiftName = "Ca ngày" });
        Assert.Contains(page.Logs, item => item.Id == log.Id);
    }

    [Fact]
    public async Task WorkforceSnapshot_UsesMasterNameAndSurvivesRename()
    {
        await using var db = fixture.CreateDb();
        var (project, _) = await AddProjectAsync(db, "SNAPSHOT");
        var (user, principal) = await AddActorAsync(db, RoleNames.SiteManager, project);
        var employee = new Employee { EmployeeCode = "EMP-" + Guid.NewGuid().ToString("N")[..8], UserId = user.Id };
        db.Employees.Add(employee);
        await db.SaveChangesAsync();
        (await db.ProjectMembers.SingleAsync(item => item.UserId == user.Id && item.ProjectId == project.Id)).EmployeeId = employee.Id;
        await db.SaveChangesAsync();
        var model = Draft(project.Id);
        model.Workforces.Add(new() { EmployeeId = employee.Id, RoleOrTrade = "Giám sát", EmployeeNameSnapshot = "Giả mạo" });
        Assert.True((await Service(db).SaveDraftAsync(principal, model)).Succeeded);
        var log = await db.ConstructionLogs.Include(item => item.Workforces).SingleAsync(item => item.ProjectId == project.Id);
        var originalName = user.FullName;
        Assert.Equal(originalName, Assert.Single(log.Workforces).EmployeeNameSnapshot);
        user.FullName = "Tên mới";
        await db.SaveChangesAsync();
        var edit = Draft(project.Id, log.Id, log.RowVersion);
        edit.Workforces.Add(new() { EmployeeId = employee.Id, RoleOrTrade = "Giám sát" });
        Assert.True((await Service(db).SaveDraftAsync(principal, edit)).Succeeded);
        await using var verify = fixture.CreateDb();
        Assert.Equal(originalName, await verify.ConstructionLogWorkforces
            .Where(item => item.ConstructionLogId == log.Id).Select(item => item.EmployeeNameSnapshot).SingleAsync());
    }

    [Fact]
    public async Task UnlinkEvidence_KeepsPhysicalFileAndRecordsAudit()
    {
        await using var db = fixture.CreateDb();
        var (project, _) = await AddProjectAsync(db, "UNLINK");
        var (user, principal) = await AddActorAsync(db, RoleNames.SiteManager, project);
        var create = Draft(project.Id);
        create.EvidenceFiles.Add(FormFile("evidence.png", [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]));
        var service = Service(db);
        Assert.True((await service.SaveDraftAsync(principal, create)).Succeeded);
        var log = await db.ConstructionLogs.Include(item => item.Attachments).SingleAsync(item => item.CreatedById == user.Id);
        var attachment = Assert.Single(log.Attachments);
        var path = Path.Combine(fixture.ContentRootPath, "App_Data", "ConstructionLogs", attachment.StorageName);
        try
        {
            Assert.True(File.Exists(path));
            var edit = Draft(project.Id, log.Id, log.RowVersion);
            edit.RemovedAttachmentIds.Add(attachment.Id);
            Assert.True((await service.SaveDraftAsync(principal, edit)).Succeeded);
            Assert.True(File.Exists(path));
            Assert.False(await db.ConstructionLogAttachments.AnyAsync(item => item.Id == attachment.Id));
            var audit = await db.ConstructionLogHistories.SingleAsync(item => item.ConstructionLogId == log.Id && item.Action == "AttachmentUnlinked");
            Assert.Contains(attachment.StorageName, audit.SnapshotJson);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task ProjectDocumentLinks_EnforceBothScopesAndFollowCurrentVersion()
    {
        await using var db = fixture.CreateDb();
        var (project, _) = await AddProjectAsync(db, "DOCS", "Chủ đầu tư A");
        var (otherProject, _) = await AddProjectAsync(db, "DOCS-OTHER");
        var (user, principal) = await AddActorAsync(db, RoleNames.ProjectManager, project);
        db.ProjectMembers.Add(new ProjectMember { ProjectId = otherProject.Id, UserId = user.Id, IsActive = true });
        var (client, clientPrincipal) = await AddActorAsync(db, RoleNames.Admin, project,
            RoleNames.ClientRepresentative, "Chủ đầu tư A");
        var directory = Path.Combine(fixture.ContentRootPath, "App_Data", "Documents");
        Directory.CreateDirectory(directory);
        var firstPath = Path.Combine(directory, "first.pdf");
        var secondPath = Path.Combine(directory, "second.pdf");
        await File.WriteAllTextAsync(firstPath, "%PDF-first");
        await File.WriteAllTextAsync(secondPath, "%PDF-second");

        ProjectDocument Document(int projectId, string name) => new()
        {
            ProjectId = projectId, Title = name, DocumentCode = name, Category = "Other",
            FileName = "first.pdf", StoredFileName = "first.pdf", ContentType = "application/pdf",
            UploadedById = user.Id, CreatedByUserId = user.Id,
            ApprovalStatus = DocumentApprovalStatus.Draft,
            Versions =
            [
                new DocumentVersion
                {
                    VersionNumber = 1, IsCurrent = true, OriginalFileName = "first.pdf",
                    StoredFileName = "first.pdf", RelativeStoragePath = "Documents/first.pdf",
                    FileExtension = ".pdf", ContentType = "application/pdf", FileSize = 10,
                    UploadedById = user.Id, CreatedByUserId = user.Id,
                    ApprovalStatus = DocumentApprovalStatus.Draft
                }
            ]
        };
        var document = Document(project.Id, "DOC-A");
        var wrongProject = Document(otherProject.Id, "DOC-B");
        db.ProjectDocuments.AddRange(document, wrongProject);
        await db.SaveChangesAsync();

        var service = Service(db);
        var invalid = Draft(project.Id);
        invalid.ProjectDocumentIds.Add(wrongProject.Id);
        Assert.False((await service.SaveDraftAsync(principal, invalid)).Succeeded);
        invalid.ProjectDocumentIds.Clear();
        invalid.ProjectDocumentIds.Add(document.Id);
        var result = await service.SaveDraftAsync(principal, invalid);
        Assert.True(result.Succeeded, result.Error);
        var log = await db.ConstructionLogs.Include(item => item.Attachments).SingleAsync(item => item.ProjectId == project.Id);
        var attachmentId = Assert.Single(log.Attachments).Id;
        var first = await service.GetAttachmentFileAsync(principal, log.Id, attachmentId, download: true);
        Assert.Equal(firstPath, first?.Path);

        log.Status = ConstructionLogStatus.Submitted;
        await db.SaveChangesAsync();
        var restricted = (await service.GetLogDetailsAsync(clientPrincipal, log.Id))!;
        Assert.Empty(restricted.Attachments);
        var documentQuery = new DefaultHttpContext();
        documentQuery.Request.QueryString = new QueryString("?evidenceType=document");
        Assert.True(ConstructionLogDetailsTables.TryCreate(restricted, documentQuery.Request.Query, out var restrictedTables));
        Assert.Empty(restrictedTables.Evidence.Items);
        Assert.Null(await service.GetAttachmentFileAsync(clientPrincipal, log.Id, attachmentId, download: true));
        var hiddenPage = await service.GetPagedLogsAsync(clientPrincipal, new ConstructionLogFilterViewModel { ProjectId = project.Id });
        Assert.Empty(Assert.Single(hiddenPage.Logs).Attachments);
        document.ApprovalStatus = DocumentApprovalStatus.Approved;
        var oldVersion = Assert.Single(document.Versions);
        oldVersion.IsCurrent = false;
        await db.SaveChangesAsync();
        document.Versions.Add(new DocumentVersion
        {
            VersionNumber = 2, IsCurrent = true, OriginalFileName = "second.pdf",
            StoredFileName = "second.pdf", RelativeStoragePath = "Documents/second.pdf",
            FileExtension = ".pdf", ContentType = "application/pdf", FileSize = 11,
            UploadedById = user.Id, CreatedByUserId = user.Id,
            ApprovalStatus = DocumentApprovalStatus.Approved
        });
        await db.SaveChangesAsync();
        Assert.Single((await service.GetLogDetailsAsync(clientPrincipal, log.Id))!.Attachments);
        var current = await service.GetAttachmentFileAsync(clientPrincipal, log.Id, attachmentId, download: true);
        Assert.Equal(secondPath, current?.Path);
        Assert.True(await db.DocumentAuditLogs.AnyAsync(item => item.DocumentId == document.Id &&
            item.PerformedById == client.Id && item.Action == "Downloaded" && item.VersionNumber == 2));
        document.ProjectId = otherProject.Id;
        await db.SaveChangesAsync();
        Assert.Empty((await service.GetLogDetailsAsync(clientPrincipal, log.Id))!.Attachments);
        Assert.Null(await service.GetAttachmentFileAsync(clientPrincipal, log.Id, attachmentId, download: true));
    }

    private sealed class TestClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; }
        public override DateTimeOffset GetUtcNow() => Now.ToUniversalTime();
    }

    private ConstructionLogService Service(ApplicationDbContext db) =>
        new(db, new TestEnvironment(fixture.ContentRootPath));

    private static ConstructionLogEditViewModel Draft(int projectId, int id = 0, int rowVersion = 1) => new()
    {
        Id = id,
        RowVersion = rowVersion,
        ProjectId = projectId,
        LogDate = VietnamToday(),
        Weather = "Nắng",
        WorkPerformed = "Công việc cũ"
    };

    private static DateTime VietnamToday() =>
        DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).Date;

    private static FormFile FormFile(string name, byte[] bytes)
    {
        var stream = new MemoryStream(bytes);
        return new FormFile(stream, 0, bytes.Length, "EvidenceFiles", name);
    }

    private static async Task<(Project Project, int MemberId)> AddProjectAsync(
        ApplicationDbContext db, string prefix, string clientName = "Chủ đầu tư")
    {
        var project = new Project
        {
            ProjectCode = $"{prefix}-{Guid.NewGuid():N}"[..30],
            Name = $"{prefix} project",
            ClientName = clientName,
            Status = ProjectStatus.InProgress,
            StartDate = DateTime.Today,
            ExpectedEndDate = DateTime.Today.AddYears(1)
        };
        db.Projects.Add(project);
        await db.SaveChangesAsync();
        return (project, project.Id);
    }

    private static async Task<(ApplicationUser User, ClaimsPrincipal Principal)> AddActorAsync(
        ApplicationDbContext db, string primaryRole, Project? project = null,
        string? extraRole = null, string organization = "Chủ đầu tư")
    {
        var id = $"{primaryRole}-{Guid.NewGuid():N}";
        var user = new ApplicationUser
        {
            Id = id, UserName = id, Email = $"{Guid.NewGuid():N}@example.test",
            FullName = id, IsActive = true, OrganizationName = organization
        };
        db.Users.Add(user);
        var roles = extraRole is null ? [primaryRole] : new[] { primaryRole, extraRole };
        foreach (var roleName in roles)
        {
            var role = await db.Roles.SingleAsync(item => item.Name == roleName);
            db.UserRoles.Add(new IdentityUserRole<string> { UserId = id, RoleId = role.Id });
        }
        if (project is not null)
            db.ProjectMembers.Add(new ProjectMember { ProjectId = project.Id, UserId = id, IsActive = true });
        await db.SaveChangesAsync();
        var identity = new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, id), new Claim(ClaimTypes.Name, id)], "Task10Tests");
        return (user, new ClaimsPrincipal(identity));
    }

    private static async Task<ConstructionLog> AddLogAsync(
        ApplicationDbContext db, Project project, string createdBy,
        ConstructionLogStatus status = ConstructionLogStatus.Draft)
    {
        var log = new ConstructionLog
        {
            ProjectId = project.Id, CreatedById = createdBy,
            LogDate = VietnamToday(), Weather = "Nắng", WorkPerformed = "Công việc cũ",
            Status = status, RowVersion = 1
        };
        db.ConstructionLogs.Add(log);
        await db.SaveChangesAsync();
        return log;
    }

    public sealed class Task10DatabaseFixture : IAsyncLifetime
    {
        private readonly string connectionString = $"Data Source=task10-{Guid.NewGuid():N};Mode=Memory;Cache=Shared";
        private SqliteConnection keeper = null!;
        private readonly string contentRootPath = Path.Combine(Path.GetTempPath(), $"task10-{Guid.NewGuid():N}");

        public string ContentRootPath => contentRootPath;

        public async Task InitializeAsync()
        {
            Directory.CreateDirectory(contentRootPath);
            keeper = new SqliteConnection(connectionString);
            await keeper.OpenAsync();
            await using var db = CreateDb();
            await db.Database.MigrateAsync();
            foreach (var roleName in RoleNames.All)
                db.Roles.Add(new IdentityRole
                {
                    Id = roleName, Name = roleName, NormalizedName = roleName.ToUpperInvariant()
                });
            await db.SaveChangesAsync();
        }

        public async Task DisposeAsync()
        {
            await keeper.DisposeAsync();
            if (Directory.Exists(contentRootPath))
                Directory.Delete(contentRootPath, recursive: true);
        }

        public ApplicationDbContext CreateDb() =>
            new(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connectionString).Options);
    }

    private sealed class TestEnvironment(string contentRoot) : IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = "ConstructionLogTests";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string WebRootPath { get; set; } = Path.GetTempPath();
        public string EnvironmentName { get; set; } = "Development";
        public string ContentRootPath { get; set; } = contentRoot;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
