using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.Services;
using ConstructionProjectManagement.ViewModels;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;
using WorkTask = ConstructionProjectManagement.Models.Task;
using WorkStatus = ConstructionProjectManagement.Models.TaskStatus;
using Task = System.Threading.Tasks.Task;

namespace ConstructionProjectManagement.Tests;

public sealed class Task09EquipmentTests : IAsyncLifetime
{
    private readonly string connectionString = $"Data Source=task09-{Guid.NewGuid():N};Mode=Memory;Cache=Shared;Default Timeout=2";
    private SqliteConnection connection = null!;
    private ApplicationDbContext db = null!;
    private Project first = null!;
    private Project second = null!;
    private Equipment equipment = null!;
    private WorkTask task = null!;

    public async Task InitializeAsync()
    {
        connection = new SqliteConnection(connectionString);
        await connection.OpenAsync();
        db = Open(connection);
        await db.Database.MigrateAsync();
        first = new Project { ProjectCode = "A", Name = "A", Status = ProjectStatus.InProgress, ClientName = "Client" };
        second = new Project { ProjectCode = "B", Name = "B", Status = ProjectStatus.InProgress };
        equipment = new Equipment { EquipmentCode = "EQ-1", Name = "Máy" };
        task = new WorkTask { Project = first, Title = "Task", Status = WorkStatus.InProgress };
        db.AddRange(first, second, equipment, task);
        foreach (var role in RoleNames.All)
        {
            var user = new ApplicationUser { Id = role, UserName = role, IsActive = true, OrganizationName = "Client" };
            db.Users.Add(user);
            db.Roles.Add(new IdentityRole { Id = role, Name = role, NormalizedName = role.ToUpperInvariant() });
            db.UserRoles.Add(new IdentityUserRole<string> { UserId = role, RoleId = role });
            db.ProjectMembers.Add(new ProjectMember { Project = first, UserId = role, IsActive = true });
        }
        await db.SaveChangesAsync();
    }

    public async Task DisposeAsync()
    {
        await db.DisposeAsync();
        await connection.DisposeAsync();
    }

    [Fact]
    public async Task IndexFilters_CombineAndKeepProjectScopeAndCategory()
    {
        var inside = new Equipment { EquipmentCode = "FILTER-IN", Name = "Trong phạm vi",
            Category = "Nhóm A", Status = EquipmentStatus.InUse };
        var outside = new Equipment { EquipmentCode = "FILTER-OUT", Name = "Ngoài phạm vi",
            Category = "Nhóm A", Status = EquipmentStatus.InUse };
        db.AddRange(inside, outside);
        await db.SaveChangesAsync();
        db.EquipmentAssignments.AddRange(
            new EquipmentAssignment { EquipmentId = inside.Id, ProjectId = first.Id, AssignedToId = "Worker" },
            new EquipmentAssignment { EquipmentId = outside.Id, ProjectId = second.Id, AssignedToId = "Admin" });
        await db.SaveChangesAsync();
        var visible = await Service().GetIndexAsync(await Actor("Site Manager"));
        visible.CategoryFilter = "Nhóm A";
        var query = new QueryCollection(QueryHelpers.ParseQuery(
            $"?equipmentKeyword=FILTER&equipmentStatus=InUse&assignmentKeyword=FILTER&assignmentProject={first.Id}&assignmentRecipient=Worker"));
        Assert.True(EquipmentIndexPageViewModel.TryCreate(visible, query, 1, 1, out var model));
        Assert.Single(model.Equipment.Items);
        Assert.Equal(inside.Id, model.Equipment.Items[0].Id);
        Assert.Single(model.Assignments.Items);
        Assert.Equal(inside.Id, model.Assignments.Items[0].EquipmentId);
        Assert.DoesNotContain(model.Assignments.Pagination.Filters.Single(item => item.Name == "assignmentProject").Options,
            item => item.Value == second.Id.ToString());
        var outsideQuery = new QueryCollection(QueryHelpers.ParseQuery($"?assignmentProject={second.Id}"));
        Assert.True(EquipmentIndexPageViewModel.TryCreate(visible, outsideQuery, 1, 1, out var empty));
        Assert.Empty(empty.Assignments.Items);
        var invalid = new QueryCollection(QueryHelpers.ParseQuery("?equipmentStatus=unknown"));
        Assert.False(EquipmentIndexPageViewModel.TryCreate(visible, invalid, 1, 1, out _));
    }

    [Fact]
    public async Task EquipmentGroupFilter_OffersVisibleNamesAndDistinguishesUngroupedFromLiteralName()
    {
        db.Equipment.AddRange(
            new Equipment { EquipmentCode = "GROUP-A", Name = "A", Category = "Chưa phân nhóm" },
            new Equipment { EquipmentCode = "GROUP-B", Name = "B", Category = null });
        await db.SaveChangesAsync();
        var index = await Service().GetIndexAsync(await Actor("Admin"));
        index.ShowUngrouped = true;
        var query = new QueryCollection(QueryHelpers.ParseQuery("?ungrouped=true&equipmentStatus=Available"));
        Assert.True(EquipmentIndexPageViewModel.TryCreate(index, query, 1, 1, out var page));
        var filter = page.Equipment.Pagination.Filters.Single(item => item.Name == "equipmentGroup");
        Assert.Equal("u:", filter.Value);
        Assert.Contains(filter.Options, option => option.Value == "n:Chưa phân nhóm" &&
            option.Label == "Chưa phân nhóm (giá trị dữ liệu)");
        Assert.Contains(filter.Options, option => option.Value == "u:" && option.Label == "Chưa phân nhóm");
        Assert.DoesNotContain(page.Equipment.Items, item => item.EquipmentCode == "GROUP-A");
        Assert.Contains(page.Equipment.Items, item => item.EquipmentCode == "GROUP-B");
        Assert.Contains("ungrouped", page.Equipment.Pagination.ResetFilterNames);
    }

    [Fact]
    public async Task HistoryFilters_CombineWithoutExpandingAuthorizedScope()
    {
        var now = DateTime.UtcNow;
        db.EquipmentAssignments.AddRange(
            new EquipmentAssignment { EquipmentId = equipment.Id, ProjectId = first.Id, AssignedToId = "Worker", ReturnedAt = now },
            new EquipmentAssignment { EquipmentId = equipment.Id, ProjectId = second.Id, AssignedToId = "Admin", ReturnedAt = now });
        db.EquipmentMaintenanceLogs.AddRange(
            new EquipmentMaintenanceLog { EquipmentId = equipment.Id, ProjectId = first.Id, MaintenanceType = "Periodic", PerformedAt = now, CompletedAt = now },
            new EquipmentMaintenanceLog { EquipmentId = equipment.Id, ProjectId = second.Id, MaintenanceType = "PrivateType", PerformedAt = now });
        db.EquipmentAuditLogs.AddRange(
            new EquipmentAuditLog { EquipmentId = equipment.Id, ProjectId = first.Id, Action = "Changed" },
            new EquipmentAuditLog { EquipmentId = equipment.Id, ProjectId = second.Id, Action = "PrivateAction" });
        await db.SaveChangesAsync();
        var visible = await Service().GetHistoryAsync(equipment.Id, await Actor("Site Manager"));
        Assert.NotNull(visible);
        var query = new QueryCollection(QueryHelpers.ParseQuery(
            $"?assignmentKeyword=A&assignmentReturnState=returned&assignmentProject={first.Id}&maintenanceKeyword=Periodic&maintenanceType=Periodic&maintenanceCompletion=completed&auditKeyword=Changed&auditAction=Changed"));
        Assert.True(EquipmentHistoryPageViewModel.TryCreate(visible, query, out var model));
        Assert.Single(model.Assignments.Items);
        Assert.Single(model.Maintenance.Items);
        Assert.Single(model.Audit.Items);
        Assert.DoesNotContain(model.Assignments.Pagination.Filters.Single(item => item.Name == "assignmentProject").Options,
            item => item.Value == second.Id.ToString());
        Assert.DoesNotContain(model.Maintenance.Pagination.Filters.Single(item => item.Name == "maintenanceType").Options,
            item => item.Value == "PrivateType");
        Assert.DoesNotContain(model.Audit.Pagination.Filters.Single(item => item.Name == "auditAction").Options,
            item => item.Value == "PrivateAction");
        var worker = await Service().GetHistoryAsync(equipment.Id, await Actor("Worker"));
        Assert.NotNull(worker);
        Assert.True(EquipmentHistoryPageViewModel.TryCreate(worker, query, out var workerModel));
        Assert.Empty(workerModel.Maintenance.Items);
        Assert.Empty(workerModel.Audit.Items);
        var invalid = new QueryCollection(QueryHelpers.ParseQuery("?maintenanceCompletion=wrong"));
        Assert.False(EquipmentHistoryPageViewModel.TryCreate(visible, invalid, out _));
    }

    [Fact]
    public void Categories_CountExactLegacyValuesAndIncludeUngrouped()
    {
        var items = new[]
        {
            new Equipment { EquipmentCode = "A", Name = "A", Category = "[TASK09] Thiết bị" },
            new Equipment { EquipmentCode = "B", Name = "B", Category = "[TASK09] Thiết bị" },
            new Equipment { EquipmentCode = "C", Name = "C", Category = "[task09] Thiết bị" },
            new Equipment { EquipmentCode = "D", Name = "D", Category = null },
            new Equipment { EquipmentCode = "E", Name = "E", Category = " " }
        };
        var groups = EquipmentCategoryCatalog.Groups(items);
        Assert.Equal(2, Assert.Single(groups, group => group.Name == "[TASK09] Thiết bị").Count);
        Assert.Equal(1, Assert.Single(groups, group => group.Name == "[task09] Thiết bị").Count);
        Assert.Equal(2, Assert.Single(groups, group => group.Name is null).Count);
        Assert.Contains(groups, group => group.Name == "Máy trộn & bê tông" && group.Count == 0);
        Assert.True(EquipmentCategoryCatalog.Matches(" ", null, true));
        Assert.False(EquipmentCategoryCatalog.Matches("[task09] Thiết bị", "[TASK09] Thiết bị", false));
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
    public async Task EquipmentCategories_EnforceManagementRoles(string role, bool allowed)
    {
        var service = new EquipmentCategoryService(db);
        var input = new EquipmentCategoryEditViewModel { Name = "Nhóm mới" };
        if (allowed)
            Assert.True((await service.SaveAsync(input, role, default)).Succeeded);
        else
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.SaveAsync(input, role, default));
        Assert.Equal(allowed, await db.EquipmentCategories.AnyAsync(item => item.Name == "Nhóm mới"));
    }

    [Fact]
    public async Task EquipmentCategories_NormalizeRenameAndProtectConcurrentChanges()
    {
        var service = new EquipmentCategoryService(db);
        Assert.True((await service.SaveAsync(new() { Name = "  Nhóm   thử  " }, "Admin", default)).Succeeded);
        Assert.False((await service.SaveAsync(new() { Name = "nhóm thử" }, "Admin", default)).Succeeded);
        var group = await db.EquipmentCategories.SingleAsync(item => item.Name == "Nhóm thử");
        equipment.Category = "NHÓM   THỬ";
        await db.SaveChangesAsync();
        var stamp = group.ConcurrencyStamp;
        var edit = new EquipmentCategoryEditViewModel { Id = group.Id, Name = "Nhóm đổi",
            ConcurrencyStamp = stamp, IsActive = true };
        Assert.True((await service.SaveAsync(edit, "Admin", default)).Succeeded);
        Assert.Equal("Nhóm đổi", (await db.Equipment.AsNoTracking().SingleAsync(item => item.Id == equipment.Id)).Category);
        Assert.True(await db.EquipmentAuditLogs.AnyAsync(item => item.EquipmentId == equipment.Id && item.Action == "CategoryChanged"));
        Assert.False((await service.ToggleAsync(group.Id, stamp, "Admin", default)).Succeeded);
        Assert.True((await service.ToggleAsync(group.Id, group.ConcurrencyStamp, "Admin", default)).Succeeded);
        Assert.False((await db.EquipmentCategories.AsNoTracking().SingleAsync(item => item.Id == group.Id)).IsActive);
    }

    [Theory]
    [InlineData("Admin", true)]
    [InlineData("Project Director", true)]
    [InlineData("Project Manager", true)]
    [InlineData("Site Manager", true)]
    [InlineData("Supervising Engineer", false)]
    [InlineData("Worker", false)]
    [InlineData("Materials Staff", true)]
    [InlineData("Client Representative", false)]
    public async Task Assign_EnforcesEightRoleMatrix(string role, bool permitted)
    {
        var result = await Service().AssignAsync(Assignment(first.Id), await Actor(role));
        Assert.Equal(permitted, result.Succeeded);
        Assert.Equal(!permitted, result.Forbidden);
        Assert.Equal(permitted ? 1 : 0, await db.EquipmentAssignments.CountAsync());
    }

    [Theory]
    [InlineData("Project Manager")]
    [InlineData("Site Manager")]
    [InlineData("Materials Staff")]
    public async Task Assign_RejectsProjectOutsideScope(string role)
    {
        var model = Assignment(second.Id);
        model.TaskId = null;
        var result = await Service().AssignAsync(model, await Actor(role));
        Assert.True(result.Forbidden);
        Assert.Empty(await db.EquipmentAssignments.ToListAsync());
    }

    [Theory]
    [InlineData(ProjectStatus.Completed, false)]
    [InlineData(ProjectStatus.Cancelled, false)]
    [InlineData(ProjectStatus.InProgress, true)]
    public async Task Assign_RejectsClosedOrArchivedProjects(ProjectStatus status, bool archived)
    {
        first.Status = status;
        first.IsArchived = archived;
        await db.SaveChangesAsync();
        var result = await Service().AssignAsync(Assignment(first.Id), await Actor("Admin"));
        Assert.False(result.Succeeded);
        Assert.Empty(await db.EquipmentAssignments.ToListAsync());
    }

    [Theory]
    [InlineData(EquipmentStatus.Maintenance)]
    [InlineData(EquipmentStatus.Damaged)]
    [InlineData(EquipmentStatus.Lost)]
    [InlineData(EquipmentStatus.Decommissioned)]
    public async Task Assign_RejectsUnavailableEquipment(EquipmentStatus status)
    {
        equipment.Status = status;
        await db.SaveChangesAsync();
        Assert.False((await Service().AssignAsync(Assignment(first.Id), await Actor("Admin"))).Succeeded);
    }

    [Fact]
    public async Task Assign_RejectsCancelledTaskAndInactiveEmployee()
    {
        var actor = await Actor("Admin");
        task.Status = WorkStatus.Cancelled;
        await db.SaveChangesAsync();
        Assert.False((await Service().AssignAsync(Assignment(first.Id), actor)).Succeeded);
        task.Status = WorkStatus.InProgress;
        db.Employees.Add(new Employee { EmployeeCode = "RETIRED", UserId = "Worker", IsActive = false });
        await db.SaveChangesAsync();
        Assert.False((await Service().AssignAsync(Assignment(first.Id), actor)).Succeeded);
        Assert.Empty(await db.EquipmentAssignments.ToListAsync());
    }

    [Theory]
    [InlineData(EquipmentCondition.Good, false, EquipmentStatus.Available)]
    [InlineData(EquipmentCondition.Good, true, EquipmentStatus.Maintenance)]
    [InlineData(EquipmentCondition.NeedsMaintenance, false, EquipmentStatus.Maintenance)]
    [InlineData(EquipmentCondition.Damaged, false, EquipmentStatus.Damaged)]
    [InlineData(EquipmentCondition.MissingParts, false, EquipmentStatus.Damaged)]
    public async Task Return_PreservesHistoryAndMapsCondition(EquipmentCondition condition, bool maintenance, EquipmentStatus expected)
    {
        var service = Service();
        var actor = await Actor("Admin");
        var assigned = await service.AssignAsync(Assignment(first.Id), actor);
        Assert.True(assigned.Succeeded, assigned.Error);
        first.Status = ProjectStatus.Completed;
        await db.SaveChangesAsync();
        var returned = await service.ReturnAsync(new EquipmentReturnViewModel
        {
            AssignmentId = assigned.Value, ReturnCondition = condition, SendToMaintenance = maintenance,
            ReturnNotes = "Kết quả thu hồi"
        }, actor);
        Assert.True(returned.Succeeded, returned.Error);
        var assignment = await db.EquipmentAssignments.SingleAsync();
        Assert.NotNull(assignment.ReturnedAt);
        Assert.Equal("Admin", assignment.ReturnedById);
        Assert.Equal(condition, assignment.ReturnCondition);
        Assert.Equal(expected, equipment.Status);
        Assert.Contains(await db.EquipmentAuditLogs.ToListAsync(), a => a.Action == "Returned");
        Assert.False((await service.ReturnAsync(new EquipmentReturnViewModel
            { AssignmentId = assignment.Id, ReturnCondition = condition }, actor)).Succeeded);
    }

    [Fact]
    public async Task Save_RejectsNormalizedDuplicatesAndChangingOpenAssignment()
    {
        var actor = await Actor("Admin");
        var duplicate = await Service().SaveAsync(new EquipmentEditViewModel
            { EquipmentCode = " eq-1 ", Name = "Khác" }, actor);
        Assert.False(duplicate.Succeeded);
        Assert.True((await Service().AssignAsync(Assignment(first.Id), actor)).Succeeded);
        var result = await Service().SaveAsync(new EquipmentEditViewModel
        {
            Id = equipment.Id, EquipmentCode = equipment.EquipmentCode, Name = equipment.Name,
            Status = EquipmentStatus.Maintenance, IsActive = true, ConcurrencyStamp = equipment.ConcurrencyStamp
        }, actor);
        Assert.False(result.Succeeded);
        Assert.Equal(EquipmentStatus.InUse, equipment.Status);
    }

    [Fact]
    public async Task Maintenance_RequiresScopedProjectAndRecordsRepairAndAudit()
    {
        var service = Service();
        var admin = await Actor("Admin");
        var assigned = await service.AssignAsync(Assignment(first.Id), admin);
        Assert.True(assigned.Succeeded, assigned.Error);
        Assert.True((await service.ReturnAsync(new EquipmentReturnViewModel
            { AssignmentId = assigned.Value, ReturnCondition = EquipmentCondition.Damaged }, admin)).Succeeded);
        var model = new EquipmentMaintenanceViewModel
        {
            EquipmentId = equipment.Id, ProjectId = second.Id, MaintenanceType = "Repair",
            PerformedAt = DateTime.Today, CompletedAt = DateTime.Today, StatusAfter = EquipmentStatus.Available
        };
        var manager = await Actor("Project Manager");
        Assert.True((await service.LogMaintenanceAsync(model, manager)).Forbidden);
        model.ProjectId = first.Id;
        var repaired = await service.LogMaintenanceAsync(model, manager);
        Assert.True(repaired.Succeeded, repaired.Error);
        Assert.Equal(EquipmentStatus.Available, equipment.Status);
        Assert.Equal(first.Id, (await db.EquipmentMaintenanceLogs.SingleAsync()).ProjectId);
        Assert.Contains(await db.EquipmentAuditLogs.ToListAsync(),
            log => log.Action == "MaintenanceLogged" && log.ProjectId == first.Id);
        Assert.Contains(await db.EquipmentAuditLogs.ToListAsync(),
            log => log.Action == "StatusChanged" && log.ProjectId == first.Id);
    }

    [Fact]
    public async Task ScopedEdit_ChangesOnlyNotesAndRejectsDecommissionRecovery()
    {
        var service = Service();
        var admin = await Actor("Admin");
        var assigned = await service.AssignAsync(Assignment(first.Id), admin);
        Assert.True(assigned.Succeeded, assigned.Error);
        Assert.True((await service.ReturnAsync(new EquipmentReturnViewModel
            { AssignmentId = assigned.Value, ReturnCondition = EquipmentCondition.Good }, admin)).Succeeded);
        var model = new EquipmentEditViewModel
        {
            Id = equipment.Id, EquipmentCode = equipment.EquipmentCode, Name = "Giả mạo",
            Notes = "Ghi chú hiện trường", Status = EquipmentStatus.Lost, IsActive = false,
            ConcurrencyStamp = equipment.ConcurrencyStamp
        };
        Assert.True((await service.SaveAsync(model, await Actor("Site Manager"))).Succeeded);
        Assert.Equal("Máy", equipment.Name);
        Assert.Equal(EquipmentStatus.Available, equipment.Status);
        Assert.True(equipment.IsActive);
        Assert.Equal("Ghi chú hiện trường", equipment.Notes);
        model.Name = equipment.Name;
        model.Status = EquipmentStatus.Decommissioned;
        model.IsActive = true;
        model.ConcurrencyStamp = equipment.ConcurrencyStamp;
        Assert.True((await service.SaveAsync(model, admin)).Succeeded);
        model.Status = EquipmentStatus.Damaged;
        model.ConcurrencyStamp = equipment.ConcurrencyStamp;
        Assert.False((await service.SaveAsync(model, admin)).Succeeded);
    }

    [Fact]
    public async Task ActorContext_IsRecheckedAgainstCurrentIdentityRoles()
    {
        var worker = await Actor("Worker");
        var forged = worker with { Roles = new HashSet<string> { "Admin" }, HasGlobalScope = true };
        var result = await Service().AssignAsync(Assignment(first.Id), forged);
        Assert.True(result.Forbidden);
        Assert.Empty(await db.EquipmentAssignments.ToListAsync());
    }

    [Fact]
    public async Task ClientWithAdminRole_CannotManageCatalogAndRemainsWithinMatchingClientMembership()
    {
        db.UserRoles.Add(new IdentityUserRole<string> { UserId = "Client Representative", RoleId = "Admin" });
        await db.SaveChangesAsync();
        var service = Service();
        var admin = await Actor("Admin");
        var firstHandover = await service.AssignAsync(Assignment(first.Id), admin);
        Assert.True(firstHandover.Succeeded, firstHandover.Error);
        Assert.True((await service.ReturnAsync(new EquipmentReturnViewModel
            { AssignmentId = firstHandover.Value, ReturnCondition = EquipmentCondition.Good }, admin)).Succeeded);

        var actor = await Actor("Client Representative");
        var index = await service.GetIndexAsync(actor);
        Assert.False(index.CanCreate);
        Assert.False(index.CanManageCatalog);
        Assert.True((await service.SaveAsync(new EquipmentEditViewModel
            { EquipmentCode = "NEW", Name = "New" }, actor)).Forbidden);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.GetEditAsync(equipment.Id, actor));
        var outside = Assignment(second.Id);
        outside.TaskId = null;
        Assert.True((await service.AssignAsync(outside, actor)).Forbidden);
        Assert.True((await service.AssignAsync(Assignment(first.Id), actor)).Succeeded);

        var user = await db.Users.SingleAsync(u => u.Id == actor.UserId);
        user.OrganizationName = "Other client";
        await db.SaveChangesAsync();
        Assert.Empty((await service.GetIndexAsync(actor)).Equipment);
    }

    [Theory]
    [InlineData("Admin", true)]
    [InlineData("Project Director", true)]
    [InlineData("Project Manager", true)]
    [InlineData("Site Manager", true)]
    [InlineData("Supervising Engineer", true)]
    [InlineData("Worker", false)]
    [InlineData("Materials Staff", true)]
    [InlineData("Client Representative", false)]
    public async Task Maintenance_EnforcesEightRoleMatrix(string role, bool permitted)
    {
        var service = Service();
        var admin = await Actor("Admin");
        var handover = await service.AssignAsync(Assignment(first.Id), admin);
        Assert.True(handover.Succeeded, handover.Error);
        Assert.True((await service.ReturnAsync(new EquipmentReturnViewModel
            { AssignmentId = handover.Value, ReturnCondition = EquipmentCondition.Good }, admin)).Succeeded);
        var result = await service.LogMaintenanceAsync(new EquipmentMaintenanceViewModel
        {
            EquipmentId = equipment.Id, ProjectId = first.Id, MaintenanceType = "Inspection",
            PerformedAt = DateTime.Today, CompletedAt = DateTime.Today, StatusAfter = EquipmentStatus.Available
        }, await Actor(role));
        Assert.Equal(permitted, result.Succeeded);
        Assert.Equal(!permitted, result.Forbidden);
        Assert.Equal(permitted ? 1 : 0, await db.EquipmentMaintenanceLogs.CountAsync());
    }

    [Fact]
    public async Task ConstructionLog_ValidatesProjectAndPreservesHiddenOutOfScopeLink()
    {
        var service = Service();
        var handover = Assignment(second.Id);
        handover.TaskId = null;
        Assert.True((await service.AssignAsync(handover, await Actor("Admin"))).Succeeded);
        var logs = new ConstructionLogService(db, new TestWebHostEnvironment());
        var model = new ConstructionLogEditViewModel
        {
            ProjectId = second.Id, Weather = "Nắng", WorkPerformed = "Thi công",
            EquipmentId = equipment.Id, EquipmentUsed = "Mô tả cũ"
        };
        Assert.False((await logs.SaveAsync(model, "Project Manager")).Succeeded);
        Assert.True((await logs.SaveAsync(model, "Admin")).Succeeded);
        var saved = await db.ConstructionLogs.SingleAsync();
        model.Id = saved.Id;
        model.EquipmentId = null;
        model.WorkPerformed = "Cập nhật";
        Assert.True((await logs.SaveAsync(model, "Project Manager")).Succeeded);
        Assert.Equal(equipment.Id, saved.EquipmentId);
        Assert.Equal("Mô tả cũ", saved.EquipmentUsed);
        model.ProjectId = first.Id;
        Assert.False((await logs.SaveAsync(model, "Project Manager")).Succeeded);
        model.ProjectId = second.Id;
        model.EquipmentId = equipment.Id;
        Assert.False((await logs.SaveAsync(model, "Project Manager")).Succeeded);
        model.EquipmentId = null;
        Assert.True((await logs.SaveAsync(model, "Admin")).Succeeded);
        Assert.Null(saved.EquipmentId);
    }

    [Fact]
    public async Task ConcurrentAssignments_CreateAtMostOneOpenAssignment()
    {
        var actor = await Actor("Admin");
        await using var firstConnection = new SqliteConnection(connectionString);
        await using var secondConnection = new SqliteConnection(connectionString);
        await firstConnection.OpenAsync();
        await secondConnection.OpenAsync();
        await using var firstDb = Open(firstConnection);
        await using var secondDb = Open(secondConnection);
        var attempts = await Task.WhenAll(
            Task.Run(() => new EquipmentService(firstDb).AssignAsync(Assignment(first.Id), actor)),
            Task.Run(() => new EquipmentService(secondDb).AssignAsync(Assignment(first.Id), actor)));
        Assert.Single(attempts, result => result.Succeeded);
        Assert.Equal(1, await db.EquipmentAssignments.CountAsync(a => a.ReturnedAt == null));
    }

    [Fact]
    public async Task ConcurrentReturns_RecordExactlyOneReturn()
    {
        var actor = await Actor("Admin");
        var handover = await Service().AssignAsync(Assignment(first.Id), actor);
        Assert.True(handover.Succeeded, handover.Error);
        await using var firstConnection = new SqliteConnection(connectionString);
        await using var secondConnection = new SqliteConnection(connectionString);
        await firstConnection.OpenAsync();
        await secondConnection.OpenAsync();
        await using var firstDb = Open(firstConnection);
        await using var secondDb = Open(secondConnection);
        var model = new EquipmentReturnViewModel
            { AssignmentId = handover.Value, ReturnCondition = EquipmentCondition.Good };
        var attempts = await Task.WhenAll(
            Task.Run(() => new EquipmentService(firstDb).ReturnAsync(model, actor)),
            Task.Run(() => new EquipmentService(secondDb).ReturnAsync(model, actor)));
        Assert.Single(attempts, result => result.Succeeded);
        Assert.NotNull((await db.EquipmentAssignments.AsNoTracking().SingleAsync()).ReturnedAt);
        Assert.Equal(1, await db.EquipmentAuditLogs.CountAsync(a => a.Action == "Returned"));
    }

    private EquipmentService Service() => new(db);
    private async Task<EquipmentActorContext> Actor(string role) =>
        await EquipmentActorContext.LoadAsync(db, role) ?? throw new InvalidOperationException();
    private EquipmentAssignmentViewModel Assignment(int projectId) => new()
    {
        EquipmentId = equipment.Id, ProjectId = projectId, TaskId = task.Id,
        AssignedToId = "Worker", HandoverCondition = EquipmentCondition.Good
    };
    private static ApplicationDbContext Open(SqliteConnection connection) =>
        new(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options);

    private sealed class TestWebHostEnvironment : IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = "Tests";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string WebRootPath { get; set; } = Path.GetTempPath();
        public string EnvironmentName { get; set; } = "Development";
        public string ContentRootPath { get; set; } = Path.GetTempPath();
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
