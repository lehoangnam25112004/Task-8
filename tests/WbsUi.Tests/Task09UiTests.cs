using ConstructionProjectManagement.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using Task = System.Threading.Tasks.Task;

namespace WbsUi.Tests;

public sealed class Task09UiTests(WbsUiFixture fixture) : IClassFixture<WbsUiFixture>
{
    [Fact]
    public async Task EquipmentCategoryNetworkFailureShowsVietnameseError()
    {
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, RoleNames.Admin);
        await page.GotoAsync(fixture.BaseUrl + "/Equipment/Groups");
        await page.RouteAsync("**/Equipment/CreateCategory**", route => route.AbortAsync("failed"));
        await page.GetByRole(AriaRole.Button, new() { Name = "Thêm nhóm thiết bị" }).ClickAsync();
        var notice = page.Locator("#equipment-category-error");
        await Assertions.Expect(notice).ToBeVisibleAsync();
        await Assertions.Expect(notice).ToHaveTextAsync("Không thể xử lý yêu cầu. Vui lòng thử lại.");
        Assert.DoesNotContain("Failed to fetch", await notice.InnerTextAsync());
    }

    [Fact]
    public async Task EquipmentCategoryModal_CancelDoesNotShiftTable()
    {
        await using var context = await fixture.Browser.NewContextAsync(new() { ViewportSize = new() { Width = 1280, Height = 700 } });
        var page = await fixture.LoginAsync(context, "Admin");
        await page.GotoAsync(fixture.BaseUrl + "/Equipment/Groups");
        var table = page.Locator("#equipment-groups");
        var position = await table.EvaluateAsync<double[]>("el => [el.getBoundingClientRect().x, el.getBoundingClientRect().width, el.getBoundingClientRect().y]");
        await page.GetByRole(AriaRole.Button, new() { Name = "Thêm nhóm thiết bị" }).ClickAsync();
        var modal = page.Locator("#equipment-category-modal");
        await modal.Locator("#Name").FillAsync("Không lưu");
        var openPosition = await table.EvaluateAsync<double[]>("el => [el.getBoundingClientRect().x, el.getBoundingClientRect().width, el.getBoundingClientRect().y]");
        for (var index = 0; index < position.Length; index++) Assert.InRange(Math.Abs(openPosition[index] - position[index]), 0, 1);
        await modal.GetByRole(AriaRole.Button, new() { Name = "Hủy", Exact = true }).ClickAsync();
        await modal.WaitForAsync(new() { State = WaitForSelectorState.Hidden });
        var closedPosition = await table.EvaluateAsync<double[]>("el => [el.getBoundingClientRect().x, el.getBoundingClientRect().width, el.getBoundingClientRect().y]");
        for (var index = 0; index < position.Length; index++) Assert.InRange(Math.Abs(closedPosition[index] - position[index]), 0, 1);
        Assert.False(await table.EvaluateAsync<bool>("el => el.matches(':focus-visible')"));
    }

    [Fact]
    public async Task EquipmentCategory_CreateAndUseInEquipmentForms()
    {
        var marker = "EQ-GROUP-" + Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Admin");
        await page.GotoAsync(fixture.BaseUrl + "/Equipment");
        await page.GetByRole(AriaRole.Button, new() { Name = "Thêm nhóm thiết bị" }).ClickAsync();
        var modal = page.Locator("#equipment-category-modal");
        await modal.Locator("#Name").FillAsync(marker);
        var save = modal.GetByRole(AriaRole.Button, new() { Name = "Lưu", Exact = true });
        Assert.True(await save.EvaluateAsync<bool>(@"save => {
            const cancel = save.nextElementSibling;
            return cancel?.textContent.trim() === 'Hủy' &&
                getComputedStyle(save).color === 'rgb(255, 255, 255)' &&
                getComputedStyle(cancel).color === 'rgb(255, 255, 255)' &&
                Math.abs(save.getBoundingClientRect().top - cancel.getBoundingClientRect().top) < 1;
        }"));
        await save.ClickAsync();
        await page.WaitForURLAsync(url => new Uri(url).AbsolutePath == "/Equipment/Groups");
        Assert.Contains(marker, await page.Locator("#equipment-groups").InnerTextAsync());
        await page.GotoAsync(fixture.BaseUrl + "/Equipment/Create");
        Assert.Equal(marker, Assert.Single(await page.Locator("#Category").SelectOptionAsync(marker)));
        await page.Locator("#EquipmentCode").FillAsync(marker);
        await page.Locator("#Name").FillAsync(marker);
        await page.GetByRole(AriaRole.Button, new() { Name = "Lưu", Exact = true }).ClickAsync();
        await page.WaitForURLAsync(url => new Uri(url).AbsolutePath == "/Equipment");
        int id;
        await using (var db = fixture.OpenDb())
            id = (await db.Equipment.SingleAsync(item => item.EquipmentCode == marker)).Id;
        await page.GotoAsync($"{fixture.BaseUrl}/Equipment/Edit/{id}");
        Assert.Equal(marker, await page.Locator("#Category").InputValueAsync());
        await page.GotoAsync($"{fixture.BaseUrl}/Equipment/Groups?groupKeyword={marker}");
        await page.EvaluateAsync("window.equipmentCategorySentinel = 1");
        var row = page.Locator("#equipment-groups tr").Filter(new() { HasText = marker });
        await row.GetByRole(AriaRole.Button, new() { Name = "Ngừng hoạt động" }).ClickAsync();
        await row.GetByRole(AriaRole.Button, new() { Name = "Kích hoạt" }).WaitForAsync();
        Assert.Equal(1, await page.EvaluateAsync<int>("window.equipmentCategorySentinel"));
        await page.GotoAsync(fixture.BaseUrl + "/Equipment/Create");
        Assert.Equal(0, await page.Locator("#Category option").Filter(new() { HasText = marker }).CountAsync());
        await page.GotoAsync($"{fixture.BaseUrl}/Equipment/Edit/{id}");
        Assert.Equal(marker, await page.Locator("#Category").InputValueAsync());
    }

    [Fact]
    public async Task EditMaintenanceAndReturn_CancelKeepsReturnUrlAndCompactButtons()
    {
        int id, assignmentId;
        await using (var db = fixture.OpenDb())
        {
            var worker = await db.Users.SingleAsync(user => user.Email == fixture.Emails["Worker"]);
            var item = new Equipment { EquipmentCode = "CANCEL-" + Guid.NewGuid().ToString("N")[..10], Name = "Máy" };
            db.Equipment.Add(item);
            await db.SaveChangesAsync();
            id = item.Id;
            var assignment = new EquipmentAssignment { EquipmentId = id, ProjectId = fixture.ActiveId, AssignedToId = worker.Id };
            db.EquipmentAssignments.Add(assignment);
            await db.SaveChangesAsync();
            assignmentId = assignment.Id;
        }
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Admin");
        const string back = "/Equipment?equipmentTab=assignments&equipmentKeyword=cancel";
        foreach (var path in new[] { $"/Equipment/Edit/{id}", $"/Equipment/Maintenance/{id}", $"/Equipment/Return/{assignmentId}" })
        {
            await page.GotoAsync(fixture.BaseUrl + path + "?returnUrl=" + Uri.EscapeDataString(back));
            var submit = page.Locator("main form button[type=submit]");
            var cancel = page.GetByRole(AriaRole.Link, new() { Name = "Hủy", Exact = true });
            Assert.Equal(back, await cancel.GetAttributeAsync("href"));
            foreach (var width in new[] { 375, 1440 })
            {
                await page.SetViewportSizeAsync(width, 900);
                Assert.True(await submit.EvaluateAsync<bool>(@"save => {
                    const cancel = save.nextElementSibling;
                    const fits = element => {
                        const style = getComputedStyle(element), range = document.createRange();
                        range.selectNodeContents(element);
                        return style.color === 'rgb(255, 255, 255)' &&
                            style.backgroundColor !== 'rgba(0, 0, 0, 0)' &&
                            Math.abs(element.getBoundingClientRect().width - range.getBoundingClientRect().width -
                                parseFloat(style.paddingLeft) - parseFloat(style.paddingRight) -
                                parseFloat(style.borderLeftWidth) - parseFloat(style.borderRightWidth)) < 2;
                    };
                    return cancel?.textContent.trim() === 'Hủy' && fits(save) && fits(cancel) &&
                        Math.abs(save.getBoundingClientRect().top - cancel.getBoundingClientRect().top) < 1;
                }"));
            }
            await cancel.ClickAsync();
            Assert.EndsWith(back, page.Url);
        }
    }

    [Theory]
    [InlineData("Worker")]
    [InlineData("Client Representative")]
    public async Task EquipmentGroups_DoNotRevealUnrelatedCustomCategories(string role)
    {
        var marker = "PRIVATE-GROUP-" + Guid.NewGuid().ToString("N");
        await using (var db = fixture.OpenDb())
        {
            db.EquipmentCategories.Add(new EquipmentCategory { Name = marker, NormalizedName = marker.ToUpperInvariant() });
            await db.SaveChangesAsync();
        }
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, role);
        await page.GotoAsync(fixture.BaseUrl + "/Equipment/Groups?groupKeyword=" + marker);
        Assert.DoesNotContain(marker, await page.Locator("#equipment-groups").InnerTextAsync());
        await page.GotoAsync(fixture.BaseUrl + "/Equipment");
        Assert.Equal(0, await page.Locator("select[name=equipmentGroup] option").Filter(new() { HasText = marker }).CountAsync());
    }

    [Fact]
    public async Task EquipmentGroupFilter_CombinesSearchAndStatusAndResetsLegacyGroup()
    {
        var marker = "FILTER-" + Guid.NewGuid().ToString("N")[..8];
        var group = marker + "-group";
        await using (var db = fixture.OpenDb())
        {
            for (var i = 0; i < 25; i++)
                db.Equipment.Add(new Equipment { EquipmentCode = $"{marker}-{i:D2}", Name = marker,
                    Category = group, Status = EquipmentStatus.Available });
            db.Equipment.Add(new Equipment { EquipmentCode = marker + "-NONE", Name = marker,
                Category = null, Status = EquipmentStatus.Available });
            db.Equipment.Add(new Equipment { EquipmentCode = marker + "-LITERAL", Name = marker,
                Category = "Chưa phân nhóm", Status = EquipmentStatus.Available });
            await db.SaveChangesAsync();
        }
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Admin");
        await page.SetViewportSizeAsync(1440, 900);
        await page.GotoAsync(fixture.BaseUrl + "/Equipment?group=" + Uri.EscapeDataString(group));
        await page.EvaluateAsync("window.equipmentFilterSentinel = 1");
        var panel = page.Locator("#equipment-list");
        var select = panel.Locator("select[name=equipmentGroup]");
        Assert.Equal("n:" + group, await select.InputValueAsync());
        await select.SelectOptionAsync("u:");
        await panel.Locator("#table-search-equipmentPage").FillAsync(marker);
        await panel.Locator("select[name=equipmentStatus]").SelectOptionAsync("Available");
        Assert.DoesNotContain("equipmentGroup=", page.Url);
        await panel.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("equipmentGroup=u%3A", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(marker + "-NONE", await panel.Locator("#equipment-rows").InnerTextAsync());
        Assert.DoesNotContain(marker + "-LITERAL", await panel.Locator("#equipment-rows").InnerTextAsync());
        var bar = panel.Locator(".table-search-bar");
        Assert.True(await bar.EvaluateAsync<bool>(@"bar => {
            const controls = [bar.querySelector('input[type=search]'), ...bar.querySelectorAll('select'),
                bar.querySelector('button[type=submit]'), bar.querySelector('.table-search-reset')];
            return controls.every(element => element && Math.abs(element.getBoundingClientRect().top -
                controls[0].getBoundingClientRect().top) < 3);
        }"));
        await select.SelectOptionAsync("n:Chưa phân nhóm");
        await panel.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await page.WaitForFunctionAsync("() => new URL(location.href).searchParams.get('equipmentGroup') === 'n:Chưa phân nhóm'");
        Assert.Contains(marker + "-LITERAL", await panel.Locator("#equipment-rows").InnerTextAsync());
        await select.SelectOptionAsync("n:" + group);
        await panel.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await page.WaitForFunctionAsync("value => new URL(location.href).searchParams.get('equipmentGroup') === value", "n:" + group);
        await panel.Locator(".table-pagination").GetByRole(AriaRole.Link, new() { Name = "2", Exact = true }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("equipmentPage=2", StringComparison.Ordinal));
        Assert.Contains("Hiển thị 21–25", await panel.Locator(".table-pagination").InnerTextAsync());
        Assert.Equal("n:" + group, await select.InputValueAsync());
        await bar.GetByRole(AriaRole.Link, new() { Name = "Xóa lọc" }).ClickAsync();
        await page.WaitForFunctionAsync("() => !new URL(location.href).searchParams.has('group')");
        Assert.Equal("", await select.InputValueAsync());
        Assert.DoesNotContain("equipmentGroup=", page.Url);
        Assert.Equal(1, await page.EvaluateAsync<int>("window.equipmentFilterSentinel"));
    }

    [Fact]
    public async Task EquipmentGroupPage_KeepsActionsAfterSearchAndPagination()
    {
        var marker = "GROUP-PAGE-" + Guid.NewGuid().ToString("N").ToUpperInvariant()[..8];
        await using (var db = fixture.OpenDb())
        {
            for (var i = 0; i < 25; i++)
            {
                var name = $"{marker}-{i:D2}";
                db.EquipmentCategories.Add(new EquipmentCategory { Name = name, NormalizedName = name });
            }
            await db.SaveChangesAsync();
        }
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Admin");
        await page.GotoAsync(fixture.BaseUrl + "/Equipment/Groups");
        await page.Locator("#table-search-groupPage").FillAsync(marker);
        await page.Locator(".table-search-bar button[type=submit]").ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("groupKeyword=" + marker, StringComparison.Ordinal));
        await page.Locator(".table-pagination").GetByRole(AriaRole.Link, new() { Name = "2", Exact = true }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("groupPage=2", StringComparison.Ordinal));
        Assert.Equal(1, await page.GetByRole(AriaRole.Link, new() { Name = "Bàn giao", Exact = true }).CountAsync());
        Assert.Equal(1, await page.GetByRole(AriaRole.Link, new() { Name = "Thêm thiết bị", Exact = true }).CountAsync());
        Assert.Equal(1, await page.GetByRole(AriaRole.Button, new() { Name = "Thêm nhóm thiết bị", Exact = true }).CountAsync());
        await page.GetByRole(AriaRole.Link, new() { Name = "Thêm thiết bị", Exact = true }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Hủy", Exact = true }).ClickAsync();
        Assert.Contains("groupKeyword=" + marker, page.Url);
        Assert.Contains("groupPage=2", page.Url);
    }

    [Theory]
    [InlineData("/Equipment/Create", "Thêm thiết bị", "Lưu", "#EquipmentCode", "equipment", "#equipment-list")]
    [InlineData("/Equipment/Assign", "Bàn giao", "Bàn giao", "#Notes", "assignments", "#equipment-assignments")]
    public async Task CreateAndAssign_CancelWithoutSavingAndReturnToSelectedTab(
        string path, string linkLabel, string saveLabel, string field, string tab, string panel)
    {
        var marker = "EQ-CANCEL-" + Guid.NewGuid().ToString("N")[..8];
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Admin");
        var posts = 0;
        page.Request += (_, request) =>
        {
            if (request.Method == "POST" && new Uri(request.Url).AbsolutePath.Equals(path, StringComparison.OrdinalIgnoreCase))
                Interlocked.Increment(ref posts);
        };

        await page.GotoAsync(fixture.BaseUrl + path);
        var cancel = page.GetByRole(AriaRole.Link, new() { Name = "Hủy", Exact = true });
        Assert.Equal("/Equipment", await cancel.GetAttributeAsync("href"));
        await cancel.ClickAsync();
        await page.WaitForURLAsync(url => new Uri(url).AbsolutePath == "/Equipment");
        Assert.True(await page.Locator("#equipment-list").IsVisibleAsync());

        await page.GotoAsync($"{fixture.BaseUrl}/Equipment?equipmentKeyword={marker}&assignmentKeyword={marker}&equipmentTab={tab}");
        await page.GetByRole(AriaRole.Link, new() { Name = linkLabel, Exact = true }).ClickAsync();
        await page.Locator(field).FillAsync(marker);
        var save = page.GetByRole(AriaRole.Button, new() { Name = saveLabel, Exact = true });
        cancel = page.GetByRole(AriaRole.Link, new() { Name = "Hủy", Exact = true });
        foreach (var width in new[] { 375, 1440 })
        {
            await page.SetViewportSizeAsync(width, 900);
            Assert.True(await save.EvaluateAsync<bool>(@"save => {
                const cancel = save.nextElementSibling;
                const fits = element => {
                    const style = getComputedStyle(element), range = document.createRange();
                    range.selectNodeContents(element);
                    const width = range.getBoundingClientRect().width + parseFloat(style.paddingLeft) +
                        parseFloat(style.paddingRight) + parseFloat(style.borderLeftWidth) + parseFloat(style.borderRightWidth);
                    return Math.abs(element.getBoundingClientRect().width - width) < 2 &&
                        style.color === 'rgb(255, 255, 255)' &&
                        style.backgroundColor !== 'rgba(0, 0, 0, 0)';
                };
                return cancel?.textContent.trim() === 'Hủy' && fits(save) && fits(cancel) &&
                    Math.abs(save.getBoundingClientRect().top - cancel.getBoundingClientRect().top) < 1;
            }"));
        }
        await cancel.ClickAsync();
        await page.WaitForURLAsync(url => new Uri(url).AbsolutePath == "/Equipment");
        Assert.True(await page.Locator(panel).IsVisibleAsync());
        Assert.Contains("equipmentKeyword=" + marker, page.Url);
        Assert.Contains("assignmentKeyword=" + marker, page.Url);
        Assert.Contains("equipmentTab=" + tab, page.Url);
        Assert.Equal("", new Uri(page.Url).Fragment);
        Assert.Equal(0, await page.EvaluateAsync<int>("Math.round(window.scrollY)"));
        Assert.Equal(0, posts);
        Assert.Equal(400, (await context.APIRequest.GetAsync(
            fixture.BaseUrl + path + "?returnUrl=https%3A%2F%2Fexample.com")).Status);
        await using var db = fixture.OpenDb();
        Assert.False(await db.Equipment.AnyAsync(item => item.EquipmentCode == marker));
        Assert.False(await db.EquipmentAssignments.AnyAsync(item => item.Notes == marker));
    }

    [Fact]
    public async Task HistoryTabs_FilterAndPageIndependentlyAndPreserveBackLink()
    {
        var marker = "HIST-TABS-" + Guid.NewGuid().ToString("N")[..8];
        int id;
        string projectCode;
        await using (var db = fixture.OpenDb())
        {
            var worker = await db.Users.SingleAsync(user => user.Email == fixture.Emails["Worker"]);
            projectCode = (await db.Projects.SingleAsync(project => project.Id == fixture.ActiveId)).ProjectCode;
            var item = new Equipment { EquipmentCode = marker, Name = marker };
            db.Equipment.Add(item);
            await db.SaveChangesAsync();
            id = item.Id;
            var now = DateTime.UtcNow;
            for (var i = 0; i < 25; i++)
            {
                db.EquipmentAssignments.Add(new EquipmentAssignment { EquipmentId = id, ProjectId = fixture.ActiveId,
                    AssignedToId = worker.Id, HandedOverAt = now.AddDays(-i - 1), ReturnedAt = now });
                db.EquipmentMaintenanceLogs.Add(new EquipmentMaintenanceLog { EquipmentId = id, ProjectId = fixture.ActiveId,
                    MaintenanceType = "Periodic", PerformedAt = now.AddDays(-i), CompletedAt = now, Notes = marker });
                db.EquipmentAuditLogs.Add(new EquipmentAuditLog { EquipmentId = id, ProjectId = fixture.ActiveId,
                    Action = "Changed", ReasonOrNotes = marker, OccurredAt = now.AddMinutes(-i) });
            }
            db.EquipmentAssignments.Add(new EquipmentAssignment { EquipmentId = id, ProjectId = fixture.ActiveId, AssignedToId = worker.Id });
            db.EquipmentMaintenanceLogs.Add(new EquipmentMaintenanceLog { EquipmentId = id, ProjectId = fixture.ActiveId,
                MaintenanceType = "Repair", PerformedAt = now, Notes = marker });
            await db.SaveChangesAsync();
        }
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Admin");
        var back = "/Equipment?equipmentTab=assignments&equipmentKeyword=history-back";
        await page.GotoAsync($"{fixture.BaseUrl}/Equipment/History/{id}?returnUrl={Uri.EscapeDataString(back)}");
        await page.EvaluateAsync("window.equipmentHistorySentinel = 1");
        var backButton = page.GetByRole(AriaRole.Link, new() { Name = "Quay lại", Exact = true });
        Assert.Equal(back, await backButton.GetAttributeAsync("href"));
        Assert.Contains("btn-secondary", await backButton.GetAttributeAsync("class"));
        Assert.True(await backButton.EvaluateAsync<bool>(@"link => {
            const title = document.querySelector('h1').getBoundingClientRect(), button = link.getBoundingClientRect();
            return Math.abs(title.top - button.top) < 10 && button.left > title.right;
        }"));
        var assignment = page.Locator("#equipment-history-assignments");
        var maintenance = page.Locator("#equipment-history-maintenance");
        var audit = page.Locator("#equipment-history-audit");
        await assignment.Locator("#table-search-assignmentPage").FillAsync(projectCode);
        await assignment.Locator("select[name=assignmentReturnState]").SelectOptionAsync("returned");
        await assignment.Locator("select[name=assignmentProject]").SelectOptionAsync(fixture.ActiveId.ToString());
        await page.WaitForTimeoutAsync(250);
        Assert.DoesNotContain("assignmentReturnState=", page.Url);
        await assignment.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("assignmentReturnState=returned", StringComparison.Ordinal));
        Assert.Contains("trên tổng 25 mục", await assignment.Locator(".table-pagination").InnerTextAsync());
        await assignment.Locator(".table-pagination").GetByRole(AriaRole.Link, new() { Name = "2", Exact = true }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("assignmentPage=2", StringComparison.Ordinal));

        await page.Locator("#equipment-history-maintenance-button").ClickAsync();
        await maintenance.Locator("#table-search-maintenancePage").FillAsync(marker);
        await maintenance.Locator("select[name=maintenanceType]").SelectOptionAsync("Periodic");
        await maintenance.Locator("select[name=maintenanceCompletion]").SelectOptionAsync("completed");
        await maintenance.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("maintenanceCompletion=completed", StringComparison.Ordinal));
        Assert.Contains("trên tổng 25 mục", await maintenance.Locator(".table-pagination").InnerTextAsync());
        await maintenance.Locator(".table-pagination").GetByRole(AriaRole.Link, new() { Name = "2", Exact = true }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("maintenancePage=2", StringComparison.Ordinal));

        await page.Locator("#equipment-history-audit-button").ClickAsync();
        await audit.Locator("#table-search-auditPage").FillAsync(marker);
        await audit.Locator("select[name=auditAction]").SelectOptionAsync("Changed");
        await audit.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("auditAction=Changed", StringComparison.Ordinal));
        await audit.Locator(".table-pagination").GetByRole(AriaRole.Link, new() { Name = "2", Exact = true }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("auditPage=2", StringComparison.Ordinal));
        Assert.Contains("assignmentPage=2", page.Url);
        Assert.Contains("maintenancePage=2", page.Url);
        Assert.EndsWith("#equipment-history-audit", page.Url);
        Assert.Equal(1, await page.EvaluateAsync<int>("window.equipmentHistorySentinel"));
        Assert.Equal(back, await backButton.GetAttributeAsync("href"));
        await page.ReloadAsync();
        Assert.True(await audit.IsVisibleAsync());
        Assert.Equal("Changed", await audit.Locator("select[name=auditAction]").InputValueAsync());
        await page.Locator("#equipment-history-maintenance-button").ClickAsync();
        Assert.Equal("Periodic", await maintenance.Locator("select[name=maintenanceType]").InputValueAsync());
        Assert.Contains("Hiển thị 21–25", await maintenance.Locator(".table-pagination").InnerTextAsync());
        await page.Locator("#equipment-history-assignments-button").ClickAsync();
        Assert.Contains("Hiển thị 21–25", await assignment.Locator(".table-pagination").InnerTextAsync());
        await backButton.ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("equipmentTab=assignments", StringComparison.Ordinal));
        Assert.True(await page.Locator("#equipment-assignments").IsVisibleAsync());
    }

    [Fact]
    public async Task AvailableActions_AreSolidAndEditReturnsToFilteredList()
    {
        var marker = "EQ-ACTIONS-" + Guid.NewGuid().ToString("N")[..8];
        await using (var db = fixture.OpenDb())
        {
            db.Equipment.Add(new Equipment { EquipmentCode = marker, Name = marker });
            await db.SaveChangesAsync();
        }
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Admin");
        await page.GotoAsync(fixture.BaseUrl + "/Equipment?equipmentKeyword=" + marker);
        var handover = page.GetByRole(AriaRole.Link, new() { Name = "Bàn giao", Exact = true });
        Assert.Contains("btn-primary", await handover.GetAttributeAsync("class"));
        var row = page.Locator("#equipment-rows tr[data-search-row]").Filter(new() { HasText = marker });
        foreach (var name in new[] { "Lịch sử", "Sửa", "Bảo trì" })
        {
            var link = row.GetByRole(AriaRole.Link, new() { Name = name, Exact = true });
            Assert.Equal(1, await link.CountAsync());
            Assert.Contains("btn-sm", await link.GetAttributeAsync("class"));
            Assert.DoesNotContain("btn-outline", await link.GetAttributeAsync("class"));
            Assert.Equal("rgb(255, 255, 255)", await link.EvaluateAsync<string>("el => getComputedStyle(el).color"));
        }
        await row.GetByRole(AriaRole.Link, new() { Name = "Sửa", Exact = true }).ClickAsync();
        await page.Locator("#Name").FillAsync("Không lưu");
        await page.GetByRole(AriaRole.Link, new() { Name = "Hủy", Exact = true }).ClickAsync();
        Assert.Equal(marker, await page.Locator("#table-search-equipmentPage").InputValueAsync());
        Assert.Equal(0, await page.EvaluateAsync<int>("Math.round(window.scrollY)"));
        Assert.False(await page.Locator("#equipment-list").EvaluateAsync<bool>("panel => panel.matches(':focus-visible')"));
        await row.GetByRole(AriaRole.Link, new() { Name = "Sửa", Exact = true }).ClickAsync();
        await page.Locator("#Name").FillAsync(marker + " updated");
        await page.GetByRole(AriaRole.Button, new() { Name = "Lưu", Exact = true }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("equipmentTab=equipment", StringComparison.Ordinal));
        Assert.True(await page.Locator("#equipment-list").IsVisibleAsync());
        Assert.Equal(marker, await page.Locator("#table-search-equipmentPage").InputValueAsync());
        Assert.Contains(marker + " updated", await page.Locator("#equipment-rows").InnerTextAsync());

        var token = await page.Locator("form[action*='/Account/Logout'] input[name='__RequestVerificationToken']").InputValueAsync();
        var response = await Post(context, "/Equipment/Create?returnUrl=https%3A%2F%2Fexample.com", token, new()
        {
            ["EquipmentCode"] = marker + "-BAD", ["Name"] = "Không lưu", ["Status"] = "0", ["IsActive"] = "true"
        });
        Assert.Equal(400, response.Status);
        await using var verify = fixture.OpenDb();
        Assert.False(await verify.Equipment.AnyAsync(item => item.EquipmentCode == marker + "-BAD"));
    }

    [Fact]
    public async Task IndexTabs_FilterPageAndReturnFromOperationWithoutLosingState()
    {
        var marker = "EQ-TABS-" + Guid.NewGuid().ToString("N")[..8];
        string workerId;
        await using (var db = fixture.OpenDb())
        {
            workerId = (await db.Users.SingleAsync(user => user.Email == fixture.Emails["Worker"])).Id;
            var admin = await db.Users.SingleAsync(user => user.Email == fixture.Emails["Admin"]);
            for (var i = 0; i < 25; i++)
            {
                var item = new Equipment { EquipmentCode = $"{marker}-{i:D2}", Name = marker,
                    Category = marker, Status = EquipmentStatus.InUse };
                db.Equipment.Add(item);
                db.EquipmentAssignments.Add(new EquipmentAssignment { Equipment = item, ProjectId = fixture.ActiveId,
                    AssignedToId = workerId, HandedOverById = admin.Id, HandoverCondition = EquipmentCondition.Good });
            }
            await db.SaveChangesAsync();
        }
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Admin");
        await page.GotoAsync(fixture.BaseUrl + "/Equipment?group=" + Uri.EscapeDataString(marker));
        await page.EvaluateAsync("window.equipmentTabSentinel = 1");
        var equipment = page.Locator("#equipment-list");
        var assignments = page.Locator("#equipment-assignments");
        await equipment.Locator("#table-search-equipmentPage").FillAsync(marker);
        await equipment.Locator("select[name=equipmentStatus]").SelectOptionAsync("InUse");
        await page.WaitForTimeoutAsync(250);
        Assert.DoesNotContain("equipmentStatus=", page.Url);
        await equipment.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("equipmentStatus=InUse", StringComparison.Ordinal));
        Assert.Contains("trên tổng 25 mục", await equipment.Locator(".table-pagination").InnerTextAsync());
        await equipment.Locator(".table-pagination").GetByRole(AriaRole.Link, new() { Name = "2", Exact = true }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("equipmentPage=2", StringComparison.Ordinal));
        Assert.Contains("Hiển thị 21–25", await equipment.Locator(".table-pagination").InnerTextAsync());
        Assert.Equal(1, await page.EvaluateAsync<int>("window.equipmentTabSentinel"));
        var history = equipment.Locator("#equipment-rows tr[data-search-row]").First.GetByRole(AriaRole.Link, new() { Name = "Lịch sử" });
        Assert.Contains("btn-secondary", await history.GetAttributeAsync("class"));
        await history.ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Quay lại" }).ClickAsync();
        Assert.True(await equipment.IsVisibleAsync());
        Assert.Contains("equipmentPage=2", page.Url);
        Assert.Contains("equipmentStatus=InUse", page.Url);

        await page.EvaluateAsync("window.equipmentTabSentinel = 1");
        await page.Locator("#equipment-assignments-button").ClickAsync();
        await assignments.Locator("#table-search-assignmentPage").FillAsync(marker);
        await assignments.Locator("select[name=assignmentProject]").SelectOptionAsync(fixture.ActiveId.ToString());
        await assignments.Locator("select[name=assignmentRecipient]").SelectOptionAsync(workerId);
        await assignments.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("assignmentProject=", StringComparison.Ordinal));
        await assignments.Locator(".table-pagination").GetByRole(AriaRole.Link, new() { Name = "2", Exact = true }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("assignmentPage=2", StringComparison.Ordinal));
        Assert.Contains("equipmentPage=2", page.Url);
        Assert.EndsWith("#equipment-assignments", page.Url);
        Assert.Equal(1, await page.EvaluateAsync<int>("window.equipmentTabSentinel"));
        await page.EvaluateAsync("window.scrollTo(0, 0)");
        await page.ReloadAsync();
        Assert.True(await assignments.IsVisibleAsync());
        await page.WaitForFunctionAsync("() => location.hash === '#equipment-assignments'");
        await page.WaitForTimeoutAsync(300);
        Assert.Equal(0, await page.EvaluateAsync<int>("Math.round(window.scrollY)"));
        Assert.False(await assignments.EvaluateAsync<bool>("panel => panel.matches(':focus-visible')"));
        var returnLink = assignments.Locator("#assignment-rows tr[data-search-row]").First.GetByRole(AriaRole.Link, new() { Name = "Thu hồi" });
        Assert.Contains("btn-primary", await returnLink.GetAttributeAsync("class"));
        await returnLink.ClickAsync();
        await page.Locator("#ReturnCondition").SelectOptionAsync("0");
        await page.GetByRole(AriaRole.Button, new() { Name = "Thu hồi", Exact = true }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("equipmentTab=assignments", StringComparison.Ordinal));
        Assert.True(await assignments.IsVisibleAsync());
        Assert.Equal(fixture.ActiveId.ToString(), await assignments.Locator("select[name=assignmentProject]").InputValueAsync());
        Assert.Equal(workerId, await assignments.Locator("select[name=assignmentRecipient]").InputValueAsync());
        Assert.Contains("assignmentPage=2", page.Url);
        Assert.Contains("equipmentPage=2", page.Url);
    }

    [Fact]
    public async Task History_PaginatesAuditIndependently()
    {
        var marker = "HISTORY-" + Guid.NewGuid().ToString("N")[..8];
        int id;
        await using (var db = fixture.OpenDb())
        {
            var equipment = new Equipment { EquipmentCode = marker, Name = marker };
            db.Equipment.Add(equipment);
            await db.SaveChangesAsync();
            id = equipment.Id;
            for (var index = 0; index < 25; index++)
                db.EquipmentAuditLogs.Add(new EquipmentAuditLog { EquipmentId = id, Action = $"{marker}-{index:D2}" });
            await db.SaveChangesAsync();
        }
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Admin");
        await page.GotoAsync($"{fixture.BaseUrl}/Equipment/History/{id}?auditKeyword={marker}&maintenanceKeyword=missing");
        await page.Locator("#equipment-history-audit-button").ClickAsync();
        var pagination = page.Locator(".table-pagination").Nth(2);
        Assert.Contains("Hiển thị 1–20 trên tổng 25 mục", await pagination.InnerTextAsync());
        await pagination.GetByRole(AriaRole.Link, new() { Name = "2", Exact = true }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("auditPage=2", StringComparison.Ordinal));
        Assert.Contains("Hiển thị 21–25 trên tổng 25 mục", await pagination.InnerTextAsync());
        Assert.Contains("maintenanceKeyword=missing", page.Url);
        Assert.Contains("auditKeyword=" + marker, page.Url);
    }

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
        var mainSearch = page.Locator("#table-search-equipmentPage");
        var assignmentSearch = page.Locator("#table-search-assignmentPage");
        async Task SearchAsync(ILocator input, string value)
        {
            var isAssignment = await input.GetAttributeAsync("id") == "table-search-assignmentPage";
            await page.Locator(isAssignment ? "#equipment-assignments-button" : "#equipment-list-button").ClickAsync();
            await input.FillAsync(value);
            await input.PressAsync("Enter");
            await page.WaitForFunctionAsync("([name, value]) => new URL(location.href).searchParams.get(name) === value",
                new[] { isAssignment ? "assignmentKeyword" : "equipmentKeyword", value });
        }
        var firstMain = page.Locator("#equipment-rows tr[data-search-row]").Filter(new() { HasText = firstCode });
        var secondMain = page.Locator("#equipment-rows tr[data-search-row]").Filter(new() { HasText = secondCode });
        var firstAssignment = page.Locator("#assignment-rows tr[data-search-row]").Filter(new() { HasText = firstCode });
        var secondAssignment = page.Locator("#assignment-rows tr[data-search-row]").Filter(new() { HasText = secondCode });

        await SearchAsync(assignmentSearch, marker);
        await SearchAsync(mainSearch, firstCode.ToLowerInvariant());
        Assert.Equal(1, await firstMain.CountAsync());
        Assert.Equal(0, await secondMain.CountAsync());
        Assert.Equal(1, await secondAssignment.CountAsync());
        await SearchAsync(mainSearch, "máy beta");
        Assert.Equal(1, await secondMain.CountAsync());
        Assert.Equal(0, await firstMain.CountAsync());
        await SearchAsync(mainSearch, category);
        Assert.Equal(1, await firstMain.CountAsync());
        Assert.Equal(1, await secondMain.CountAsync());
        await SearchAsync(mainSearch, "đang sử dụng");
        Assert.Contains("Đang sử dụng", await page.Locator("#equipment-rows").InnerTextAsync());
        await SearchAsync(mainSearch, firstCode);

        await SearchAsync(assignmentSearch, "UI-OUTSIDE");
        Assert.Equal(0, await firstAssignment.CountAsync());
        Assert.Equal(1, await secondAssignment.CountAsync());
        Assert.Equal(1, await firstMain.CountAsync());
        Assert.Equal(1, await secondAssignment.GetByRole(AriaRole.Link, new() { Name = "Thu hồi" }).CountAsync());
        await SearchAsync(assignmentSearch, marker + " người một");
        Assert.Equal(1, await firstAssignment.CountAsync());
        Assert.Equal(0, await secondAssignment.CountAsync());
        await SearchAsync(assignmentSearch, "2024");
        Assert.Equal(1, await secondAssignment.CountAsync());
        Assert.Equal(0, await firstAssignment.CountAsync());
        await SearchAsync(assignmentSearch, firstCode);
        Assert.Equal(1, await firstAssignment.CountAsync());
        Assert.Equal(0, await secondAssignment.CountAsync());
        await SearchAsync(assignmentSearch, "không-có-kết-quả-" + marker);
        Assert.True(await page.Locator("#assignment-rows [data-empty-row]").IsVisibleAsync());
        Assert.Equal(1, await firstMain.CountAsync());

        await assignmentSearch.Locator("xpath=..").GetByRole(AriaRole.Link, new() { Name = "Xóa lọc" }).ClickAsync();
        await page.WaitForFunctionAsync("() => !new URL(location.href).searchParams.has('assignmentKeyword')");
        Assert.Equal("", await assignmentSearch.InputValueAsync());
        await SearchAsync(assignmentSearch, marker);
        Assert.Equal(1, await firstAssignment.CountAsync());
        Assert.Equal(1, await secondAssignment.CountAsync());
        await SearchAsync(mainSearch, "không-có-kết-quả-" + marker);
        Assert.True(await page.Locator("#equipment-rows [data-empty-row]").IsVisibleAsync());
        Assert.Equal(1, await firstAssignment.CountAsync());
        await mainSearch.Locator("xpath=..").GetByRole(AriaRole.Link, new() { Name = "Xóa lọc" }).ClickAsync();
        await page.WaitForFunctionAsync("() => !new URL(location.href).searchParams.has('equipmentKeyword')");
        await SearchAsync(mainSearch, firstCode);
        Assert.True(await firstMain.IsVisibleAsync());
        Assert.DoesNotContain("group=", page.Url);
        Assert.Equal(0, await page.Locator("main .alert-info").CountAsync());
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
        await page.Locator("#table-search-equipmentPage").FillAsync(marker);
        await page.Locator("#table-search-equipmentPage").PressAsync("Enter");
        await page.WaitForFunctionAsync("value => new URL(location.href).searchParams.get('equipmentKeyword') === value", marker);
        var contents = await page.Locator("#equipment-rows").InnerTextAsync();
        Assert.Contains(marker + "-TEXT", contents);
        Assert.DoesNotContain(marker + "-EMPTY", contents);

        await page.GotoAsync(fixture.BaseUrl + "/Equipment/Groups");
        await page.Locator("#table-search-groupPage").FillAsync("Chưa phân nhóm");
        await page.Locator(".table-search-bar button[type=submit]").ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Chưa phân nhóm", Exact = true }).ClickAsync();
        await page.Locator("#table-search-equipmentPage").FillAsync(marker);
        await page.Locator("#table-search-equipmentPage").PressAsync("Enter");
        await page.WaitForFunctionAsync("value => new URL(location.href).searchParams.get('equipmentKeyword') === value", marker);
        contents = await page.Locator("#equipment-rows").InnerTextAsync();
        Assert.Contains(marker + "-EMPTY", contents);
        Assert.DoesNotContain(marker + "-TEXT", contents);

        await page.GotoAsync(fixture.BaseUrl + "/Equipment?category=" + Uri.EscapeDataString("Chưa phân nhóm"));
        await page.Locator("#table-search-equipmentPage").FillAsync(marker);
        await page.Locator("#table-search-equipmentPage").PressAsync("Enter");
        await page.WaitForFunctionAsync("value => new URL(location.href).searchParams.get('equipmentKeyword') === value", marker);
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
        await page.Locator("#equipment-assignments-button").ClickAsync();
        Assert.True(await page.Locator("#assignment-rows [data-empty-row]").IsVisibleAsync());
        await page.Locator("#equipment-list-button").ClickAsync();
        await page.Locator("#table-search-equipmentPage").FillAsync("anything");
        await page.Locator("#table-search-equipmentPage").PressAsync("Enter");
        await page.WaitForFunctionAsync("() => new URL(location.href).searchParams.get('equipmentKeyword') === 'anything'");
        await page.Locator("#equipment-assignments-button").ClickAsync();
        await page.Locator("#table-search-assignmentPage").FillAsync("anything");
        await page.Locator("#table-search-assignmentPage").PressAsync("Enter");
        await page.WaitForFunctionAsync("() => new URL(location.href).searchParams.get('assignmentKeyword') === 'anything'");
        Assert.True(await page.Locator("#assignment-rows [data-empty-row]").IsVisibleAsync());
        await page.Locator("#equipment-list-button").ClickAsync();
        Assert.True(await page.Locator("#equipment-rows [data-empty-row]").IsVisibleAsync());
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
        Assert.Equal(new[] { "Nhóm thiết bị", "Mô tả", "Số lượng thiết bị", "Trạng thái", "Thao tác" },
            await page.Locator("#equipment-groups thead th").AllInnerTextsAsync());
        Assert.Equal(0, await page.Locator("#equipment-groups").GetByRole(AriaRole.Link, new() { Name = "Xem thiết bị" }).CountAsync());
        var groupSearch = page.Locator("#table-search-groupPage");
        await groupSearch.FillAsync("Máy trộn & bê tông");
        await groupSearch.PressAsync("Enter");
        Assert.Equal(1, await page.GetByRole(AriaRole.Link, new() { Name = "Máy trộn & bê tông", Exact = true }).CountAsync());
        await groupSearch.FillAsync(marker);
        await groupSearch.PressAsync("Enter");
        var row = page.GetByRole(AriaRole.Row).Filter(new() { HasText = category });
        Assert.Equal(seesAll ? "2" : "1", (await row.Locator("td").Nth(2).InnerTextAsync()).Trim());
        Assert.Equal(seesAll ? 1 : 0, await page.GetByRole(AriaRole.Link, new() { Name = privateCategory, Exact = true }).CountAsync());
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
        await page.Locator("#table-search-groupPage").FillAsync("Chưa phân nhóm");
        await page.Locator(".table-search-bar button[type=submit]").ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Chưa phân nhóm", Exact = true }).ClickAsync();
        await page.Locator("#table-search-equipmentPage").FillAsync(marker);
        await page.Locator("#equipment-list .table-search-bar button[type=submit]").ClickAsync();
        await page.WaitForFunctionAsync("value => new URL(location.href).searchParams.get('equipmentKeyword') === value", marker);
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
        Assert.Equal(catalog ? 1 : 0, await page.GetByRole(AriaRole.Button, new() { Name = "Thêm nhóm thiết bị" }).CountAsync());
        Assert.Equal(assign ? 1 : 0, await page.GetByRole(AriaRole.Link, new() { Name = "Bàn giao", Exact = true }).CountAsync());
        await page.Locator("#equipment-assignments-button").ClickAsync();
        Assert.Equal(catalog ? 1 : 0, await page.GetByRole(AriaRole.Button, new() { Name = "Thêm nhóm thiết bị" }).CountAsync());
        Assert.Equal(assign ? 1 : 0, await page.GetByRole(AriaRole.Link, new() { Name = "Bàn giao", Exact = true }).CountAsync());
        Assert.Equal(catalog ? 1 : 0, await page.GetByRole(AriaRole.Link, new() { Name = "Thêm thiết bị" }).CountAsync());
        await page.GetByRole(AriaRole.Link, new() { Name = "Nhóm thiết bị", Exact = true }).ClickAsync();
        Assert.Equal("Quản lý thiết bị", await page.Locator("main h1").InnerTextAsync());
        Assert.Equal(catalog ? 1 : 0, await page.GetByRole(AriaRole.Button, new() { Name = "Thêm nhóm thiết bị" }).CountAsync());
        Assert.Equal(assign ? 1 : 0, await page.GetByRole(AriaRole.Link, new() { Name = "Bàn giao", Exact = true }).CountAsync());
        Assert.Equal(catalog ? 1 : 0, await page.GetByRole(AriaRole.Link, new() { Name = "Thêm thiết bị" }).CountAsync());
        if (catalog)
            Assert.True(await page.GetByRole(AriaRole.Button, new() { Name = "Thêm nhóm thiết bị" }).EvaluateAsync<bool>(@"last => {
                const buttons = [...last.parentElement.querySelectorAll('a,button')];
                return buttons.length === 3 && buttons.every(button => {
                    const style = getComputedStyle(button);
                    return style.color === 'rgb(255, 255, 255)' && style.backgroundColor !== 'rgba(0, 0, 0, 0)' &&
                        Math.abs(button.getBoundingClientRect().top - last.getBoundingClientRect().top) < 1;
                });
            }"));
        if (assign)
        {
            await page.GetByRole(AriaRole.Link, new() { Name = "Bàn giao", Exact = true }).ClickAsync();
            await page.GetByRole(AriaRole.Link, new() { Name = "Hủy", Exact = true }).ClickAsync();
            Assert.Equal("/Equipment/Groups", new Uri(page.Url).AbsolutePath);
        }
        var token = await page.Locator("form[action*='/Account/Logout'] input[name='__RequestVerificationToken']").InputValueAsync();
        var groupCreate = await Post(context, "/Equipment/CreateCategory", token, new()
        {
            ["Name"] = marker + "-GROUP", ["IsActive"] = "true"
        });
        Assert.Equal(catalog ? 200 : 403, groupCreate.Status);
        int groupId;
        string groupStamp;
        await using (var db = fixture.OpenDb())
        {
            var group = catalog
                ? await db.EquipmentCategories.SingleAsync(item => item.Name == marker + "-GROUP")
                : await db.EquipmentCategories.FirstAsync();
            groupId = group.Id;
            groupStamp = group.ConcurrencyStamp;
        }
        var groupEdit = await context.APIRequest.GetAsync($"{fixture.BaseUrl}/Equipment/EditCategory/{groupId}",
            new() { MaxRedirects = 0 });
        Assert.Equal(catalog ? 200 : 403, groupEdit.Status);
        var groupToggle = await Post(context, $"/Equipment/ToggleCategory/{groupId}", token, new()
        {
            ["concurrencyStamp"] = groupStamp
        });
        Assert.Equal(catalog ? 200 : 403, groupToggle.Status);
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
