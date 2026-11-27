using ConstructionProjectManagement.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using Task = System.Threading.Tasks.Task;

namespace WbsUi.Tests;

public sealed class Task09UiTests(WbsUiFixture fixture) : IClassFixture<WbsUiFixture>
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Search_IndependentlyFiltersBothTablesAndPreservesGroup(bool filtered)
    {
        var marker = "T09-SEARCH-" + Guid.NewGuid().ToString("N")[..8];
        var category = "[TASK09] Nhóm & " + marker;
        var firstCode = marker + "-ONE";
        var secondCode = marker + "-TWO";
        await using (var db = fixture.OpenDb())
        {
            var admin = await db.Users.SingleAsync(user => user.Email == fixture.Emails["Admin"]);
            var firstUser = new ApplicationUser { UserName = marker + "-user1", FullName = marker + " Người Một", IsActive = true };
            var secondUser = new ApplicationUser { UserName = marker + "-user2", FullName = marker + " Người Hai", IsActive = true };
            var first = new Equipment { EquipmentCode = firstCode, Name = "Máy Alpha " + marker, Category = category, Status = EquipmentStatus.InUse };
            var second = new Equipment { EquipmentCode = secondCode, Name = "Máy Beta " + marker, Category = category, Status = EquipmentStatus.InUse };
            db.AddRange(firstUser, secondUser, first, second);
            await db.SaveChangesAsync();
            db.EquipmentAssignments.AddRange(
                new EquipmentAssignment { EquipmentId = first.Id, ProjectId = fixture.ActiveId, AssignedToId = firstUser.Id, HandedOverById = admin.Id, HandedOverAt = new DateTime(2026, 1, 13, 5, 0, 0, DateTimeKind.Utc) },
                new EquipmentAssignment { EquipmentId = second.Id, ProjectId = fixture.OutsideId, AssignedToId = secondUser.Id, HandedOverById = admin.Id, HandedOverAt = new DateTime(2024, 1, 13, 5, 0, 0, DateTimeKind.Utc) });
            await db.SaveChangesAsync();
        }

        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Admin");
        var url = fixture.BaseUrl + "/Equipment" + (filtered ? "?group=" + Uri.EscapeDataString(category) : "");
        await page.GotoAsync(url);
        var mainSearch = page.Locator("#equipment-search");
        var assignmentSearch = page.Locator("#assignment-search");
        var firstMain = page.Locator("#equipment-rows tr[data-search-row]").Filter(new() { HasText = firstCode });
        var secondMain = page.Locator("#equipment-rows tr[data-search-row]").Filter(new() { HasText = secondCode });
        var firstAssignment = page.Locator("#assignment-rows tr[data-search-row]").Filter(new() { HasText = firstCode });
        var secondAssignment = page.Locator("#assignment-rows tr[data-search-row]").Filter(new() { HasText = secondCode });

        await mainSearch.FillAsync(firstCode.ToLowerInvariant());
        Assert.True(await firstMain.IsVisibleAsync());
        Assert.False(await secondMain.IsVisibleAsync());
        Assert.True(await secondAssignment.IsVisibleAsync());
        await mainSearch.FillAsync("máy beta");
        Assert.True(await secondMain.IsVisibleAsync());
        Assert.False(await firstMain.IsVisibleAsync());
        await mainSearch.FillAsync(category);
        Assert.True(await firstMain.IsVisibleAsync());
        Assert.True(await secondMain.IsVisibleAsync());
        await mainSearch.FillAsync("đang sử dụng");
        Assert.True(await firstMain.IsVisibleAsync());

        await assignmentSearch.FillAsync("UI-OUTSIDE");
        Assert.False(await firstAssignment.IsVisibleAsync());
        Assert.True(await secondAssignment.IsVisibleAsync());
        Assert.True(await firstMain.IsVisibleAsync());
        Assert.Equal(1, await secondAssignment.GetByRole(AriaRole.Link, new() { Name = "Thu hồi" }).CountAsync());
        await assignmentSearch.FillAsync(marker + " người một");
        Assert.True(await firstAssignment.IsVisibleAsync());
        Assert.False(await secondAssignment.IsVisibleAsync());
        await assignmentSearch.FillAsync("2024");
        Assert.True(await secondAssignment.IsVisibleAsync());
        Assert.False(await firstAssignment.IsVisibleAsync());
        await assignmentSearch.FillAsync(firstCode);
        Assert.True(await firstAssignment.IsVisibleAsync());
        Assert.False(await secondAssignment.IsVisibleAsync());
        await assignmentSearch.FillAsync("không-có-kết-quả-" + marker);
        Assert.True(await page.Locator("#assignment-rows [data-empty-row]").IsVisibleAsync());
        Assert.True(await firstMain.IsVisibleAsync());

        await page.GetByRole(AriaRole.Button, new() { Name = "Xóa tìm kiếm thiết bị đang sử dụng" }).ClickAsync();
        Assert.Equal("", await assignmentSearch.InputValueAsync());
        Assert.True(await firstAssignment.IsVisibleAsync());
        Assert.True(await secondAssignment.IsVisibleAsync());
        await mainSearch.FillAsync("không-có-kết-quả-" + marker);
        Assert.True(await page.Locator("#equipment-rows [data-empty-row]").IsVisibleAsync());
        Assert.True(await firstAssignment.IsVisibleAsync());
        await page.GetByRole(AriaRole.Button, new() { Name = "Xóa tìm kiếm thiết bị", Exact = true }).ClickAsync();
        Assert.True(await firstMain.IsVisibleAsync());
        Assert.Equal(url, page.Url);
        Assert.Equal(filtered ? 1 : 0, await page.Locator("main .alert-info").CountAsync());
    }

    [Fact]
    public async Task Groups_DistinguishStoredUngroupedNameFromEmptyCategory()
    {
        var marker = "T09-UNGROUPED-" + Guid.NewGuid().ToString("N")[..8];
        await using (var db = fixture.OpenDb())
        {
            db.Equipment.AddRange(
                new Equipment { EquipmentCode = marker + "-EMPTY", Name = "Chưa có nhóm" },
                new Equipment { EquipmentCode = marker + "-TEXT", Name = "Giá trị cũ", Category = "Chưa phân nhóm" },
                new Equipment { EquipmentCode = marker + "-OTHER", Name = "Dữ liệu khác", Category = "6" });
            await db.SaveChangesAsync();
        }
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Admin");
        await page.GotoAsync(fixture.BaseUrl + "/Equipment/Groups");
        var standard = page.GetByRole(AriaRole.Link, new() { Name = "Máy trộn & bê tông", Exact = true });
        Assert.Contains("Nhóm chuẩn", await standard.Locator("xpath=ancestor::tr").InnerTextAsync());
        var other = page.GetByRole(AriaRole.Link, new() { Name = "6", Exact = true });
        Assert.Contains("Dữ liệu / Khác", await other.Locator("xpath=ancestor::tr").InnerTextAsync());
        var stored = page.GetByRole(AriaRole.Link, new() { Name = "Chưa phân nhóm (giá trị dữ liệu)", Exact = true });
        Assert.Contains("Chưa phân loại", await stored.Locator("xpath=ancestor::tr").InnerTextAsync());
        await stored.ClickAsync();
        Assert.Contains("group=", page.Url);
        var contents = await page.Locator("#equipment-rows").InnerTextAsync();
        Assert.Contains(marker + "-TEXT", contents);
        Assert.DoesNotContain(marker + "-EMPTY", contents);

        await page.GotoAsync(fixture.BaseUrl + "/Equipment/Groups");
        await page.GetByRole(AriaRole.Link, new() { Name = "Chưa phân nhóm", Exact = true }).ClickAsync();
        contents = await page.Locator("#equipment-rows").InnerTextAsync();
        Assert.Contains(marker + "-EMPTY", contents);
        Assert.DoesNotContain(marker + "-TEXT", contents);

        await page.GotoAsync(fixture.BaseUrl + "/Equipment?category=" + Uri.EscapeDataString("Chưa phân nhóm"));
        contents = await page.Locator("#equipment-rows").InnerTextAsync();
        Assert.Contains(marker + "-TEXT", contents);
        Assert.DoesNotContain(marker + "-EMPTY", contents);
    }

    [Fact]
    public async Task Search_ShowsEmptyMessagesForEmptyGroup()
    {
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Admin");
        await page.GotoAsync(fixture.BaseUrl + "/Equipment?group=empty-" + Guid.NewGuid().ToString("N"));
        Assert.True(await page.Locator("#equipment-rows [data-empty-row]").IsVisibleAsync());
        Assert.True(await page.Locator("#assignment-rows [data-empty-row]").IsVisibleAsync());
        await page.Locator("#equipment-search").FillAsync("anything");
        await page.Locator("#assignment-search").FillAsync("anything");
        Assert.True(await page.Locator("#equipment-rows [data-empty-row]").IsVisibleAsync());
        Assert.True(await page.Locator("#assignment-rows [data-empty-row]").IsVisibleAsync());
    }

    [Theory]
    [InlineData("Admin", true)]
    [InlineData("Project Director", true)]
    [InlineData("Project Manager", false)]
    [InlineData("Site Manager", false)]
    [InlineData("Supervising Engineer", false)]
    [InlineData("Worker", false)]
    [InlineData("Materials Staff", true)]
    [InlineData("Client Representative", false)]
    public async Task Groups_CountAndFilterOnlyVisibleEquipment(string role, bool seesAll)
    {
        var marker = "T09-GROUP-" + Guid.NewGuid().ToString("N")[..8];
        var category = "[TASK09] Nhóm & " + marker;
        var privateCategory = marker + "-PRIVATE";
        await using (var db = fixture.OpenDb())
        {
            var worker = await db.Users.SingleAsync(user => user.Email == fixture.Emails["Worker"]);
            var admin = await db.Users.SingleAsync(user => user.Email == fixture.Emails["Admin"]);
            var visible = new Equipment { EquipmentCode = marker + "-IN", Name = "Trong phạm vi", Category = category, Status = EquipmentStatus.InUse };
            var outside = new Equipment { EquipmentCode = marker + "-OUT", Name = "Ngoài phạm vi", Category = category, Status = EquipmentStatus.InUse };
            var privateItem = new Equipment { EquipmentCode = marker + "-PRIVATE", Name = "Nhóm riêng", Category = privateCategory, Status = EquipmentStatus.InUse };
            db.Equipment.AddRange(visible, outside, privateItem);
            await db.SaveChangesAsync();
            db.EquipmentAssignments.AddRange(
                new EquipmentAssignment { EquipmentId = visible.Id, ProjectId = fixture.ActiveId, AssignedToId = worker.Id, HandedOverById = admin.Id },
                new EquipmentAssignment { EquipmentId = outside.Id, ProjectId = fixture.OutsideId, AssignedToId = worker.Id, HandedOverById = admin.Id },
                new EquipmentAssignment { EquipmentId = privateItem.Id, ProjectId = fixture.OutsideId, AssignedToId = worker.Id, HandedOverById = admin.Id });
            await db.SaveChangesAsync();
        }

        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, role);
        await page.GotoAsync(fixture.BaseUrl + "/Equipment");
        await page.GetByRole(AriaRole.Link, new() { Name = "Nhóm thiết bị", Exact = true }).ClickAsync();
        var row = page.GetByRole(AriaRole.Row).Filter(new() { HasText = category });
        Assert.Equal(seesAll ? "2" : "1", (await row.Locator("td").Nth(1).InnerTextAsync()).Trim());
        Assert.Equal(seesAll ? 1 : 0, await page.GetByRole(AriaRole.Link, new() { Name = privateCategory, Exact = true }).CountAsync());
        Assert.Equal(1, await page.GetByRole(AriaRole.Link, new() { Name = "Máy trộn & bê tông", Exact = true }).CountAsync());

        await page.GetByRole(AriaRole.Link, new() { Name = category, Exact = true }).ClickAsync();
        var tables = page.Locator("main table");
        Assert.Contains(category, await page.Locator("main .alert-info").InnerTextAsync());
        Assert.Contains(marker + "-IN", await tables.Nth(0).InnerTextAsync());
        Assert.Equal(seesAll, (await tables.Nth(0).InnerTextAsync()).Contains(marker + "-OUT"));
        Assert.DoesNotContain(marker + "-PRIVATE", await tables.Nth(0).InnerTextAsync());
        Assert.DoesNotContain(marker + "-PRIVATE", await tables.Nth(1).InnerTextAsync());
        Assert.Equal(role is "Admin" or "Project Director",
            (await tables.Nth(1).InnerTextAsync()).Contains(marker + "-OUT"));
        await page.GetByRole(AriaRole.Link, new() { Name = "Xem tất cả thiết bị" }).ClickAsync();
        Assert.Equal(0, await page.Locator("main .alert-info").CountAsync());
        await page.GotoAsync(fixture.BaseUrl + "/Equipment?category=" + Uri.EscapeDataString(privateCategory));
        Assert.Equal(seesAll, (await page.Locator("main table").First.InnerTextAsync()).Contains(marker + "-PRIVATE"));
    }

    [Fact]
    public async Task CategoryForms_PreserveLegacyValueAndSaveStandardSelection()
    {
        var marker = "T09-FORM-" + Guid.NewGuid().ToString("N")[..8];
        var legacy = "[TASK09] Thiết bị " + marker;
        int id;
        await using (var db = fixture.OpenDb())
        {
            var item = new Equipment { EquipmentCode = marker, Name = "Thiết bị cũ", Category = legacy };
            db.Equipment.Add(item);
            await db.SaveChangesAsync();
            id = item.Id;
        }

        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Admin");
        await page.GotoAsync($"{fixture.BaseUrl}/Equipment/Edit/{id}");
        Assert.Equal(legacy, await page.Locator("select[name=Category]").InputValueAsync());
        await page.Locator("form[action*='/Equipment/Edit']").EvaluateAsync("form => form.noValidate = true");
        await page.Locator("#Name").FillAsync("");
        await page.GetByRole(AriaRole.Button, new() { Name = "Lưu", Exact = true }).ClickAsync();
        Assert.Equal(legacy, await page.Locator("select[name=Category]").InputValueAsync());
        Assert.Equal(1, await page.Locator("select[name=Category] option").Filter(new() { HasText = "Máy trộn & bê tông" }).CountAsync());
        await page.Locator("#Name").FillAsync("Thiết bị cũ đã sửa");
        await page.GetByRole(AriaRole.Button, new() { Name = "Lưu", Exact = true }).ClickAsync();
        await page.WaitForURLAsync(url => url.EndsWith("/Equipment", StringComparison.Ordinal));

        await page.GotoAsync(fixture.BaseUrl + "/Equipment/Create");
        Assert.Equal(1, await page.Locator("select[name=Category] option").Filter(new() { HasText = legacy }).CountAsync());
        await page.Locator("#EquipmentCode").FillAsync(marker + "-NEW");
        await page.Locator("#Name").FillAsync("Thiết bị mới");
        await page.Locator("select[name=Category]").SelectOptionAsync(new SelectOptionValue { Label = "Máy trộn & bê tông" });
        await page.GetByRole(AriaRole.Button, new() { Name = "Lưu", Exact = true }).ClickAsync();
        await page.WaitForURLAsync(url => url.EndsWith("/Equipment", StringComparison.Ordinal));

        await using var verify = fixture.OpenDb();
        Assert.Equal(legacy, (await verify.Equipment.SingleAsync(item => item.Id == id)).Category);
        Assert.Equal("Máy trộn & bê tông", (await verify.Equipment.SingleAsync(item => item.EquipmentCode == (marker + "-NEW").ToUpperInvariant())).Category);
    }

    [Fact]
    public async Task Groups_UngroupedLinkFiltersNullAndWhitespaceCategories()
    {
        var marker = "T09-EMPTY-" + Guid.NewGuid().ToString("N")[..8];
        await using (var db = fixture.OpenDb())
        {
            db.Equipment.AddRange(
                new Equipment { EquipmentCode = marker + "-NULL", Name = "Chưa có nhóm" },
                new Equipment { EquipmentCode = marker + "-SPACE", Name = "Nhóm trắng", Category = " " },
                new Equipment { EquipmentCode = marker + "-GROUP", Name = "Có nhóm", Category = marker });
            await db.SaveChangesAsync();
        }
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Admin");
        await page.GotoAsync(fixture.BaseUrl + "/Equipment/Groups");
        await page.GetByRole(AriaRole.Link, new() { Name = "Chưa phân nhóm", Exact = true }).ClickAsync();
        var table = await page.Locator("main table").First.InnerTextAsync();
        Assert.Contains(marker + "-NULL", table);
        Assert.Contains(marker + "-SPACE", table);
        Assert.DoesNotContain(marker + "-GROUP", table);
        Assert.Contains("Chưa phân nhóm", await page.Locator("main .alert-info").InnerTextAsync());
    }

    [Theory]
    [InlineData("Admin", true, true)]
    [InlineData("Project Director", true, true)]
    [InlineData("Project Manager", false, true)]
    [InlineData("Site Manager", false, true)]
    [InlineData("Supervising Engineer", false, false)]
    [InlineData("Worker", false, false)]
    [InlineData("Materials Staff", true, true)]
    [InlineData("Client Representative", false, false)]
    public async Task EightRoles_ControlsAndDirectPostsEnforcePermissions(string role, bool catalog, bool assign)
    {
        int freeId, assignmentId;
        string workerId;
        var marker = "T09-" + Guid.NewGuid().ToString("N")[..10];
        await using (var db = fixture.OpenDb())
        {
            workerId = (await db.Users.SingleAsync(user => user.Email == fixture.Emails["Worker"])).Id;
            var adminId = (await db.Users.SingleAsync(user => user.Email == fixture.Emails["Admin"])).Id;
            var free = new Equipment { EquipmentCode = marker + "-FREE", Name = "Thiết bị mới" };
            var inUse = new Equipment { EquipmentCode = marker + "-USED", Name = "Thiết bị đang giao", Status = EquipmentStatus.InUse };
            db.Equipment.AddRange(free, inUse);
            await db.SaveChangesAsync();
            freeId = free.Id;
            var handover = new EquipmentAssignment
            {
                EquipmentId = inUse.Id, ProjectId = fixture.ActiveId,
                AssignedToId = workerId, HandedOverById = adminId, HandoverCondition = EquipmentCondition.Good
            };
            db.EquipmentAssignments.Add(handover);
            await db.SaveChangesAsync();
            assignmentId = handover.Id;
        }
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, role);
        await page.GotoAsync(fixture.BaseUrl + "/Equipment");
        Assert.Equal(catalog ? 1 : 0, await page.GetByRole(AriaRole.Link, new() { Name = "Thêm thiết bị" }).CountAsync());
        Assert.Equal(assign ? 1 : 0, await page.GetByRole(AriaRole.Link, new() { Name = "Bàn giao", Exact = true }).CountAsync());
        var token = await page.Locator("form[action*='/Account/Logout'] input[name='__RequestVerificationToken']").InputValueAsync();
        var create = await Post(context, "/Equipment/Create", token, new()
        {
            ["EquipmentCode"] = marker + "-NEW", ["Name"] = "Thiết bị", ["Status"] = "0", ["IsActive"] = "true"
        });
        Assert.Equal(catalog ? 302 : 403, create.Status);
        var handoverResult = await Post(context, "/Equipment/Assign", token, new()
        {
            ["EquipmentId"] = freeId.ToString(), ["ProjectId"] = fixture.ActiveId.ToString(),
            ["AssignedToId"] = workerId, ["HandoverCondition"] = "0"
        });
        Assert.Equal(assign ? 302 : 403, handoverResult.Status);
        var returnPage = await context.APIRequest.GetAsync(
            $"{fixture.BaseUrl}/Equipment/Return/{assignmentId}", new() { MaxRedirects = 0 });
        Assert.Equal(assign ? 200 : 403, returnPage.Status);
    }

    [Theory]
    [InlineData("Project Manager")]
    [InlineData("Site Manager")]
    [InlineData("Materials Staff")]
    public async Task DirectAssign_RejectsOutOfScopeProject(string role)
    {
        var marker = "T09-SCOPE-" + Guid.NewGuid().ToString("N")[..8];
        int equipmentId;
        string workerId;
        await using (var db = fixture.OpenDb())
        {
            workerId = (await db.Users.SingleAsync(user => user.Email == fixture.Emails["Worker"])).Id;
            var item = new Equipment { EquipmentCode = marker, Name = "Thiết bị" };
            db.Equipment.Add(item);
            await db.SaveChangesAsync();
            equipmentId = item.Id;
        }
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, role);
        var token = await page.Locator("form[action*='/Account/Logout'] input[name='__RequestVerificationToken']").InputValueAsync();
        var response = await Post(context, "/Equipment/Assign", token, new()
        {
            ["EquipmentId"] = equipmentId.ToString(), ["ProjectId"] = fixture.OutsideId.ToString(),
            ["AssignedToId"] = workerId, ["HandoverCondition"] = "0"
        });
        Assert.Equal(403, response.Status);
        await using var verify = fixture.OpenDb();
        Assert.False(await verify.EquipmentAssignments.AnyAsync(assignment => assignment.EquipmentId == equipmentId));
    }

    [Fact]
    public async Task EndMembership_OutsideEquipmentScope_PreservesProjectPermissionAndShowsGenericWarning()
    {
        int memberId, equipmentId;
        var code = "T09-PRIVATE-" + Guid.NewGuid().ToString("N")[..8];
        await using (var db = fixture.OpenDb())
        {
            var admin = await db.Users.SingleAsync(user => user.Email == fixture.Emails["AdminPD"]);
            var worker = await db.Users.SingleAsync(user => user.Email == fixture.Emails["Worker"]);
            var clientRole = await db.Roles.SingleAsync(role => role.Name == "Client Representative");
            db.UserRoles.Add(new IdentityUserRole<string> { UserId = admin.Id, RoleId = clientRole.Id });
            var member = new ProjectMember { ProjectId = fixture.OutsideId, UserId = worker.Id, IsActive = true };
            var item = new Equipment { EquipmentCode = code, Name = "Private equipment", Status = EquipmentStatus.InUse };
            db.AddRange(member, item);
            await db.SaveChangesAsync();
            memberId = member.Id;
            equipmentId = item.Id;
            db.EquipmentAssignments.Add(new EquipmentAssignment
            {
                EquipmentId = item.Id, ProjectId = fixture.OutsideId, AssignedToId = worker.Id,
                HandedOverById = admin.Id, HandoverCondition = EquipmentCondition.Good
            });
            await db.SaveChangesAsync();
        }
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "AdminPD");
        var token = await page.Locator("form[action*='/Account/Logout'] input[name='__RequestVerificationToken']").InputValueAsync();
        var response = await Post(context, "/ProjectMembers/EndMembership", token, new()
        {
            ["projectId"] = fixture.OutsideId.ToString(), ["memberId"] = memberId.ToString()
        });
        Assert.Equal(200, response.Status);
        var body = await response.TextAsync();
        Assert.Contains("thiết bị chưa thu hồi", body);
        Assert.DoesNotContain(code, body);
        Assert.DoesNotContain("(1)", body);
        await using var verify = fixture.OpenDb();
        Assert.False((await verify.ProjectMembers.SingleAsync(member => member.Id == memberId)).IsActive);
        Assert.True(await verify.EquipmentAssignments.AnyAsync(a => a.EquipmentId == equipmentId && a.ReturnedAt == null));
    }

    private Task<IAPIResponse> Post(IBrowserContext context, string path, string token, Dictionary<string, string> values)
    {
        var form = context.APIRequest.CreateFormData();
        form.Append("__RequestVerificationToken", token);
        foreach (var value in values) form.Append(value.Key, value.Value);
        return context.APIRequest.PostAsync(fixture.BaseUrl + path, new() { Form = form, MaxRedirects = 0 });
    }
}
