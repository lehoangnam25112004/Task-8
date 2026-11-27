using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.Services;
using ConstructionProjectManagement.ViewModels;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Task = System.Threading.Tasks.Task;
using WorkTask = ConstructionProjectManagement.Models.Task;

namespace ConstructionProjectManagement.Tests;

public sealed class Task08MaterialTests : IAsyncLifetime
{
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private ApplicationDbContext db = null!;
    private MaterialService service = null!;
    private readonly Dictionary<string, string> users = [];
    private int project;
    private int outside;
    private int material;
    private int secondMaterial;
    private string Admin => users["Admin"];

    public async Task InitializeAsync()
    {
        await connection.OpenAsync();
        db = new(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options);
        await db.Database.MigrateAsync();
        service = new(db);
        foreach (var name in RoleNames.All)
        {
            var role = new IdentityRole(name) { NormalizedName = name.ToUpperInvariant() };
            var user = new ApplicationUser { UserName = name, FullName = name, IsActive = true };
            db.AddRange(role, user);
            db.UserRoles.Add(new IdentityUserRole<string> { UserId = user.Id, RoleId = role.Id });
            users[name] = user.Id;
        }
        var maker = new ApplicationUser { UserName = "maker", FullName = "Người lập", IsActive = true };
        db.Users.Add(maker);
        await db.SaveChangesAsync();
        users["maker"] = maker.Id;
        var makerRole = await db.Roles.SingleAsync(role => role.Name == "Site Manager");
        db.UserRoles.Add(new IdentityUserRole<string> { UserId = maker.Id, RoleId = makerRole.Id });
        var own = new Project { ProjectCode = "MAT-A", Name = "Dự án A", Status = ProjectStatus.InProgress,
            ProjectManagerId = users["Project Manager"] };
        var other = new Project { ProjectCode = "MAT-B", Name = "Dự án ngoài phạm vi", Status = ProjectStatus.InProgress };
        db.Projects.AddRange(own, other);
        await db.SaveChangesAsync();
        project = own.Id;
        outside = other.Id;
        foreach (var id in users.Values)
            db.ProjectMembers.Add(new ProjectMember { ProjectId = project, UserId = id });
        await db.SaveChangesAsync();
        await NewMaterial("M-1", "Cát đá", 10);
        await NewMaterial("M-2", "Xi măng", 2);
        material = (await db.Materials.SingleAsync(item => item.MaterialCode == "M-1")).Id;
        secondMaterial = (await db.Materials.SingleAsync(item => item.MaterialCode == "M-2")).Id;
    }

    public async Task DisposeAsync()
    {
        await db.DisposeAsync();
        await connection.DisposeAsync();
    }

    [Fact]
    public async Task HistoryActorNames_AreResolvedOnlyForVisibleAuditLogs()
    {
        db.MaterialAuditLogs.AddRange(
            new MaterialAuditLog { EntityType = "MaterialRequest", EntityId = 1, ProjectId = project,
                Action = "CreateRequest", PerformedByUserId = users["maker"], Detail = "{}" },
            new MaterialAuditLog { EntityType = "MaterialRequest", EntityId = 2, ProjectId = outside,
                Action = "CreateRequest", PerformedByUserId = users["Supervising Engineer"], Detail = "{}" });
        await db.SaveChangesAsync();

        var history = await service.GetHistoryAsync(users["Site Manager"]);

        Assert.Equal("Người lập", history.AuditActorNames[users["maker"]]);
        Assert.DoesNotContain(history.AuditLogs, log => log.ProjectId == outside);
        Assert.DoesNotContain(users["Supervising Engineer"], history.AuditActorNames.Keys);
    }

    [Fact]
    public void AuditPresentation_PreservesLegacyValuesAndFormatsJson()
    {
        Assert.Equal("tài khoản", MaterialAuditPresentation.ActorName(" ", "tài khoản", "email", "id"));
        Assert.Equal("email", MaterialAuditPresentation.ActorName(null, null, "email", "id"));
        Assert.Equal("id", MaterialAuditPresentation.ActorName(null, null, null, "id"));
        Assert.Equal("Thao tác cũ", MaterialAuditPresentation.ActionLabel("Thao tác cũ"));
        Assert.Equal("Loại cũ", MaterialAuditPresentation.EntityLabel("Loại cũ"));
        var formatted = MaterialAuditPresentation.FormatDetail("{\"OldValue\":null,\"NewValue\":\"Xi măng\"}", out var valid);
        Assert.True(valid);
        Assert.Contains("\n", formatted);
        Assert.Contains("Xi măng", formatted);
        const string legacy = "Dữ liệu cũ <không phải JSON>";
        Assert.Equal(legacy, MaterialAuditPresentation.FormatDetail(legacy, out valid));
        Assert.False(valid);
    }

    [Fact]
    public void AuditSummaries_DescribeRecordedChangesAndHandleUnknownData()
    {
        Assert.Equal("Tồn kho: 0 → 12.125. Nhập: 12.125.",
            MaterialAuditPresentation.Summarize("OpeningReceipt", """{"OldValue":{"Stock":0},"NewValue":{"Stock":12.125}}"""));
        Assert.Equal("Trạng thái: Chờ duyệt → Bị từ chối. Lý do: Sai số lượng.",
            MaterialAuditPresentation.Summarize("RejectRequest", """{"OldValue":{"Status":0},"NewValue":{"Status":2,"RejectionReason":"Sai số lượng"}}"""));
        Assert.Equal("Trạng thái: Đã duyệt → Đã xuất. Vật tư đã xuất: #3: 1.25, #4: 2 và 1 dòng khác. Người nhận: Tổ A. Ghi chú: Đã bàn giao.",
            MaterialAuditPresentation.Summarize("IssueRequest", """{"OldValue":{"Status":1},"NewValue":{"Status":3,"Lines":[{"MaterialId":3,"QuantityIssued":1.25},{"MaterialId":4,"QuantityIssued":2},{"MaterialId":5,"QuantityIssued":3}],"ReceiverName":"Tổ A","HandoverNote":"Đã bàn giao"}}"""));
        Assert.Equal("Vật tư yêu cầu: #7: 0.125. Ghi chú: Gấp.",
            MaterialAuditPresentation.Summarize("CreateRequest", """{"OldValue":null,"NewValue":{"Items":[{"MaterialId":7,"QuantityRequested":0.125}],"Notes":"Gấp"}}"""));
        Assert.Equal("Trạng thái: Đang hoạt động → Ngừng hoạt động.",
            MaterialAuditPresentation.Summarize("ToggleMaterialActive", """{"OldValue":{"IsActive":true},"NewValue":{"IsActive":false}}"""));
        Assert.Equal("Tên: Cát → Đá.",
            MaterialAuditPresentation.Summarize("UpdateMaterial", """{"OldValue":{"Name":"Cát"},"NewValue":{"Name":"Đá"}}"""));
        Assert.Equal("Không có thông tin tóm tắt; xem nội dung gốc.",
            MaterialAuditPresentation.Summarize("ApproveRequest", """{"OldValue":{"Status":0},"NewValue":{"Status":99}}"""));
        Assert.Equal("Không có thông tin tóm tắt; xem nội dung gốc.",
            MaterialAuditPresentation.Summarize("IssueRequest", """{"NewValue":[1,2]}"""));
        Assert.Equal("Vật tư đã xuất: #3: 1; 1 dòng không đủ dữ liệu.",
            MaterialAuditPresentation.Summarize("IssueRequest", """{"NewValue":{"Lines":[{"MaterialId":3,"QuantityIssued":1},{"MaterialId":4}]}}"""));
        Assert.Equal("Nội dung cũ không phải JSON; xem nội dung gốc.",
            MaterialAuditPresentation.Summarize("IssueRequest", "dữ liệu cũ"));
    }

    [Theory]
    [InlineData("Admin", true, true, true, true, true)]
    [InlineData("Project Director", true, true, true, true, true)]
    [InlineData("Project Manager", false, true, true, false, true)]
    [InlineData("Site Manager", false, true, false, false, true)]
    [InlineData("Supervising Engineer", false, true, false, false, false)]
    [InlineData("Worker", false, false, false, false, false)]
    [InlineData("Materials Staff", true, true, true, true, true)]
    [InlineData("Client Representative", false, false, false, false, false)]
    public async Task EightRoles_ServiceReadsAndWritesRespectMatrix(string role, bool catalog,
        bool creates, bool reviews, bool issues, bool history)
    {
        var actor = users[role];
        if (role == "Client Representative")
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.GetIndexAsync(actor));
        else
        {
            var index = await service.GetIndexAsync(actor);
            Assert.Equal(catalog, index.CanManageCatalog);
            Assert.Equal(creates, index.CanCreateRequests);
            Assert.Equal(history, index.CanReadHistory);
            Assert.Equal(role != "Worker", index.CanSeeStock);
            if (role == "Worker") Assert.All(index.Materials, item => Assert.Null(item.CurrentStock));
        }
        var save = new MaterialEditViewModel { MaterialCode = "ROLE", Name = "Vật tư quyền", Unit = "kg" };
        if (catalog) Assert.True((await service.SaveMaterialAsync(save, actor)).Succeeded);
        else await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.SaveMaterialAsync(save, actor));
        if (creates) Assert.True((await service.CreateRequestAsync(Input(), actor)).Succeeded);
        else await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.CreateRequestAsync(Input(), actor));
        var request = await NewRequest();
        if (reviews)
            Assert.True((await service.SetRequestStatusAsync(request.Id, MaterialRequestStatus.Approved, actor, request.ConcurrencyStamp)).Succeeded);
        else
        {
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                service.SetRequestStatusAsync(request.Id, MaterialRequestStatus.Approved, actor, request.ConcurrencyStamp));
            Assert.True((await service.SetRequestStatusAsync(request.Id, MaterialRequestStatus.Approved, Admin, request.ConcurrencyStamp)).Succeeded);
        }
        var approved = await FreshRequest(request.Id);
        var issue = new MaterialIssueViewModel { ConcurrencyStamp = approved.ConcurrencyStamp };
        if (issues) Assert.True((await service.IssueRequestAsync(request.Id, actor, issue)).Succeeded);
        else await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.IssueRequestAsync(request.Id, actor, issue));
        if (history) Assert.NotEmpty((await service.GetHistoryAsync(actor)).AuditLogs);
        else await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.GetHistoryAsync(actor));
    }

    [Theory]
    [InlineData("Project Manager")]
    [InlineData("Site Manager")]
    [InlineData("Supervising Engineer")]
    [InlineData("Materials Staff")]
    public async Task Scope_OutsideProjectAndInactiveMembershipCannotReadOrWrite(string role)
    {
        var actor = users[role];
        var model = Input(); model.ProjectId = outside;
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.CreateRequestAsync(model, actor));
        Assert.True((await service.CreateRequestAsync(model, Admin)).Succeeded);
        var request = await db.MaterialRequests.AsNoTracking().SingleAsync();
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.GetRequestAsync(request.Id, actor));
        Assert.Empty((await service.GetIndexAsync(actor)).Requests);
        Assert.DoesNotContain((await service.GetOptionsAsync(actor)).Projects, item => item.Id == outside);
        var membership = await db.ProjectMembers.SingleAsync(item => item.ProjectId == project && item.UserId == actor);
        membership.IsActive = false;
        if (role == "Project Manager") (await db.Projects.SingleAsync(item => item.Id == project)).ProjectManagerId = null;
        await db.SaveChangesAsync();
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.CreateRequestAsync(Input(), actor));
        if (role == "Materials Staff")
            Assert.True((await service.GetIndexAsync(actor)).CanManageCatalog);
        else await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.GetIndexAsync(actor));
    }

    [Theory]
    [InlineData("Admin")]
    [InlineData("Project Director")]
    [InlineData("Project Manager")]
    [InlineData("Materials Staff")]
    public async Task SelfApproval_IsDeniedForEveryReviewerIncludingGlobalRoles(string role)
    {
        var actor = users[role];
        Assert.True((await service.CreateRequestAsync(Input(), actor)).Succeeded);
        var request = await db.MaterialRequests.AsNoTracking().SingleAsync();
        var result = await service.SetRequestStatusAsync(request.Id, MaterialRequestStatus.Approved, actor, request.ConcurrencyStamp);
        Assert.False(result.Succeeded);
        Assert.Contains("tự duyệt", result.Error);
        Assert.Equal(MaterialRequestStatus.Pending, (await FreshRequest(request.Id)).Status);
        Assert.Empty(await db.MaterialAuditLogs.Where(item => item.Action == "ApproveRequest").ToListAsync());
    }

    [Fact]
    public async Task ManagerMembershipIsNotApproval_AndMultipleRolesAreUnionedWithoutEscapingScope()
    {
        db.ProjectMembers.Add(new ProjectMember { ProjectId = outside, UserId = users["Project Manager"] });
        await db.SaveChangesAsync();
        var model = Input(); model.ProjectId = outside;
        Assert.True((await service.CreateRequestAsync(model, Admin)).Succeeded);
        var request = await db.MaterialRequests.AsNoTracking().SingleAsync();
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.SetRequestStatusAsync(request.Id,
            MaterialRequestStatus.Approved, users["Project Manager"], request.ConcurrencyStamp));
        var worker = users["Worker"];
        var staffRole = await db.Roles.SingleAsync(item => item.Name == "Materials Staff");
        db.UserRoles.Add(new IdentityUserRole<string> { UserId = worker, RoleId = staffRole.Id });
        await db.SaveChangesAsync();
        Assert.True((await service.GetIndexAsync(worker)).CanManageCatalog);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.GetRequestAsync(request.Id, worker));
        var own = await NewRequest();
        Assert.True((await service.SetRequestStatusAsync(own.Id, MaterialRequestStatus.Approved, worker, own.ConcurrencyStamp)).Succeeded);
    }

    [Fact]
    public async Task InactiveOrMissingActorAndRevokedRoleAreDeniedWithoutWrites()
    {
        var actor = users["Materials Staff"];
        var count = await db.MaterialAuditLogs.CountAsync();
        (await db.Users.SingleAsync(item => item.Id == actor)).IsActive = false;
        await db.SaveChangesAsync();
        foreach (var id in new[] { actor, "missing" })
        {
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.GetIndexAsync(id));
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.CreateRequestAsync(Input(), id));
        }
        (await db.Users.SingleAsync(item => item.Id == actor)).IsActive = true;
        db.UserRoles.RemoveRange(await db.UserRoles.Where(item => item.UserId == actor).ToListAsync());
        await db.SaveChangesAsync();
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.GetIndexAsync(actor));
        Assert.Equal(count, await db.MaterialAuditLogs.CountAsync());
        Assert.Empty(await db.MaterialRequests.ToListAsync());
    }

    [Theory]
    [InlineData("Completed")]
    [InlineData("Cancelled")]
    [InlineData("Archived")]
    public async Task ClosedProjects_BlockCreateEditReviewAndIssueEvenForAdmin(string state)
    {
        var pending = await NewRequest();
        var issuedCandidate = await NewRequest();
        Assert.True((await service.SetRequestStatusAsync(issuedCandidate.Id, MaterialRequestStatus.Approved,
            Admin, issuedCandidate.ConcurrencyStamp)).Succeeded);
        var approved = await FreshRequest(issuedCandidate.Id);
        var p = await db.Projects.SingleAsync(item => item.Id == project);
        p.IsArchived = state == "Archived";
        p.Status = state == "Archived" ? ProjectStatus.InProgress : Enum.Parse<ProjectStatus>(state);
        await db.SaveChangesAsync();
        var before = await db.MaterialAuditLogs.CountAsync();
        Assert.False((await service.CreateRequestAsync(Input(), Admin)).Succeeded);
        var edit = Input(); edit.Id = pending.Id; edit.ConcurrencyStamp = pending.ConcurrencyStamp;
        Assert.False((await service.UpdateRequestAsync(edit, Admin)).Succeeded);
        Assert.False((await service.SetRequestStatusAsync(pending.Id, MaterialRequestStatus.Approved, Admin, pending.ConcurrencyStamp)).Succeeded);
        Assert.False((await service.SetRequestStatusAsync(pending.Id, MaterialRequestStatus.Rejected, Admin, pending.ConcurrencyStamp, "Đóng")).Succeeded);
        Assert.False((await service.IssueRequestAsync(approved.Id, Admin, new() { ConcurrencyStamp = approved.ConcurrencyStamp })).Succeeded);
        Assert.Equal(before, await db.MaterialAuditLogs.CountAsync());
        Assert.Equal(10, (await db.Materials.AsNoTracking().SingleAsync(item => item.Id == material)).CurrentStock);
        Assert.DoesNotContain((await service.GetOptionsAsync(Admin)).Projects, item => item.Id == project);
    }

    [Fact]
    public async Task Catalog_NormalizesUnicode_RejectsDuplicatesAndDirectStockEdits_AndLogsToggles()
    {
        var duplicateCode = await service.SaveMaterialAsync(new()
            { MaterialCode = " m-1 ", Name = "Tên khác", Unit = "kg" }, Admin);
        Assert.False(duplicateCode.Succeeded);
        var duplicateName = await service.SaveMaterialAsync(new()
            { MaterialCode = "NEW", Name = "  " + "CÁT ĐÁ".Normalize(System.Text.NormalizationForm.FormD) + "  ", Unit = "kg" }, Admin);
        Assert.False(duplicateName.Succeeded);
        Assert.True((await service.SaveMaterialAsync(new()
            { MaterialCode = " vn-3 ", Name = "  Thép Việt  ", Unit = " cây " }, Admin)).Succeeded);
        var created = await db.Materials.AsNoTracking().SingleAsync(item => item.MaterialCode == "VN-3");
        Assert.Equal("Thép Việt", created.Name);
        Assert.Equal("THÉP VIỆT", created.NormalizedName);
        var edit = (await service.GetMaterialAsync(material, Admin))!;
        edit.CurrentStock = 100;
        Assert.False((await service.SaveMaterialAsync(edit, Admin)).Succeeded);
        Assert.Equal(10, (await db.Materials.AsNoTracking().SingleAsync(item => item.Id == material)).CurrentStock);
        edit = (await service.GetMaterialAsync(material, Admin))!;
        edit.IsActive = false;
        Assert.True((await service.SaveMaterialAsync(edit, Admin)).Succeeded);
        Assert.True(await db.MaterialAuditLogs.AnyAsync(item => item.Action == "ToggleMaterialActive"));
        Assert.False((await service.CreateRequestAsync(Input(), users["maker"])).Succeeded);
        edit.IsActive = true;
        Assert.False((await service.SaveMaterialAsync(edit, Admin)).Succeeded);
    }

    [Fact]
    public async Task OpeningStock_RequiresWritableProjectAndCreatesReceiptAndAuditAtomically()
    {
        var model = new MaterialEditViewModel { MaterialCode = "OPEN", Name = "Tồn đầu", Unit = "kg", CurrentStock = 2.125m };
        Assert.False((await service.SaveMaterialAsync(model, Admin)).Succeeded);
        model.OpeningProjectId = outside;
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.SaveMaterialAsync(model, users["Materials Staff"]));
        model.OpeningProjectId = project;
        Assert.True((await service.SaveMaterialAsync(model, users["Materials Staff"])).Succeeded);
        var receipt = await db.MaterialTransactions.AsNoTracking().Include(item => item.Material)
            .SingleAsync(item => item.Material.MaterialCode == "OPEN");
        Assert.Equal(0m, receipt.QuantityBefore);
        Assert.Equal(2.125m, receipt.QuantityAfter);
        Assert.Equal(2.125m, receipt.Quantity);
        Assert.Equal(project, receipt.ProjectId);
        Assert.True(await db.MaterialAuditLogs.AnyAsync(item => item.Action == "OpeningReceipt" && item.ProjectId == project));
    }

    [Theory]
    [InlineData("empty")]
    [InlineData("zero")]
    [InlineData("negative")]
    [InlineData("precision")]
    [InlineData("duplicate")]
    [InlineData("missing")]
    [InlineData("other-task")]
    public async Task InvalidLinesAndCrossProjectTask_DoNotCreatePartialRequests(string kind)
    {
        var model = Input();
        switch (kind)
        {
            case "empty": model.Items.Clear(); break;
            case "zero": model.Items[0].QuantityRequested = 0; break;
            case "negative": model.Items[0].QuantityRequested = -1; break;
            case "precision": model.Items[0].QuantityRequested = 0.0001m; break;
            case "duplicate": model.Items.Add(new() { MaterialId = material, QuantityRequested = 1 }); break;
            case "missing": model.Items[0].MaterialId = int.MaxValue; break;
            case "other-task":
                var task = new WorkTask { ProjectId = outside, Title = "Ngoài dự án", PlannedEndDate = DateTime.Today.AddDays(1) };
                db.Tasks.Add(task); await db.SaveChangesAsync(); model.TaskId = task.Id; break;
        }
        var count = await db.MaterialAuditLogs.CountAsync();
        Assert.False((await service.CreateRequestAsync(model, users["maker"])).Succeeded);
        Assert.Empty(await db.MaterialRequests.ToListAsync());
        Assert.Equal(count, await db.MaterialAuditLogs.CountAsync());
    }

    [Fact]
    public async Task PendingEdit_PreservesProjectAndCreator_RequiresOwnershipAndFreshStamp()
    {
        var request = await NewRequest();
        var model = Input(); model.Id = request.Id; model.ConcurrencyStamp = request.ConcurrencyStamp;
        model.Notes = "Đã sửa"; model.Items.Add(new() { MaterialId = secondMaterial, QuantityRequested = 1 });
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.UpdateRequestAsync(model, users["Site Manager"]));
        model.ProjectId = outside;
        Assert.False((await service.UpdateRequestAsync(model, Admin)).Succeeded);
        model.ProjectId = project;
        Assert.True((await service.UpdateRequestAsync(model, users["maker"])).Succeeded);
        var saved = await FreshRequest(request.Id);
        Assert.Equal(users["maker"], saved.RequestedById);
        Assert.Equal("Đã sửa", saved.Notes);
        Assert.Equal(2, await db.MaterialRequestItems.CountAsync());
        Assert.False((await service.UpdateRequestAsync(model, Admin)).Succeeded);
        Assert.True((await service.SetRequestStatusAsync(saved.Id, MaterialRequestStatus.Approved, Admin, saved.ConcurrencyStamp)).Succeeded);
        model.ConcurrencyStamp = (await FreshRequest(saved.Id)).ConcurrencyStamp;
        Assert.False((await service.UpdateRequestAsync(model, users["maker"])).Succeeded);
    }

    [Fact]
    public async Task Rejection_RequiresReason_StoresReviewerAndPreventsFurtherProcessing()
    {
        var request = await NewRequest();
        Assert.False((await service.SetRequestStatusAsync(request.Id, MaterialRequestStatus.Rejected,
            Admin, request.ConcurrencyStamp, " ")).Succeeded);
        Assert.True((await service.SetRequestStatusAsync(request.Id, MaterialRequestStatus.Rejected,
            Admin, request.ConcurrencyStamp, "  Không cần  ")).Succeeded);
        var saved = await FreshRequest(request.Id);
        Assert.Equal("Không cần", saved.RejectionReason);
        Assert.Equal(Admin, saved.RejectedById);
        Assert.NotNull(saved.RejectedAt);
        Assert.Null(saved.ApprovedById);
        Assert.False((await service.SetRequestStatusAsync(saved.Id, MaterialRequestStatus.Approved, Admin, saved.ConcurrencyStamp)).Succeeded);
        Assert.False((await service.IssueRequestAsync(saved.Id, Admin, new() { ConcurrencyStamp = saved.ConcurrencyStamp })).Succeeded);
    }

    [Fact]
    public async Task Issue_IsAtomicOnShortage_AndStoresSignedLedgerBalancesHandoverAndAudit()
    {
        var model = Input();
        model.Items.Add(new() { MaterialId = secondMaterial, QuantityRequested = 3 });
        Assert.True((await service.CreateRequestAsync(model, users["maker"])).Succeeded);
        var request = await db.MaterialRequests.AsNoTracking().SingleAsync();
        Assert.True((await service.SetRequestStatusAsync(request.Id, MaterialRequestStatus.Approved, Admin, request.ConcurrencyStamp)).Succeeded);
        var approved = await FreshRequest(request.Id);
        var issue = new MaterialIssueViewModel { ConcurrencyStamp = approved.ConcurrencyStamp,
            ReceiverName = "Người nhận", HandoverNote = "Bàn giao", DocumentReference = "PX-01" };
        var auditCount = await db.MaterialAuditLogs.CountAsync();
        var insufficient = await service.IssueRequestAsync(request.Id, Admin, issue);
        Assert.False(insufficient.Succeeded);
        Assert.Contains("M-2", insufficient.Error);
        Assert.Contains("thiếu 1", insufficient.Error);
        Assert.Equal(MaterialRequestStatus.Approved, (await FreshRequest(request.Id)).Status);
        Assert.Equal(auditCount, await db.MaterialAuditLogs.CountAsync());
        Assert.Empty(await db.MaterialTransactions.Where(item => item.Type == MaterialTransactionType.Issue).ToListAsync());
        Assert.All(await db.MaterialRequestItems.AsNoTracking().ToListAsync(), item => Assert.Equal(0, item.QuantityIssued));
        // A second approved request demonstrates a successful multi-line issue without altering stock directly.
        var valid = Input(); valid.Items.Add(new() { MaterialId = secondMaterial, QuantityRequested = 1 });
        Assert.True((await service.CreateRequestAsync(valid, users["maker"])).Succeeded);
        var next = await db.MaterialRequests.AsNoTracking().OrderByDescending(item => item.Id).FirstAsync();
        Assert.True((await service.SetRequestStatusAsync(next.Id, MaterialRequestStatus.Approved, Admin, next.ConcurrencyStamp)).Succeeded);
        issue.ConcurrencyStamp = (await FreshRequest(next.Id)).ConcurrencyStamp;
        Assert.True((await service.IssueRequestAsync(next.Id, Admin, issue)).Succeeded);
        var ledger = await db.MaterialTransactions.AsNoTracking().Where(item => item.MaterialRequestId == next.Id).ToListAsync();
        Assert.Equal(2, ledger.Count);
        Assert.All(ledger, item =>
        {
            Assert.True(item.Quantity < 0);
            Assert.Equal(item.Quantity, item.QuantityAfter - item.QuantityBefore);
            Assert.Equal(Admin, item.PerformedById);
        });
        var completed = await FreshRequest(next.Id);
        Assert.Equal(MaterialRequestStatus.Issued, completed.Status);
        Assert.Equal("Người nhận", completed.ReceiverName);
        Assert.Equal("PX-01", completed.DocumentReference);
        Assert.Equal(Admin, completed.IssuedById);
        Assert.NotNull(completed.IssuedAt);
        Assert.False((await service.IssueRequestAsync(next.Id, Admin, new() { ConcurrencyStamp = completed.ConcurrencyStamp })).Succeeded);
        Assert.Equal(2, await db.MaterialTransactions.CountAsync(item => item.Type == MaterialTransactionType.Issue));
    }

    [Fact]
    public async Task FailureWhileWritingAudit_RollsBackStockItemsTransactionsAndRequest()
    {
        var request = await NewRequest();
        Assert.True((await service.SetRequestStatusAsync(request.Id, MaterialRequestStatus.Approved, Admin, request.ConcurrencyStamp)).Succeeded);
        var approved = await FreshRequest(request.Id);
        var auditCount = await db.MaterialAuditLogs.CountAsync();
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TRIGGER "TestFailIssueAudit" BEFORE INSERT ON "MaterialAuditLogs"
            WHEN NEW."Action" = 'IssueRequest' BEGIN SELECT RAISE(ABORT, 'Injected audit failure'); END;
            """);
        Assert.False((await service.IssueRequestAsync(request.Id, Admin, new() { ConcurrencyStamp = approved.ConcurrencyStamp })).Succeeded);
        Assert.Equal(10, (await db.Materials.AsNoTracking().SingleAsync(item => item.Id == material)).CurrentStock);
        Assert.Equal(approved.ConcurrencyStamp, (await FreshRequest(request.Id)).ConcurrencyStamp);
        Assert.Equal(MaterialRequestStatus.Approved, (await FreshRequest(request.Id)).Status);
        Assert.Equal(0, (await db.MaterialRequestItems.AsNoTracking().SingleAsync()).QuantityIssued);
        Assert.Equal(auditCount, await db.MaterialAuditLogs.CountAsync());
        Assert.False(await db.MaterialTransactions.AnyAsync(item => item.Type == MaterialTransactionType.Issue));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ConcurrentIssues_DoNotDoubleIssueOrOversell(bool sameRequest)
    {
        var input = Input(); input.Items[0].QuantityRequested = 7;
        Assert.True((await service.CreateRequestAsync(input, users["maker"])).Succeeded);
        if (!sameRequest) Assert.True((await service.CreateRequestAsync(input, users["maker"])).Succeeded);
        foreach (var request in await db.MaterialRequests.AsNoTracking().ToListAsync())
            Assert.True((await service.SetRequestStatusAsync(request.Id, MaterialRequestStatus.Approved, Admin, request.ConcurrencyStamp)).Succeeded);
        var requests = await db.MaterialRequests.AsNoTracking().OrderBy(item => item.Id).ToListAsync();
        var path = Path.Combine(Path.GetTempPath(), $"cpms-task08-race-{Guid.NewGuid():N}.sqlite");
        try
        {
            await using (var copy = new SqliteConnection($"Data Source={path};Pooling=False"))
            {
                await copy.OpenAsync();
                connection.BackupDatabase(copy);
            }
            async Task<(bool Succeeded, string? Error)> Issue(int index)
            {
                await using var worker = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
                    .UseSqlite($"Data Source={path};Pooling=False;Default Timeout=2").Options);
                var request = requests[sameRequest ? 0 : index];
                return await new MaterialService(worker).IssueRequestAsync(request.Id, Admin,
                    new() { ConcurrencyStamp = request.ConcurrencyStamp });
            }
            var results = await Task.WhenAll(Task.Run(() => Issue(0)), Task.Run(() => Issue(1)));
            Assert.Single(results, item => item.Succeeded);
            await using var verify = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseSqlite($"Data Source={path};Pooling=False").Options);
            Assert.Equal(3m, (await verify.Materials.SingleAsync(item => item.Id == material)).CurrentStock);
            Assert.Equal(1, await verify.MaterialTransactions.CountAsync(item => item.Type == MaterialTransactionType.Issue));
        }
        finally
        {
            foreach (var file in new[] { path, path + "-wal", path + "-shm", path + "-journal" }) File.Delete(file);
        }
    }

    private MaterialRequestCreateViewModel Input() => new()
    {
        ProjectId = project, Items = [new() { MaterialId = material, QuantityRequested = 1 }]
    };

    [Fact]
    public async Task History_IsScopedAndCannotBeModifiedOrDeleted()
    {
        Assert.True((await service.SaveMaterialAsync(new()
        {
            MaterialCode = "OUT", Name = "Ngoài scope", Unit = "kg", CurrentStock = 2,
            OpeningProjectId = outside
        }, Admin)).Succeeded);
        foreach (var role in new[] { "Project Manager", "Site Manager", "Materials Staff" })
        {
            var history = await service.GetHistoryAsync(users[role]);
            Assert.NotEmpty(history.Transactions);
            Assert.All(history.Transactions, item => Assert.Equal(project, item.ProjectId));
            Assert.All(history.AuditLogs.Where(item => item.ProjectId.HasValue),
                item => Assert.Equal(project, item.ProjectId));
        }
        Assert.Contains((await service.GetHistoryAsync(Admin)).Transactions, item => item.ProjectId == outside);
        var audit = await db.MaterialAuditLogs.FirstAsync();
        audit.Detail = "Sửa trái phép";
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
        db.ChangeTracker.Clear();
        await Assert.ThrowsAsync<SqliteException>(() => db.Database.ExecuteSqlRawAsync(
            """DELETE FROM "MaterialAuditLogs" WHERE "Id" = {0}""", audit.Id));
        await Assert.ThrowsAsync<SqliteException>(() => db.Database.ExecuteSqlRawAsync(
            """UPDATE "MaterialTransactions" SET "Quantity" = '99'"""));
    }

    [Fact]
    public async Task StaleCatalogEditAfterIssue_CannotRestoreConsumedStock()
    {
        var edit = (await service.GetMaterialAsync(material, Admin))!;
        var request = await NewRequest();
        Assert.True((await service.SetRequestStatusAsync(request.Id, MaterialRequestStatus.Approved,
            Admin, request.ConcurrencyStamp)).Succeeded);
        var approved = await FreshRequest(request.Id);
        Assert.True((await service.IssueRequestAsync(request.Id, Admin, new()
            { ConcurrencyStamp = approved.ConcurrencyStamp })).Succeeded);
        edit.Name = "Không được ghi từ form cũ";
        Assert.False((await service.SaveMaterialAsync(edit, Admin)).Succeeded);
        var saved = await db.Materials.AsNoTracking().SingleAsync(item => item.Id == material);
        Assert.Equal(9m, saved.CurrentStock);
        Assert.Equal("Cát đá", saved.Name);
        Assert.Equal(1, await db.MaterialTransactions.CountAsync(item => item.Type == MaterialTransactionType.Issue));
    }

    [Fact]
    public async Task Issue_PreservesTaskProgressBlockerDependenciesAndPersonnel()
    {
        var predecessor = new WorkTask { ProjectId = project, Title = "Tiền nhiệm", PlannedEndDate = DateTime.Today.AddDays(10) };
        var task = new WorkTask { ProjectId = project, Title = "Đang thi công",
            PlannedEndDate = DateTime.Today.AddDays(10), PercentComplete = 20,
            Status = Models.TaskStatus.InProgress };
        db.Tasks.AddRange(predecessor, task);
        await db.SaveChangesAsync();
        db.TaskDependencies.Add(new TaskDependency { TaskId = task.Id, PredecessorTaskId = predecessor.Id });
        db.TaskComments.Add(new TaskComment { TaskId = task.Id, AuthorId = users["maker"], Content = "Vướng mắc", IsBlocker = true });
        await db.SaveChangesAsync();
        var stamp = task.ConcurrencyStamp;
        var memberships = await db.ProjectMembers.CountAsync(item => item.IsActive);
        var input = Input(); input.TaskId = task.Id;
        Assert.True((await service.CreateRequestAsync(input, users["maker"])).Succeeded);
        var request = await db.MaterialRequests.AsNoTracking().SingleAsync();
        Assert.True((await service.SetRequestStatusAsync(request.Id, MaterialRequestStatus.Approved, Admin, request.ConcurrencyStamp)).Succeeded);
        var approved = await FreshRequest(request.Id);
        Assert.True((await service.IssueRequestAsync(request.Id, Admin, new()
            { ConcurrencyStamp = approved.ConcurrencyStamp })).Succeeded);
        var saved = await db.Tasks.AsNoTracking().SingleAsync(item => item.Id == task.Id);
        Assert.Equal(20m, saved.PercentComplete);
        Assert.Equal(Models.TaskStatus.InProgress, saved.Status);
        Assert.Equal(stamp, saved.ConcurrencyStamp);
        Assert.True((await db.TaskComments.SingleAsync()).IsBlocker);
        Assert.Single(await db.TaskDependencies.ToListAsync());
        Assert.Empty(await db.TaskAuditLogs.ToListAsync());
        Assert.Empty(await db.TaskProgressHistories.ToListAsync());
        Assert.Equal(memberships, await db.ProjectMembers.CountAsync(item => item.IsActive));
        Assert.Equal(task.Id, (await db.MaterialTransactions.SingleAsync(item => item.Type == MaterialTransactionType.Issue)).TaskId);
    }

    private async Task<MaterialRequest> NewRequest()
    {
        Assert.True((await service.CreateRequestAsync(Input(), users["maker"])).Succeeded);
        return await db.MaterialRequests.AsNoTracking().OrderByDescending(item => item.Id).FirstAsync();
    }
    private Task<MaterialRequest> FreshRequest(int id) => db.MaterialRequests.AsNoTracking().SingleAsync(item => item.Id == id);
    private async Task NewMaterial(string code, string name, decimal stock) =>
        Assert.True((await service.SaveMaterialAsync(new()
        {
            MaterialCode = code, Name = name, Unit = "kg", CurrentStock = stock, OpeningProjectId = project
        }, Admin)).Succeeded);
}
