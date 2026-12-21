using ConstructionProjectManagement.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using Task = System.Threading.Tasks.Task;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace WbsUi.Tests;

public sealed class WbsUiTests(WbsUiFixture fixture) : IClassFixture<WbsUiFixture>
{
    public static IEnumerable<object[]> Roles =>
    [
        ["Admin", false, false, true],
        ["Project Director", true, true, true],
        ["Project Manager", true, true, true],
        ["Site Manager", false, true, false],
        ["Supervising Engineer", false, false, false],
        ["Materials Staff", false, false, false],
        ["Worker", false, false, false],
        ["Client Representative", false, false, false]
    ];

    [Theory]
    [MemberData(nameof(Roles))]
    public async Task Role_matrix_on_real_browser(string role, bool structure, bool status, bool archived)
    {
        await RunWithPageAsync(role, async page =>
        {
            await page.GotoAsync($"{fixture.BaseUrl}/Wbs");
            Assert.Equal(1, await page.Locator(".table-search-bar input[type=search]").CountAsync());
            Assert.Equal(1, await page.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).CountAsync());
            Assert.Equal(0, await page.GetByRole(AriaRole.Link, new() { Name = "Xóa lọc" }).CountAsync());
            Assert.Equal(0, await page.GetByRole(AriaRole.Link, new() { Name = "Thêm hạng mục WBS" }).CountAsync());
            var card = page.Locator("section.card").Filter(new() { HasText = "UI-ACTIVE" });
            Assert.Equal(1, await card.CountAsync());
            Assert.Equal(1, await card.GetByRole(AriaRole.Link, new() { Name = "Chi tiết" }).CountAsync());
            Assert.Equal(0, await card.GetByRole(AriaRole.Link, new() { Name = "Thêm hạng mục" }).CountAsync());
            Assert.Contains("UI-CHILD", await card.InnerTextAsync());
            Assert.Equal(role == "Admin" ? 1 : 0,
                await page.Locator("section.card").Filter(new() { HasText = "UI-OUTSIDE" }).CountAsync());
            Assert.Equal(0, await page.Locator("section.card").Filter(new() { HasText = "UI-ARCHIVED" }).CountAsync());

            await page.Locator(".table-search-bar input[type=search]").FillAsync("UI-CHILD");
            await page.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
            Assert.Equal(1, await page.Locator("section.card").Filter(new() { HasText = "UI-ACTIVE" }).CountAsync());
            Assert.Equal(0, await page.Locator("section.card").Filter(new() { HasText = "UI-OUTSIDE" }).CountAsync());
            await page.GetByRole(AriaRole.Link, new() { Name = "Xóa lọc" }).ClickAsync();
            Assert.Equal("", await page.Locator(".table-search-bar input[type=search]").InputValueAsync());
            await page.Locator(".table-search-bar input[type=search]").FillAsync("UI-ACTIVE");
            await page.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
            Assert.Equal(1, await page.Locator("section.card").CountAsync());
            await page.Locator("section.card").Filter(new() { HasText = "UI-ACTIVE" })
                .GetByRole(AriaRole.Link, new() { Name = "Chi tiết" }).ClickAsync();
            Assert.Contains($"projectId={fixture.ActiveId}", page.Url);
            await AssertDetailControlsAsync(page, structure, status, archived, readOnly: false);
            Assert.Contains("Tạm hoãn", await page.Locator("body").InnerTextAsync());
            Assert.Contains("Cấp 2", await page.Locator("body").InnerTextAsync());
            Assert.DoesNotContain("UI-ARCHIVED-ITEM", await page.Locator("body").InnerTextAsync());

            var outsideResponse = await GetAsync(page, $"/Wbs?projectId={fixture.OutsideId}");
            Assert.Equal(role == "Admin" ? 200 : 404, outsideResponse.Status);
            await AssertGetAllowedAsync(page, $"/Wbs/CreatePhase?projectId={fixture.ActiveId}", structure);
            await AssertGetAllowedAsync(page, $"/Wbs/CreateItem?projectId={fixture.ActiveId}", structure);
            await AssertGetAllowedAsync(page, $"/Wbs/EditPhase/{fixture.PhaseId}", structure);
            await AssertGetAllowedAsync(page, $"/Wbs/EditItem/{fixture.ItemId}", structure);
            await AssertGetAllowedAsync(page, $"/Wbs?projectId={fixture.ActiveId}&includeArchived=true", archived);

            if (archived)
            {
                await SetArchivedFilterAsync(page, true);
                Assert.Contains("UI-ARCHIVED-ITEM", await page.Locator("body").InnerTextAsync());
                Assert.Equal(1, await page.Locator($"form[action*='/RestoreItem'] input[name=id][value='{fixture.ArchivedItemId}']").CountAsync());
                await SetArchivedFilterAsync(page, false);
            }

            if (status)
            {
                var row = ItemRow(page, fixture.ItemId);
                await row.Locator("select[name=status]").SelectOptionAsync("InProgress");
                await row.GetByRole(AriaRole.Button, new() { Name = "Cập nhật" }).ClickAsync();
                await using var db = fixture.OpenDb();
                Assert.Equal(WbsItemStatus.InProgress, (await db.WorkItems.FindAsync(fixture.ItemId))!.Status);
                row = ItemRow(page, fixture.ItemId);
                await row.Locator("select[name=status]").SelectOptionAsync("NotStarted");
                await row.GetByRole(AriaRole.Button, new() { Name = "Cập nhật" }).ClickAsync();
            }
            if (archived)
            {
                await ItemRow(page, fixture.ItemId).GetByRole(AriaRole.Button, new() { Name = "Lưu trữ", Exact = true }).ClickAsync();
                await SetArchivedFilterAsync(page, true);
                await ItemRow(page, fixture.ChildId).GetByRole(AriaRole.Button, new() { Name = "Khôi phục", Exact = true }).ClickAsync();
                await using var db = fixture.OpenDb();
                var restoredRoot = (await db.WorkItems.FindAsync(fixture.ItemId))!;
                var restoredChild = (await db.WorkItems.FindAsync(fixture.ChildId))!;
                Assert.False(restoredRoot.IsArchived);
                Assert.Equal(WbsItemStatus.NotStarted, restoredRoot.Status);
                Assert.False(restoredChild.IsArchived);
                Assert.Equal(WbsItemStatus.OnHold, restoredChild.Status);
                Assert.True((await db.WorkItems.FindAsync(fixture.ArchivedItemId))!.IsArchived);
                var phaseCard = page.Locator("section.card").Filter(new() { HasText = "UI phase" });
                await phaseCard.GetByRole(AriaRole.Button, new() { Name = "Lưu trữ giai đoạn" }).ClickAsync();
                await SetArchivedFilterAsync(page, true);
                phaseCard = page.Locator("section.card").Filter(new() { HasText = "UI phase" });
                await phaseCard.GetByRole(AriaRole.Button, new() { Name = "Khôi phục giai đoạn" }).ClickAsync();
                await using var verify = fixture.OpenDb();
                var phaseRoot = (await verify.WorkItems.FindAsync(fixture.ItemId))!;
                var phaseChild = (await verify.WorkItems.FindAsync(fixture.ChildId))!;
                Assert.False(phaseRoot.IsArchived);
                Assert.Equal(WbsItemStatus.NotStarted, phaseRoot.Status);
                Assert.False(phaseChild.IsArchived);
                Assert.Equal(WbsItemStatus.OnHold, phaseChild.Status);
                Assert.True((await verify.WorkItems.FindAsync(fixture.ArchivedItemId))!.IsArchived);
            }
            if (structure) await CreateAndEditAsync(page, role);

            await page.GotoAsync($"{fixture.BaseUrl}/Wbs?projectId={fixture.ActiveId}");
            var before = await SnapshotAsync();
            if (!structure)
            {
                await AssertDeniedPostAsync(page, "/Wbs/CreatePhase", new() { ["ProjectId"] = fixture.ActiveId.ToString(), ["Name"] = "denied", ["SequenceOrder"] = "9" });
                await AssertDeniedPostAsync(page, "/Wbs/CreateItem", new() { ["ProjectId"] = fixture.ActiveId.ToString(), ["ProjectPhaseId"] = fixture.PhaseId.ToString(), ["WbsCode"] = "DENIED", ["Name"] = "denied", ["SequenceOrder"] = "1" });
                await AssertDeniedPostAsync(page, $"/Wbs/EditPhase/{fixture.PhaseId}", new() { ["Id"] = fixture.PhaseId.ToString(), ["ProjectId"] = fixture.ActiveId.ToString(), ["Name"] = "denied", ["SequenceOrder"] = "1" });
                await AssertDeniedPostAsync(page, $"/Wbs/EditItem/{fixture.ItemId}", new() { ["Id"] = fixture.ItemId.ToString(), ["ProjectId"] = fixture.ActiveId.ToString(), ["ProjectPhaseId"] = fixture.PhaseId.ToString(), ["WbsCode"] = "DENIED", ["Name"] = "denied", ["SequenceOrder"] = "1" });
            }
            if (!status) await AssertDeniedPostAsync(page, "/Wbs/UpdateStatus", new() { ["id"] = fixture.ItemId.ToString(), ["status"] = "Completed" });
            if (!archived)
            {
                await AssertDeniedPostAsync(page, "/Wbs/ArchiveItem", new() { ["id"] = fixture.ItemId.ToString(), ["projectId"] = fixture.ActiveId.ToString() });
                await AssertDeniedPostAsync(page, "/Wbs/RestoreItem", new() { ["id"] = fixture.ArchivedItemId.ToString(), ["projectId"] = fixture.ActiveId.ToString() });
            }
            if (role != "Admin")
            {
                var crossCreate = await PostAsync(page, "/Wbs/CreatePhase", new() { ["ProjectId"] = fixture.OutsideId.ToString(), ["Name"] = "denied", ["SequenceOrder"] = "9" });
                if (structure) Assert.Equal(404, crossCreate.Status); else AssertDenied(crossCreate);
                var crossStatus = await PostAsync(page, "/Wbs/UpdateStatus", new() { ["id"] = fixture.OutsideItemId.ToString(), ["status"] = "Completed" });
                if (status) Assert.Equal(404, crossStatus.Status); else AssertDenied(crossStatus);
                var crossArchive = await PostAsync(page, "/Wbs/ArchivePhase", new() { ["id"] = fixture.OutsidePhaseId.ToString(), ["projectId"] = fixture.OutsideId.ToString() });
                if (archived) Assert.Equal(404, crossArchive.Status); else AssertDenied(crossArchive);
            }
            Assert.Equal(before, await SnapshotAsync());

            foreach (var project in fixture.ReadOnlyProjects)
            {
                var response = await page.GotoAsync($"{fixture.BaseUrl}/Wbs?projectId={project.ProjectId}");
                Assert.Equal(200, response!.Status);
                await AssertDetailControlsAsync(page, false, false, archived, readOnly: true);
                if (archived)
                {
                    await SetArchivedFilterAsync(page, true);
                    Assert.Contains("UI readonly archived", await page.Locator("body").InnerTextAsync());
                    Assert.Equal(0, await page.Locator("form[action$='/RestoreItem']").CountAsync());
                    Assert.Equal(0, await page.Locator("form[action$='/RestorePhase']").CountAsync());
                }
                else await AssertGetAllowedAsync(page, $"/Wbs?projectId={project.ProjectId}&includeArchived=true", false);
                await AssertGetAllowedAsync(page, $"/Wbs/CreatePhase?projectId={project.ProjectId}", false);
                await AssertGetAllowedAsync(page, $"/Wbs/CreateItem?projectId={project.ProjectId}", false);
                await AssertGetAllowedAsync(page, $"/Wbs/EditPhase/{project.PhaseId}", false);
                await AssertGetAllowedAsync(page, $"/Wbs/EditItem/{project.ItemId}", false);
                var snapshot = await SnapshotAsync();
                await AssertDeniedPostAsync(page, "/Wbs/CreatePhase", new() { ["ProjectId"] = project.ProjectId.ToString(), ["Name"] = "denied", ["SequenceOrder"] = "9" });
                await AssertDeniedPostAsync(page, "/Wbs/CreateItem", new() { ["ProjectId"] = project.ProjectId.ToString(), ["ProjectPhaseId"] = project.PhaseId.ToString(), ["WbsCode"] = "DENIED", ["Name"] = "denied", ["SequenceOrder"] = "1" });
                await AssertDeniedPostAsync(page, $"/Wbs/EditPhase/{project.PhaseId}", new() { ["Id"] = project.PhaseId.ToString(), ["ProjectId"] = project.ProjectId.ToString(), ["Name"] = "denied", ["SequenceOrder"] = "1" });
                await AssertDeniedPostAsync(page, $"/Wbs/EditItem/{project.ItemId}", new() { ["Id"] = project.ItemId.ToString(), ["ProjectId"] = project.ProjectId.ToString(), ["ProjectPhaseId"] = project.PhaseId.ToString(), ["WbsCode"] = "DENIED", ["Name"] = "denied", ["SequenceOrder"] = "1" });
                await AssertDeniedPostAsync(page, "/Wbs/UpdateStatus", new() { ["id"] = project.ItemId.ToString(), ["status"] = "Completed" });
                await AssertDeniedPostAsync(page, "/Wbs/ArchivePhase", new() { ["id"] = project.PhaseId.ToString(), ["projectId"] = project.ProjectId.ToString() });
                await AssertDeniedPostAsync(page, "/Wbs/ArchiveItem", new() { ["id"] = project.ItemId.ToString(), ["projectId"] = project.ProjectId.ToString() });
                await AssertDeniedPostAsync(page, "/Wbs/RestoreItem", new() { ["id"] = project.ArchivedItemId.ToString(), ["projectId"] = project.ProjectId.ToString() });
                await AssertDeniedPostAsync(page, "/Wbs/RestorePhase", new() { ["id"] = project.ArchivedPhaseId.ToString(), ["projectId"] = project.ProjectId.ToString() });
                Assert.Equal(snapshot, await SnapshotAsync());
            }
        });
    }

    [Fact]
    public async Task DetailFilters_PreserveHierarchyAndActionsAlign()
    {
        var marker = "FILTER-" + Guid.NewGuid().ToString("N");
        int grandchildId;
        int siblingId;
        await using (var db = fixture.OpenDb())
        {
            var grandchild = new WorkItem
            {
                ProjectId = fixture.ActiveId, ProjectPhaseId = fixture.PhaseId, ParentWorkItemId = fixture.ChildId,
                WbsCode = marker + "-CHILD", Name = new string('A', 180), SequenceOrder = 1, Level = 3,
                Status = WbsItemStatus.Completed
            };
            var sibling = new WorkItem
            {
                ProjectId = fixture.ActiveId, ProjectPhaseId = fixture.PhaseId,
                WbsCode = marker + "-ROOT", Name = marker + " sibling", SequenceOrder = 3, Level = 1,
                Status = WbsItemStatus.NotStarted
            };
            db.WorkItems.AddRange(grandchild, sibling);
            await db.SaveChangesAsync();
            grandchildId = grandchild.Id;
            siblingId = sibling.Id;
        }

        try
        {
            await RunWithPageAsync("Project Director", async page =>
            {
                await page.GotoAsync($"{fixture.BaseUrl}/Wbs?projectId={fixture.ActiveId}");
                foreach (var width in new[] { 1440, 1024 })
                {
                    await page.SetViewportSizeAsync(width, 900);
                    foreach (var id in new[] { fixture.ItemId, fixture.ChildId, grandchildId, siblingId })
                    {
                        Assert.True(await ItemRow(page, id).EvaluateAsync<bool>(@"row => {
                            const actions = row.lastElementChild, bounds = row.getBoundingClientRect();
                            const controls = [...actions.querySelectorAll('a, button, select')];
                            return Math.abs(actions.getBoundingClientRect().right - bounds.right) < 1 &&
                                controls.every(control => Math.abs(control.getBoundingClientRect().top -
                                    controls[0].getBoundingClientRect().top) < 1 &&
                                    (control.tagName === 'SELECT' || getComputedStyle(control).whiteSpace === 'nowrap'));
                        }"));
                    }
                    var indents = new List<double>();
                    foreach (var id in new[] { fixture.ItemId, fixture.ChildId, grandchildId })
                        indents.Add(await ItemRow(page, id).EvaluateAsync<double>("row => parseFloat(getComputedStyle(row.firstElementChild).paddingLeft)"));
                    Assert.True(indents[0] < indents[1] && indents[1] < indents[2]);
                    var rightEdges = new List<double>();
                    foreach (var id in new[] { fixture.ItemId, fixture.ChildId, grandchildId, siblingId })
                        rightEdges.Add(await ItemRow(page, id).EvaluateAsync<double>("row => row.lastElementChild.getBoundingClientRect().right"));
                    Assert.True(rightEdges.Max() - rightEdges.Min() < 1);
                    Assert.Equal(1, await ItemRow(page, fixture.ChildId).Locator($"xpath=../parent::ul/parent::li[.//input[@name='id' and @value='{fixture.ItemId}']]").CountAsync());
                    Assert.True(await page.Locator("main").EvaluateAsync<bool>("el => el.scrollWidth <= el.clientWidth + 1"));
                }
                await page.SetViewportSizeAsync(1440, 900);
                var filter = page.Locator("form").Filter(new() { Has = page.Locator("#wbs-search") });
                Assert.Equal(new[] { "Tất cả", "Chưa bắt đầu", "Đang thực hiện", "Hoàn thành", "Tạm hoãn" },
                    await page.Locator("#wbs-item-status option").AllTextContentsAsync());
                Assert.Equal(new[] { "Tất cả", "Cấp 1", "Cấp 2", "Cấp 3" },
                    await page.Locator("#wbs-level option").AllTextContentsAsync());
                Assert.True(await filter.EvaluateAsync<bool>(@"form => {
                    const search = form.querySelector('#wbs-search').getBoundingClientRect();
                    const controls = [...form.querySelectorAll('#wbs-item-status, #wbs-level, #includeArchived')];
                    return controls.every(control => control.getBoundingClientRect().bottom < search.top);
                }"));
                await page.Locator("#wbs-search").FillAsync("UI-CHILD");
                await filter.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm", Exact = true }).ClickAsync();
                Assert.Equal(1, await ItemRow(page, fixture.ItemId).CountAsync());
                Assert.Equal(1, await ItemRow(page, fixture.ChildId).CountAsync());
                Assert.Equal(0, await ItemRow(page, grandchildId).CountAsync());
                Assert.Equal(0, await ItemRow(page, siblingId).CountAsync());

                await page.Locator("#wbs-search").FillAsync("UI phase");
                await filter.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm", Exact = true }).ClickAsync();
                Assert.Equal(1, await ItemRow(page, grandchildId).CountAsync());
                Assert.Equal(1, await ItemRow(page, siblingId).CountAsync());
                await page.Locator("#wbs-item-status").SelectOptionAsync("OnHold");
                await page.Locator("#wbs-level").SelectOptionAsync("2");
                await filter.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm", Exact = true }).ClickAsync();
                Assert.Equal(1, await ItemRow(page, fixture.ItemId).CountAsync());
                Assert.Equal(1, await ItemRow(page, fixture.ChildId).CountAsync());
                Assert.Equal(0, await ItemRow(page, grandchildId).CountAsync());
                Assert.Equal(0, await ItemRow(page, siblingId).CountAsync());
                await page.ReloadAsync();
                Assert.Equal("UI phase", await page.Locator("#wbs-search").InputValueAsync());
                Assert.Equal("OnHold", await page.Locator("#wbs-item-status").InputValueAsync());
                Assert.Equal("2", await page.Locator("#wbs-level").InputValueAsync());
                await page.GetByRole(AriaRole.Link, new() { Name = "Xóa lọc", Exact = true }).ClickAsync();
                Assert.Equal("", await page.Locator("#wbs-search").InputValueAsync());
                Assert.Equal(1, await ItemRow(page, grandchildId).CountAsync());
                Assert.Equal(0, await ItemRow(page, fixture.ArchivedItemId).CountAsync());
                await page.Locator("#includeArchived").CheckAsync();
                await page.Locator("#wbs-search").FillAsync("UI-ARCHIVED-ITEM");
                await filter.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm", Exact = true }).ClickAsync();
                Assert.Equal(1, await ItemRow(page, fixture.ArchivedItemId).CountAsync());
                Assert.Equal(0, await ItemRow(page, fixture.ItemId).CountAsync());
                Assert.Equal(400, (await GetAsync(page, $"/Wbs?projectId={fixture.ActiveId}&level=4")).Status);
                Assert.Equal(400, (await GetAsync(page, $"/Wbs?projectId={fixture.ActiveId}&itemStatus=Archived")).Status);
            });
        }
        finally
        {
            await using var db = fixture.OpenDb();
            var added = await db.WorkItems.Where(item => item.Id == grandchildId || item.Id == siblingId).ToListAsync();
            db.WorkItems.RemoveRange(added);
            await db.SaveChangesAsync();
        }
    }

    [Fact]
    public async Task DetailFilters_ShowTwoRowsAndResetOnlyForActiveFilters()
    {
        await RunWithPageAsync("Project Director", async page =>
        {
            var url = $"{fixture.BaseUrl}/Wbs?projectId={fixture.ActiveId}";
            foreach (var (query, expected) in new[]
            {
                ("", false), ("&search=%20%20", false), ("&search=UI", true),
                ("&itemStatus=OnHold", true), ("&level=2", true), ("&includeArchived=true", true)
            })
            {
                await page.GotoAsync(url + query);
                var filter = page.Locator("form").Filter(new() { Has = page.Locator("#wbs-search") });
                Assert.Equal(expected ? 1 : 0, await filter.GetByRole(AriaRole.Link, new() { Name = "Xóa lọc", Exact = true }).CountAsync());
                foreach (var width in new[] { 1024, 1440 })
                {
                    await page.SetViewportSizeAsync(width, 900);
                    Assert.True(await filter.EvaluateAsync<bool>(@"form => {
                        const search = form.querySelector('#wbs-search'), searchRect = search.getBoundingClientRect();
                        const buttons = [...search.parentElement.querySelectorAll('.btn')];
                        const filterControls = [...form.querySelectorAll('#wbs-item-status, #wbs-level, #includeArchived')];
                        const style = getComputedStyle(search), context = document.createElement('canvas').getContext('2d');
                        context.font = style.font;
                        const available = search.clientWidth - parseFloat(style.paddingLeft) - parseFloat(style.paddingRight);
                        return search.placeholder === 'Tìm theo mã, tên hạng mục hoặc giai đoạn...' &&
                            context.measureText(search.placeholder).width <= available &&
                            filterControls.every(control => control.getBoundingClientRect().bottom < searchRect.top) &&
                            buttons.every(button => Math.abs(button.getBoundingClientRect().top - searchRect.top) < 1 &&
                                getComputedStyle(button).whiteSpace === 'nowrap' && button.scrollWidth <= button.clientWidth) &&
                            (buttons.length < 2 || Math.abs(buttons[1].getBoundingClientRect().left -
                                buttons[0].getBoundingClientRect().right - 8) < 1);
                    }"));
                }
            }
        });
    }

    [Fact]
    public async Task Unknown_role_is_default_denied()
    {
        await RunWithPageAsync("NoRole", async page =>
        {
            AssertDenied(await GetAsync(page, "/Wbs"));
            AssertDenied(await GetAsync(page, $"/Wbs?projectId={fixture.ActiveId}"));
            var before = await SnapshotAsync();
            await AssertDeniedPostAsync(page, "/Wbs/CreatePhase", new() { ["ProjectId"] = fixture.ActiveId.ToString(), ["Name"] = "denied", ["SequenceOrder"] = "1" });
            Assert.Equal(before, await SnapshotAsync());
        });
    }

    [Fact]
    public async Task Inactive_user_cannot_access_or_write()
    {
        await RunWithPageAsync("Inactive", async page =>
        {
            AssertDenied(await GetAsync(page, "/Wbs"));
            AssertDenied(await GetAsync(page, $"/Wbs?projectId={fixture.ActiveId}"));
            var before = await SnapshotAsync();
            await AssertDeniedPostAsync(page, "/Wbs/CreatePhase", new() { ["ProjectId"] = fixture.ActiveId.ToString(), ["Name"] = "denied", ["SequenceOrder"] = "1" });
            Assert.Equal(before, await SnapshotAsync());
        });
    }

    [Fact]
    public async Task Inactive_membership_and_invalid_edit_posts_do_not_disclose_data()
    {
        await RunWithPageAsync("InactiveMember", async page =>
        {
            Assert.Equal(404, (await GetAsync(page, $"/Wbs?projectId={fixture.InactiveMemberId}")).Status);
            await page.GotoAsync($"{fixture.BaseUrl}/Wbs?projectId={fixture.ActiveId}");
            await using var db = fixture.OpenDb();
            var member = await db.ProjectMembers.SingleAsync(m => m.ProjectId == fixture.ActiveId && m.UserId == db.Users.Single(u => u.Email == fixture.Emails["InactiveMember"]).Id);
            member.IsActive = false;
            await db.SaveChangesAsync();
            try
            {
                var before = await SnapshotAsync();
                Assert.Equal(404, (await GetAsync(page, $"/Wbs?projectId={fixture.ActiveId}")).Status);
                foreach (var (action, id) in new[] { ("EditPhase", fixture.PhaseId), ("EditItem", fixture.ItemId) })
                {
                    var result = await PostAsync(page, $"/Wbs/{action}/{id}", new()
                    {
                        ["Id"] = id.ToString(), ["ProjectId"] = fixture.ActiveId.ToString(),
                        ["Name"] = "", ["SequenceOrder"] = "not-a-number"
                    });
                    Assert.Equal(404, result.Status);
                    Assert.DoesNotContain("UI phase", await result.TextAsync());
                    Assert.DoesNotContain("UI root", await result.TextAsync());
                    var spoof = await PostAsync(page, $"/Wbs/{action}/{id}", new()
                    {
                        ["Id"] = id.ToString(), ["ProjectId"] = fixture.OutsideId.ToString(),
                        ["Name"] = "", ["SequenceOrder"] = "not-a-number"
                    });
                    Assert.Equal(404, spoof.Status);
                }
                Assert.Equal(before, await SnapshotAsync());
            }
            finally { member.IsActive = true; await db.SaveChangesAsync(); }
        });
    }

    [Fact]
    public async Task Client_organization_mismatch_blocks_active_membership()
    {
        await RunWithPageAsync("Mismatch", async page =>
        {
            await page.GotoAsync($"{fixture.BaseUrl}/Wbs");
            Assert.Equal(0, await page.Locator("section.card").Filter(new() { HasText = "UI-ACTIVE" }).CountAsync());
            Assert.Equal(404, (await GetAsync(page, $"/Wbs?projectId={fixture.ActiveId}")).Status);
            var before = await SnapshotAsync();
            await AssertDeniedPostAsync(page, "/Wbs/UpdateStatus", new() { ["id"] = fixture.ItemId.ToString(), ["status"] = "Completed" });
            Assert.Equal(before, await SnapshotAsync());
        });
    }

    [Theory]
    [InlineData("AdminPM")]
    [InlineData("AdminPD")]
    public async Task Admin_combined_role_keeps_admin_restrictions(string account)
    {
        await RunWithPageAsync(account, async page =>
        {
            Assert.Equal(200, (await page.GotoAsync($"{fixture.BaseUrl}/Wbs?projectId={fixture.ActiveId}"))!.Status);
            await AssertDetailControlsAsync(page, false, false, true, readOnly: false);
            await AssertGetAllowedAsync(page, $"/Wbs/CreatePhase?projectId={fixture.ActiveId}", false);
            await AssertGetAllowedAsync(page, $"/Wbs/CreateItem?projectId={fixture.ActiveId}", false);
            await AssertGetAllowedAsync(page, $"/Wbs/EditPhase/{fixture.PhaseId}", false);
            await AssertGetAllowedAsync(page, $"/Wbs/EditItem/{fixture.ItemId}", false);
            var before = await SnapshotAsync();
            await AssertDeniedPostAsync(page, "/Wbs/CreatePhase", new() { ["ProjectId"] = fixture.ActiveId.ToString(), ["Name"] = "denied", ["SequenceOrder"] = "9" });
            await AssertDeniedPostAsync(page, "/Wbs/CreateItem", new() { ["ProjectId"] = fixture.ActiveId.ToString(), ["ProjectPhaseId"] = fixture.PhaseId.ToString(), ["WbsCode"] = "DENIED", ["Name"] = "denied", ["SequenceOrder"] = "1" });
            await AssertDeniedPostAsync(page, "/Wbs/UpdateStatus", new() { ["id"] = fixture.ItemId.ToString(), ["status"] = "Completed" });
            Assert.Equal(before, await SnapshotAsync());
            await ItemRow(page, fixture.ItemId).GetByRole(AriaRole.Button, new() { Name = "Lưu trữ", Exact = true }).ClickAsync();
            await SetArchivedFilterAsync(page, true);
            await ItemRow(page, fixture.ChildId).GetByRole(AriaRole.Button, new() { Name = "Khôi phục", Exact = true }).ClickAsync();
        });
    }

    private async Task CreateAndEditAsync(IPage page, string role)
    {
        var suffix = role.Replace(" ", "-");
        await page.GetByRole(AriaRole.Link, new() { Name = "Thêm giai đoạn", Exact = true }).ClickAsync();
        await page.Locator("#Name").FillAsync($"UI created {suffix}");
        await page.Locator("#SequenceOrder").FillAsync("20");
        await page.GetByRole(AriaRole.Button, new() { Name = "Lưu", Exact = true }).ClickAsync();
        Assert.Contains($"UI created {suffix}", await page.Locator("body").InnerTextAsync());
        var phase = page.Locator("section.card").Filter(new() { HasText = $"UI created {suffix}" });
        await phase.GetByRole(AriaRole.Link, new() { Name = "Sửa" }).ClickAsync();
        await page.Locator("#Name").FillAsync($"UI edited phase {suffix}");
        await page.GetByRole(AriaRole.Button, new() { Name = "Lưu thay đổi", Exact = true }).ClickAsync();
        Assert.Contains($"UI edited phase {suffix}", await page.Locator("body").InnerTextAsync());
        await page.GetByRole(AriaRole.Link, new() { Name = "Thêm hạng mục WBS" }).ClickAsync();
        await page.Locator("#ProjectPhaseId").SelectOptionAsync(fixture.PhaseId.ToString());
        await page.Locator("#WbsCode").FillAsync($"UI-CREATED-{suffix}");
        await page.Locator("#Name").FillAsync($"UI item {suffix}");
        await page.Locator("#SequenceOrder").FillAsync("20");
        await page.GetByRole(AriaRole.Button, new() { Name = "Lưu", Exact = true }).ClickAsync();
        Assert.Contains($"UI-CREATED-{suffix}", await page.Locator("body").InnerTextAsync());
        await ItemRow(page, fixture.ItemId).GetByRole(AriaRole.Link, new() { Name = "Sửa" }).ClickAsync();
        await page.Locator("#Name").FillAsync("UI root edited");
        await page.GetByRole(AriaRole.Button, new() { Name = "Lưu thay đổi", Exact = true }).ClickAsync();
        Assert.Contains("UI root edited", await page.Locator("body").InnerTextAsync());
        await ItemRow(page, fixture.ItemId).GetByRole(AriaRole.Link, new() { Name = "Sửa" }).ClickAsync();
        await page.Locator("#Name").FillAsync("UI root");
        await page.GetByRole(AriaRole.Button, new() { Name = "Lưu thay đổi", Exact = true }).ClickAsync();
    }

    private static ILocator ItemRow(IPage page, int id) =>
        page.Locator($"li.list-group-item:has(> div input[name=id][value='{id}']) > div:first-child");

    private static async Task SetArchivedFilterAsync(IPage page, bool enabled)
    {
        var originalUrl = page.Url;
        if (enabled) await page.Locator("#includeArchived").CheckAsync();
        else await page.Locator("#includeArchived").UncheckAsync();
        await page.WaitForTimeoutAsync(250);
        Assert.Equal(originalUrl, page.Url);
        var navigation = page.WaitForURLAsync(url => url.Contains("includeArchived=true", StringComparison.OrdinalIgnoreCase) == enabled);
        await page.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm", Exact = true }).ClickAsync();
        await navigation;
    }

    private static async Task AssertDetailControlsAsync(IPage page, bool structure, bool status, bool archived, bool readOnly)
    {
        Assert.Equal(structure ? 1 : 0, await page.GetByRole(AriaRole.Link, new() { Name = "Thêm giai đoạn", Exact = true }).CountAsync());
        Assert.Equal(structure ? 1 : 0, await page.GetByRole(AriaRole.Link, new() { Name = "Thêm hạng mục WBS", Exact = true }).CountAsync());
        Assert.Equal(status, await page.Locator("select[name=status]").CountAsync() > 0);
        Assert.Equal(archived ? 1 : 0, await page.Locator("#includeArchived").CountAsync());
        Assert.Equal(archived && !readOnly, await page.Locator("form[action*='/ArchiveItem']").CountAsync() > 0);
        Assert.Equal(structure, await page.Locator("a[href*='/Wbs/EditPhase/']").CountAsync() > 0);
        Assert.Equal(structure, await page.Locator("a[href*='/Wbs/EditItem/']").CountAsync() > 0);
        if (readOnly) Assert.Contains("Dự án chỉ đọc", await page.Locator("body").InnerTextAsync());
    }

    private async Task RunWithPageAsync(string name, Func<IPage, Task> test)
    {
        await using var context = await fixture.Browser.NewContextAsync();
        IPage? page = null;
        try { page = await fixture.LoginAsync(context, name); await test(page); }
        catch
        {
            var directory = Path.Combine(fixture.Root, "tests", "WbsUi.Tests", "TestResults");
            Directory.CreateDirectory(directory);
            page ??= context.Pages.LastOrDefault();
            if (page is not null) await page.ScreenshotAsync(new() { Path = Path.Combine(directory, $"{name.Replace(" ", "-")}-failure.png"), FullPage = true });
            fixture.SaveLog(name.Replace(" ", "-"));
            throw;
        }
    }

    private async Task<IAPIResponse> GetAsync(IPage page, string path) =>
        await page.Context.APIRequest.GetAsync(fixture.BaseUrl + path, new() { MaxRedirects = 0 });

    private async Task<IAPIResponse> PostAsync(IPage page, string path, Dictionary<string, string> form)
    {
        var token = await page.Locator("form[action*='/Account/Logout'] input[name='__RequestVerificationToken']").First.GetAttributeAsync("value");
        Assert.False(string.IsNullOrEmpty(token));
        form["__RequestVerificationToken"] = token!;
        var data = page.Context.APIRequest.CreateFormData();
        foreach (var (key, value) in form) data.Append(key, value);
        return await page.Context.APIRequest.PostAsync(fixture.BaseUrl + path, new() { Form = data, MaxRedirects = 0 });
    }

    private async Task AssertDeniedPostAsync(IPage page, string path, Dictionary<string, string> form) =>
        AssertDenied(await PostAsync(page, path, form));

    private async Task AssertGetAllowedAsync(IPage page, string path, bool allowed)
    {
        var response = await GetAsync(page, path);
        if (allowed) Assert.Equal(200, response.Status);
        else AssertDenied(response);
    }

    private static void AssertDenied(IAPIResponse response)
    {
        Assert.Equal(302, response.Status);
        Assert.Contains("/Account/AccessDenied", response.Headers["location"], StringComparison.OrdinalIgnoreCase);
    }

    private async Task<string[]> SnapshotAsync()
    {
        await using var db = fixture.OpenDb();
        var phases = await db.ProjectPhases.AsNoTracking().OrderBy(x => x.Id)
            .Select(x => $"P:{x.Id}:{x.ProjectId}:{x.Name}:{x.SequenceOrder}:{x.Status}:{x.IsArchived}:{x.ArchiveGroupId}:{x.StatusBeforeArchive}").ToArrayAsync();
        var items = await db.WorkItems.AsNoTracking().OrderBy(x => x.Id)
            .Select(x => $"I:{x.Id}:{x.ProjectId}:{x.ProjectPhaseId}:{x.ParentWorkItemId}:{x.WbsCode}:{x.Name}:{x.Description}:{x.SequenceOrder}:{x.Level}:{x.Status}:{x.IsArchived}:{x.ArchiveGroupId}:{x.StatusBeforeArchive}").ToArrayAsync();
        return phases.Concat(items).ToArray();
    }
}
