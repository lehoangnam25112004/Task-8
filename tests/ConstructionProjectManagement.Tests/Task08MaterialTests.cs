using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.Services;
using ConstructionProjectManagement.ViewModels;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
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

    [Theory]
    [InlineData("Admin", true, true)]
    [InlineData("Project Director", true, true)]
    [InlineData("Materials Staff", true, true)]
    [InlineData("Project Manager", true, false)]
    [InlineData("Site Manager", true, false)]
    [InlineData("Supervising Engineer", true, false)]
    [InlineData("Worker", true, false)]
    [InlineData("Client Representative", false, false)]
    public async Task MaterialGroups_AuthorizeEightRoles(string role, bool canRead, bool canWrite)
    {
        var groups = new MaterialCategoryService(db);
        if (canRead)
            Assert.Equal(8, (await groups.ListAsync(users[role])).Count);
        else
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => groups.ListAsync(users[role]));
        var input = new MaterialCategoryEditViewModel { Name = "Nhóm mới" };
        if (canWrite)
            Assert.True((await groups.SaveAsync(input, users[role])).Succeeded);
        else
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => groups.SaveAsync(input, users[role]));
    }

    [Fact]
    public async Task MaterialGroups_NormalizeRenameAndDeactivateWithoutLosingAssignments()
    {
        var groups = new MaterialCategoryService(db);
        Assert.True((await groups.SaveAsync(new() { Name = "  Nhóm   thử  ", Description = "Ghi chú" }, Admin)).Succeeded);
        Assert.False((await groups.SaveAsync(new() { Name = "nhóm thử" }, Admin)).Succeeded);
        var editMaterial = (await service.GetMaterialAsync(material, Admin))!;
        editMaterial.Category = "NHÓM   THỬ";
        Assert.True((await service.SaveMaterialAsync(editMaterial, Admin)).Succeeded);
        var group = await db.MaterialCategories.AsNoTracking().SingleAsync(item => item.NormalizedName == MaterialCategoryService.Normalize("nhóm thử"));
        Assert.Equal(1, (await groups.ListAsync(Admin)).Single(item => item.Category.Id == group.Id).MaterialCount);
        Assert.True((await groups.SaveAsync(new() { Id = group.Id, Name = "Nhóm đã đổi", ConcurrencyStamp = group.ConcurrencyStamp }, Admin)).Succeeded);
        Assert.Equal("Nhóm đã đổi", (await db.Materials.AsNoTracking().SingleAsync(item => item.Id == material)).Category);
        group = await db.MaterialCategories.AsNoTracking().SingleAsync(item => item.Id == group.Id);
        Assert.False((await groups.ToggleAsync(group.Id, "stale", Admin)).Succeeded);
        Assert.True((await groups.ToggleAsync(group.Id, group.ConcurrencyStamp, Admin)).Succeeded);
        var unchanged = (await service.GetMaterialAsync(material, Admin))!;
        Assert.True((await service.SaveMaterialAsync(unchanged, Admin)).Succeeded);
        var newAssignment = (await service.GetMaterialAsync(secondMaterial, Admin))!;
        newAssignment.Category = "nhóm đã đổi";
        Assert.False((await service.SaveMaterialAsync(newAssignment, Admin)).Succeeded);
        Assert.Equal("Nhóm đã đổi", (await db.Materials.AsNoTracking().SingleAsync(item => item.Id == material)).Category);
        Assert.True(await db.MaterialAuditLogs.AnyAsync(item => item.EntityType == "MaterialCategory" && item.Action == "ToggleCategoryActive"));
    }

    [Fact]
    public async Task MaterialGroups_MigrationImportsLegacyNamesAndIsIdempotent()
    {
        await using var oldConnection = new SqliteConnection("Data Source=:memory:");
        await oldConnection.OpenAsync();
        await using var legacyDb = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(oldConnection).Options);
        var migrator = legacyDb.GetService<IMigrator>();
        await migrator.MigrateAsync("20261214115601_MaterialGroupsAndAdjustments");
        await legacyDb.Database.ExecuteSqlRawAsync("""
            INSERT INTO "Materials" ("MaterialCode", "Name", "NormalizedName", "Unit", "CurrentStock",
                "IsActive", "CreatedAt", "ConcurrencyStamp", "Category")
            VALUES ('OLD-GROUP', 'Legacy Group', 'LEGACY GROUP', 'kg', '1', 1, '2025-01-01', 'old', '  Nhóm   cũ  ')
            """);
        await migrator.MigrateAsync();
        await migrator.MigrateAsync();
        Assert.Equal(9, await legacyDb.MaterialCategories.CountAsync());
        Assert.Equal("Nhóm cũ", (await legacyDb.MaterialCategories.SingleAsync(item => item.NormalizedName == MaterialCategoryService.Normalize("nhóm cũ"))).Name);
        Assert.Equal("  Nhóm   cũ  ", (await legacyDb.Materials.SingleAsync(item => item.MaterialCode == "OLD-GROUP")).Category);
    }

    [Fact]
    public async Task IndexFilters_CombineAndPageWithinAuthorizedProjects()
    {
        var pending = await NewRequest();
        var approved = await NewRequest();
        Assert.True((await service.SetRequestStatusAsync(approved.Id, MaterialRequestStatus.Approved,
            Admin, approved.ConcurrencyStamp)).Succeeded);
        var outsideInput = Input();
        outsideInput.ProjectId = outside;
        Assert.True((await service.CreateRequestAsync(outsideInput, Admin)).Succeeded);
        for (var i = 0; i < 25; i++)
            db.Materials.Add(new Material { MaterialCode = $"FILTER-{i:D2}", Name = $"FILTER-{i:D2}",
                NormalizedName = $"FILTER-{i:D2}", Unit = "kg", IsActive = true });
        db.Materials.Add(new Material { MaterialCode = "FILTER-OFF", Name = "FILTER-OFF",
            NormalizedName = "FILTER-OFF", Unit = "kg", IsActive = false });
        await db.SaveChangesAsync();

        var index = await service.GetIndexAsync(users["Site Manager"]);
        var query = new QueryCollection(QueryHelpers.ParseQuery(
            $"?catalogKeyword=FILTER&catalogStatus=active&catalogUnit=kg&requestKeyword=%23{pending.Id}&requestStatus=Pending&requestProject={project}"));
        Assert.True(MaterialIndexPageViewModel.TryCreate(index, query, 2, 1, out var model));
        Assert.Equal(25, model.Materials.Pagination.TotalCount);
        Assert.Equal(5, model.Materials.Items.Count);
        Assert.Single(model.Requests.Items);
        Assert.Equal(pending.Id, model.Requests.Items[0].Request.Id);
        Assert.DoesNotContain(model.Requests.Pagination.Filters.Single(f => f.Name == "requestProject").Options,
            option => option.Value == outside.ToString());
        var mismatched = new QueryCollection(QueryHelpers.ParseQuery($"?requestStatus=Approved&requestProject={outside}"));
        Assert.True(MaterialIndexPageViewModel.TryCreate(index, mismatched, 1, 1, out var empty));
        Assert.Empty(empty.Requests.Items);
        var invalid = new QueryCollection(QueryHelpers.ParseQuery("?catalogStatus=unknown"));
        Assert.False(MaterialIndexPageViewModel.TryCreate(index, invalid, 1, 1, out _));
    }

    [Theory]
    [InlineData("Admin", true)]
    [InlineData("Project Director", true)]
    [InlineData("Materials Staff", true)]
    [InlineData("Project Manager", false)]
    [InlineData("Site Manager", false)]
    [InlineData("Supervising Engineer", false)]
    [InlineData("Worker", false)]
    [InlineData("Client Representative", false)]
    public async Task StockAdjustment_EnforcesEightRoles(string role, bool allowed)
    {
        var current = await db.Materials.AsNoTracking().SingleAsync(item => item.Id == material);
        var input = new MaterialAdjustmentViewModel { MaterialId = material, ProjectId = project,
            Kind = MaterialAdjustmentKind.Restock, Quantity = 1.25m, Reason = "Bổ sung",
            ConcurrencyStamp = current.ConcurrencyStamp };
        if (allowed)
        {
            var result = await service.AdjustStockAsync(input, users[role]);
            Assert.True(result.Succeeded, result.Error);
            Assert.Equal(11.25m, (await db.Materials.AsNoTracking().SingleAsync(item => item.Id == material)).CurrentStock);
        }
        else
        {
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.AdjustStockAsync(input, users[role]));
            Assert.Equal(10m, (await db.Materials.AsNoTracking().SingleAsync(item => item.Id == material)).CurrentStock);
        }
    }

    [Fact]
    public async Task StockAdjustment_RecordsDistinctKindsAndRejectsInvalidOrStaleWrites()
    {
        async Task<MaterialAdjustmentViewModel> InputAdjustment(MaterialAdjustmentKind kind, decimal quantity, string reason = "Kiểm kê") =>
            new() { MaterialId = material, ProjectId = project, Kind = kind, Quantity = quantity,
                Reason = reason, ConcurrencyStamp = (await db.Materials.AsNoTracking().SingleAsync(item => item.Id == material)).ConcurrencyStamp };
        var stale = await InputAdjustment(MaterialAdjustmentKind.Increase, 1);
        foreach (var (kind, quantity) in new[] {
            (MaterialAdjustmentKind.Restock, 2.5m), (MaterialAdjustmentKind.Increase, 1m), (MaterialAdjustmentKind.Decrease, 3.125m) })
        {
            var result = await service.AdjustStockAsync(await InputAdjustment(kind, quantity), users["Materials Staff"]);
            Assert.True(result.Succeeded, result.Error);
        }
        Assert.False((await service.AdjustStockAsync(stale, Admin)).Succeeded);
        Assert.False((await service.AdjustStockAsync(await InputAdjustment(MaterialAdjustmentKind.Decrease, 100), Admin)).Succeeded);
        Assert.False((await service.AdjustStockAsync(await InputAdjustment(MaterialAdjustmentKind.Increase, 0.0001m), Admin)).Succeeded);
        Assert.False((await service.AdjustStockAsync(await InputAdjustment(MaterialAdjustmentKind.Increase, 1, " "), Admin)).Succeeded);
        var outsideInput = await InputAdjustment(MaterialAdjustmentKind.Increase, 1);
        outsideInput.ProjectId = outside;
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.AdjustStockAsync(outsideInput, users["Materials Staff"]));
        (await db.Projects.SingleAsync(item => item.Id == project)).Status = ProjectStatus.Completed;
        await db.SaveChangesAsync();
        Assert.False((await service.AdjustStockAsync(await InputAdjustment(MaterialAdjustmentKind.Increase, 1), Admin)).Succeeded);
        Assert.Equal(10.375m, (await db.Materials.AsNoTracking().SingleAsync(item => item.Id == material)).CurrentStock);
        var ledger = await db.MaterialTransactions.AsNoTracking().Where(item => item.Type == MaterialTransactionType.Adjustment)
            .OrderBy(item => item.Id).ToArrayAsync();
        Assert.Equal(3, ledger.Length);
        Assert.Equal(new[] { 2.5m, 1m, -3.125m }, ledger.Select(item => item.Quantity));
        Assert.All(ledger, item => Assert.Equal(item.Quantity, item.QuantityAfter - item.QuantityBefore));
        Assert.Equal(3, await db.MaterialAuditLogs.CountAsync(item => item.Action == "AdjustStock"));
    }

    [Fact]
    public async Task MaterialCategory_IsSavedAndCombinesWithCatalogFilters()
    {
        var edit = (await service.GetMaterialAsync(material, Admin))!;
        edit.Category = "  Cốt liệu  ";
        Assert.True((await service.SaveMaterialAsync(edit, Admin)).Succeeded);
        var index = await service.GetIndexAsync(Admin);
        var query = new QueryCollection(QueryHelpers.ParseQuery("?catalogCategory=C%E1%BB%91t%20li%E1%BB%87u&catalogKeyword=M-1&catalogStatus=active"));
        Assert.True(MaterialIndexPageViewModel.TryCreate(index, query, 1, 1, out var page));
        Assert.Equal(material, Assert.Single(page.Materials.Items).Id);
        Assert.Equal("Cốt liệu", page.Materials.Items[0].Category);
    }

    [Fact]
    public async Task ProjectResources_UseConfirmedUsageAndAssignmentHoursWithoutCrossProjectData()
    {
        var request = await NewRequest();
        Assert.True((await service.SetRequestStatusAsync(request.Id, MaterialRequestStatus.Approved, Admin, request.ConcurrencyStamp)).Succeeded);
        request = await FreshRequest(request.Id);
        Assert.True((await service.IssueRequestAsync(request.Id, Admin, new() { ConcurrencyStamp = request.ConcurrencyStamp })).Succeeded);
        var issued = await db.MaterialTransactions.AsNoTracking().SingleAsync(item => item.MaterialRequestId == request.Id);
        var equipment = new Equipment { EquipmentCode = "RESOURCE-EQ", Name = "Máy", Category = "Máy A" };
        db.Equipment.Add(equipment);
        await db.SaveChangesAsync();
        var first = new EquipmentAssignment { EquipmentId = equipment.Id, ProjectId = project, AssignedToId = users["Worker"],
            ReturnedAt = DateTime.UtcNow };
        var second = new EquipmentAssignment { EquipmentId = equipment.Id, ProjectId = project, AssignedToId = users["Worker"] };
        db.EquipmentAssignments.AddRange(first, second);
        var confirmed = new ConstructionLog { ProjectId = project, CreatedById = Admin, LogDate = DateTime.Today,
            Status = ConstructionLogStatus.Confirmed, WorkPerformed = "Đã xác nhận" };
        confirmed.Materials.Add(new() { MaterialId = material, MaterialNameSnapshot = "Cát đá", Unit = "kg", QuantityUsed = 1.5m,
            UsageType = "Tiêu thụ thi công" });
        confirmed.Materials.Add(new() { MaterialNameSnapshot = "Vật tư tự do", Unit = "kg", QuantityUsed = 2,
            UsageType = "Hao hụt / Không đạt" });
        confirmed.Materials.Add(new() { MaterialId = material, MaterialNameSnapshot = "Cát đá", Unit = "kg", QuantityUsed = 50,
            UsageType = "Tiếp nhận tại bãi" });
        confirmed.Equipments.Add(new() { Equipment = equipment, EquipmentAssignment = first, OperatingHours = 3, DowntimeHours = 1 });
        confirmed.Equipments.Add(new() { Equipment = equipment, EquipmentAssignment = second, OperatingHours = 5, DowntimeHours = 2 });
        var draft = new ConstructionLog { ProjectId = project, CreatedById = Admin, LogDate = DateTime.Today,
            Status = ConstructionLogStatus.Draft, WorkPerformed = "Nháp" };
        draft.Materials.Add(new() { MaterialId = material, MaterialNameSnapshot = "Cát đá", Unit = "kg", QuantityUsed = 100 });
        db.AddRange(confirmed, draft);
        await db.SaveChangesAsync();
        var summaryService = new ProjectResourceService(db, new EquipmentService(db), new ConstructionLogAccessService(db));
        ClaimsPrincipal Principal(string role) => new(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, users[role])]));
        var summary = (await summaryService.GetAsync(project, Principal("Admin")))!.Value;
        var materialRow = Assert.Single(summary.Materials!, item => item.Code == "M-1");
        Assert.Equal(Math.Abs(issued.Quantity), materialRow.Issued);
        Assert.Equal(1.5m, materialRow.Used);
        Assert.Equal(materialRow.Issued - 1.5m, materialRow.Remaining);
        Assert.Equal(2m, Assert.Single(summary.Materials!, item => item.Unlinked).Used);
        Assert.Equal(3m, Assert.Single(summary.Equipment, item => item.Assignment.Id == first.Id).OperatingHours);
        Assert.Equal(5m, Assert.Single(summary.Equipment, item => item.Assignment.Id == second.Id).OperatingHours);
        Assert.Null(await summaryService.GetAsync(outside, Principal("Site Manager")));
        var worker = (await summaryService.GetAsync(project, Principal("Worker")))!.Value;
        Assert.False(worker.CanSeeQuantities);
        Assert.All(worker.Materials!, item => Assert.Null(item.Remaining));
        Assert.Equal(2, worker.Equipment.Count);
    }

    [Theory]
    [InlineData("Admin", true, true)]
    [InlineData("Project Director", true, true)]
    [InlineData("Materials Staff", true, true)]
    [InlineData("Project Manager", true, true)]
    [InlineData("Site Manager", true, true)]
    [InlineData("Supervising Engineer", true, true)]
    [InlineData("Worker", true, false)]
    [InlineData("Client Representative", false, false)]
    public async Task ProjectResources_RespectRoleAndQuantityVisibility(string role, bool materials, bool quantities)
    {
        if (role == "Client Representative")
        {
            (await db.Projects.SingleAsync(item => item.Id == project)).ClientName = "Test Client";
            (await db.Users.SingleAsync(item => item.Id == users[role])).OrganizationName = "Test Client";
            await db.SaveChangesAsync();
        }
        var resources = new ProjectResourceService(db, new EquipmentService(db), new ConstructionLogAccessService(db));
        var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, users[role])]));
        var summary = (await resources.GetAsync(project, principal))!.Value;
        Assert.Equal(materials, summary.Materials is not null);
        Assert.Equal(quantities, summary.CanSeeQuantities);
    }

    [Fact]
    public async Task MaterialGroupMigration_PreservesExistingRows()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var oldDb = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(connection).Options);
        var migrator = oldDb.GetService<IMigrator>();
        await migrator.MigrateAsync("20261201055657_Task12AuditLog");
        await oldDb.Database.ExecuteSqlRawAsync("""
            INSERT INTO "Materials" ("MaterialCode", "Name", "NormalizedName", "Unit", "CurrentStock",
                "IsActive", "CreatedAt", "ConcurrencyStamp")
            VALUES ('OLD-1', 'Legacy', 'LEGACY', 'kg', '4.125', 1, '2025-01-01', 'old-stamp')
            """);
        await migrator.MigrateAsync();
        var materialAfterUpgrade = await oldDb.Materials.AsNoTracking().SingleAsync(item => item.MaterialCode == "OLD-1");
        Assert.Equal(4.125m, materialAfterUpgrade.CurrentStock);
        Assert.Null(materialAfterUpgrade.Category);
        Assert.Equal("old-stamp", materialAfterUpgrade.ConcurrencyStamp);
    }

    [Theory]
    [InlineData(1, "PYC-0001")]
    [InlineData(4, "PYC-0004")]
    [InlineData(10000, "PYC-10000")]
    public void RequestCodes_FormatIdsWithoutTruncation(int id, string expected) =>
        Assert.Equal(expected, MaterialRequestPresentation.FormatRequestCode(id));

    [Fact]
    public async Task HistoryFilters_CombineWithinAuthorizedProjectScope()
    {
        db.MaterialAuditLogs.AddRange(
            new MaterialAuditLog { EntityType = "MaterialRequest", EntityId = 1, ProjectId = project,
                Action = "TEST-HISTORY", PerformedByUserId = Admin, Detail = "HIST-SCOPE" },
            new MaterialAuditLog { EntityType = "PrivateOutside", EntityId = 2, ProjectId = outside,
                Action = "TEST-OUTSIDE", PerformedByUserId = Admin, Detail = "HIST-SCOPE" });
        await db.SaveChangesAsync();
        var history = await service.GetHistoryAsync(users["Site Manager"]);
        var query = new QueryCollection(QueryHelpers.ParseQuery(
            $"?transactionKeyword=M-1&transactionType=Receipt&transactionProject={project}&auditKeyword=HIST-SCOPE&auditEntity=MaterialRequest&auditAction=TEST-HISTORY"));
        Assert.True(MaterialHistoryPageViewModel.TryCreate(history, query, out var model));
        Assert.Single(model.Transactions.Items);
        Assert.Equal(material, model.Transactions.Items[0].MaterialId);
        Assert.Single(model.Audit.Items);
        Assert.Equal("TEST-HISTORY", model.Audit.Items[0].Action);
        Assert.DoesNotContain(model.Audit.Pagination.Filters.Single(filter => filter.Name == "auditEntity").Options,
            option => option.Value == "PrivateOutside");
        var outsideQuery = new QueryCollection(QueryHelpers.ParseQuery($"?transactionProject={outside}"));
        Assert.True(MaterialHistoryPageViewModel.TryCreate(history, outsideQuery, out var empty));
        Assert.Empty(empty.Transactions.Items);
        Assert.DoesNotContain(empty.Transactions.Pagination.Filters.Single(filter => filter.Name == "transactionProject").Options,
            option => option.Label.Contains("ngoài phạm vi", StringComparison.Ordinal));
        var invalid = new QueryCollection(QueryHelpers.ParseQuery("?transactionType=wrong"));
        Assert.False(MaterialHistoryPageViewModel.TryCreate(history, invalid, out _));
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
        Assert.Equal("Trạng thái: Chờ duyệt → Bị từ chối. Lý do: Sai số lượng.",
            MaterialAuditPresentation.Summarize("RejectRequest", """{"OldValue":{"Status":0},"NewValue":{"Status":2,"RejectionReason":"Sai số lượng."}}"""));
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
        var issueAudit = await db.MaterialAuditLogs.AsNoTracking().SingleAsync(item =>
            item.EntityType == "MaterialRequest" && item.EntityId == next.Id && item.Action == "IssueRequest");
        Assert.Equal(project, issueAudit.ProjectId);
        Assert.Equal(Admin, issueAudit.PerformedByUserId);
        Assert.Equal(new[] { material, secondMaterial }.OrderBy(id => id),
            MaterialAuditPresentation.ReferencedMaterialIds(issueAudit.Action, issueAudit.Detail).OrderBy(id => id));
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
