using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.Services;
using ConstructionProjectManagement.ViewModels;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using Task = System.Threading.Tasks.Task;
using WorkTask = ConstructionProjectManagement.Models.Task;

namespace WbsUi.Tests;

public sealed class Task08UiTests(WbsUiFixture fixture) : IClassFixture<WbsUiFixture>
{
    [Fact]
    public async Task MaterialForms_CancelPreservesFiltersAndTabsWithoutSaving()
    {
        var setup = await Prepare();
        int editingId;
        var editingCode = setup.Marker + "-X19";
        await using (var db = fixture.OpenDb())
        {
            for (var index = 0; index < 20; index++)
            {
                var code = $"{setup.Marker}-X{index:D2}";
                db.Materials.Add(new Material { MaterialCode = code, Name = code, NormalizedName = code, Unit = "kg" });
            }
            await db.SaveChangesAsync();
            editingId = (await db.Materials.SingleAsync(item => item.MaterialCode == editingCode)).Id;
        }
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Admin");
        await page.AddInitScriptAsync(@"window.materialReturnShift = 0; window.materialShiftDetails = [];
            new PerformanceObserver(list => {
                for (const entry of list.getEntries()) if (!entry.hadRecentInput &&
                    entry.sources.some(source => source.node && source.node !== document.body && source.node !== document.documentElement &&
                        source.previousRect.width > 0 && source.previousRect.height > 0 &&
                        source.currentRect.width > 0 && source.currentRect.height > 0)) {
                    window.materialReturnShift += entry.value;
                    window.materialShiftDetails.push({value: entry.value, sources: entry.sources.map(source => ({
                        tag: source.node?.tagName, id: source.node?.id, className: source.node?.className,
                        previous: source.previousRect, current: source.currentRect
                    }))});
                }
            }).observe({ type: 'layout-shift', buffered: true });");
        var posts = 0;
        page.Request += (_, request) =>
        {
            if (request.Method == "POST" && new Uri(request.Url).AbsolutePath.StartsWith("/Materials", StringComparison.OrdinalIgnoreCase))
                Interlocked.Increment(ref posts);
        };
        var catalogUrl = $"/Materials?catalogKeyword={setup.Marker}&catalogStatus=active&catalogPage=2&requestKeyword={setup.Marker}&requestPage=1";
        await page.GotoAsync(fixture.BaseUrl + catalogUrl);
        var row = page.Locator($"#material-catalog-rows tr[data-material-id='{editingId}']");
        await row.GetByRole(AriaRole.Link, new() { Name = "Sửa", Exact = true }).ClickAsync();
        await page.Locator("#Name").FillAsync("Không lưu");
        async Task CancelAndVerify(string saveLabel, string expectedTab)
        {
            var save = page.GetByRole(AriaRole.Button, new() { Name = saveLabel, Exact = true });
            foreach (var width in new[] { 375, 1440 })
            {
                await page.SetViewportSizeAsync(width, 900);
                Assert.True(await save.EvaluateAsync<bool>(@"save => {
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
            await page.GetByRole(AriaRole.Link, new() { Name = "Hủy", Exact = true }).ClickAsync();
            await page.WaitForURLAsync(url => new Uri(url).AbsolutePath == "/Materials");
            Assert.True(await page.Locator(expectedTab).IsVisibleAsync());
            await page.WaitForTimeoutAsync(300);
            Assert.Equal(0, await page.EvaluateAsync<int>("Math.round(window.scrollY)"));
            Assert.NotEqual(expectedTab[1..], await page.EvaluateAsync<string>("document.activeElement.id"));
            Assert.False(await page.Locator(expectedTab).EvaluateAsync<bool>("panel => panel.matches(':focus-visible')"));
            Assert.True(await page.EvaluateAsync<double>("window.materialReturnShift") < 0.1,
                await page.EvaluateAsync<string>("JSON.stringify(window.materialShiftDetails)"));
            Assert.Contains("catalogKeyword=" + setup.Marker, page.Url);
            Assert.Contains("catalogStatus=active", page.Url);
            Assert.Contains("catalogPage=2", page.Url);
            Assert.Contains("requestKeyword=" + setup.Marker, page.Url);
            Assert.Contains("requestPage=1", page.Url);
        }
        await CancelAndVerify("Lưu", "#material-catalog-tab");
        await row.GetByRole(AriaRole.Link, new() { Name = "Nhập / điều chỉnh" }).ClickAsync();
        await page.Locator("#Reason").FillAsync("Không lưu");
        await CancelAndVerify("Lưu", "#material-catalog-tab");
        await page.Locator("#material-groups-button").ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Thêm vật tư", Exact = true }).ClickAsync();
        await page.Locator("#Name").FillAsync("Không lưu");
        await CancelAndVerify("Lưu", "#material-groups-tab");
        await page.Locator("#material-requests-button").ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Tạo yêu cầu", Exact = true }).ClickAsync();
        await page.Locator("#Notes").FillAsync("Không lưu");
        await CancelAndVerify("Lưu phiếu", "#material-requests-tab");
        var requestRow = page.Locator($"#material-request-rows tr[data-request-id='{setup.PendingId}']");
        await requestRow.GetByRole(AriaRole.Link, new() { Name = "Sửa phiếu" }).ClickAsync();
        await page.Locator("#Notes").FillAsync("Không lưu");
        await CancelAndVerify("Lưu phiếu", "#material-requests-tab");
        Assert.Equal(0, posts);
        await using var verify = fixture.OpenDb();
        Assert.Equal(editingCode, (await verify.Materials.SingleAsync(item => item.Id == editingId)).Name);
        Assert.Equal(setup.Marker, (await verify.MaterialRequests.SingleAsync(item => item.Id == setup.PendingId)).Notes);
    }

    [Fact]
    public async Task MaterialCategoryModals_CancelKeepsTabAndDoesNotSave()
    {
        var marker = "CANCEL-GROUP-" + Guid.NewGuid().ToString("N");
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Admin");
        await page.GotoAsync(fixture.BaseUrl + "/Materials?groupStatus=active&groupKeyword=Th%C3%A9p#material-groups-tab");
        await page.WaitForFunctionAsync("() => location.hash === '#material-groups-tab'");
        var originalUrl = page.Url;
        var modal = page.Locator("#material-category-modal");
        var panel = page.Locator("#material-groups-tab");
        var position = await panel.EvaluateAsync<double[]>("el => [el.getBoundingClientRect().x, el.getBoundingClientRect().width, el.getBoundingClientRect().y]");
        await page.GetByRole(AriaRole.Button, new() { Name = "Tạo nhóm vật tư" }).ClickAsync();
        await modal.Locator("#Name").FillAsync(marker);
        async Task CancelModal()
        {
            var openPosition = await panel.EvaluateAsync<double[]>("el => [el.getBoundingClientRect().x, el.getBoundingClientRect().width, el.getBoundingClientRect().y]");
            for (var index = 0; index < position.Length; index++) Assert.InRange(Math.Abs(openPosition[index] - position[index]), 0, 1);
            var save = modal.GetByRole(AriaRole.Button, new() { Name = "Lưu", Exact = true });
            Assert.True(await save.EvaluateAsync<bool>(@"save => {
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
            await modal.GetByRole(AriaRole.Button, new() { Name = "Hủy", Exact = true }).ClickAsync();
            await modal.WaitForAsync(new() { State = WaitForSelectorState.Hidden });
            var closedPosition = await panel.EvaluateAsync<double[]>("el => [el.getBoundingClientRect().x, el.getBoundingClientRect().width, el.getBoundingClientRect().y]");
            for (var index = 0; index < position.Length; index++) Assert.InRange(Math.Abs(closedPosition[index] - position[index]), 0, 1);
            Assert.Equal(originalUrl, page.Url);
            Assert.True(await page.Locator("#material-groups-tab").IsVisibleAsync());
        }
        await CancelModal();
        var row = page.Locator("#material-groups-tab tr").Filter(new() { HasText = "Thép & cốt liệu" });
        await row.GetByRole(AriaRole.Button, new() { Name = "Sửa" }).ScrollIntoViewIfNeededAsync();
        position = await panel.EvaluateAsync<double[]>("el => [el.getBoundingClientRect().x, el.getBoundingClientRect().width, el.getBoundingClientRect().y]");
        await row.GetByRole(AriaRole.Button, new() { Name = "Sửa" }).ClickAsync();
        await modal.Locator("#Name").FillAsync(marker);
        await CancelModal();
        await using var verify = fixture.OpenDb();
        Assert.False(await verify.MaterialCategories.AnyAsync(item => item.Name == marker));
        Assert.True(await verify.MaterialCategories.AnyAsync(item => item.Name == "Thép & cốt liệu"));
    }

    [Fact]
    public async Task MaterialForm_ReturnAfterValidationFailureAndRejectExternalCancelUrl()
    {
        var setup = await Prepare();
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Admin");
        await page.GotoAsync(fixture.BaseUrl + "/Materials?catalogKeyword=" + setup.Marker);
        await page.GetByRole(AriaRole.Link, new() { Name = "Thêm vật tư", Exact = true }).ClickAsync();
        await page.Locator("#MaterialCode").FillAsync(setup.Marker + "-0");
        await page.Locator("#Name").FillAsync(setup.Marker + "-NEW");
        await page.Locator("#Unit").FillAsync("kg");
        await page.GetByRole(AriaRole.Button, new() { Name = "Lưu", Exact = true }).ClickAsync();
        await page.Locator(".validation-summary-errors").WaitForAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Hủy", Exact = true }).ClickAsync();
        Assert.Contains("catalogKeyword=" + setup.Marker, page.Url);
        Assert.True(await page.Locator("#material-catalog-tab").IsVisibleAsync());
        await page.GotoAsync($"{fixture.BaseUrl}/Materials/Edit/{setup.MaterialId}?returnUrl=https%3A%2F%2Fexample.com");
        Assert.Equal("/Materials", await page.GetByRole(AriaRole.Link, new() { Name = "Hủy", Exact = true }).GetAttributeAsync("href"));
    }

    [Fact]
    public async Task MaterialRequestActions_ShowHeaderActionsAndRejectModal()
    {
        var setup = await Prepare();
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Admin");
        var back = "/Materials?requestKeyword=" + setup.Marker + "#material-requests-tab";
        await page.GotoAsync($"{fixture.BaseUrl}/Materials/Details/{setup.PendingId}?returnUrl={Uri.EscapeDataString(back)}");
        var main = page.Locator("main");
        var header = main.GetByRole(AriaRole.Heading, new() { Name = $"Phiếu vật tư PYC-{setup.PendingId:D4}" }).Locator("..");
        foreach (var label in new[] { "Quản lý vật tư", "Quản lý thiết bị" })
            Assert.Equal(0, await main.GetByRole(AriaRole.Link, new() { Name = label, Exact = true }).CountAsync());
        var buttons = header.Locator(".btn");
        Assert.Equal(new[] { "Sửa phiếu", "Duyệt", "Từ chối", "Quay lại" }, await buttons.AllTextContentsAsync());
        Assert.True(await header.GetByRole(AriaRole.Link, new() { Name = "Sửa phiếu", Exact = true })
            .EvaluateAsync<bool>(@"button => {
                const color = getComputedStyle(button).backgroundColor.match(/\d+/g).map(Number);
                return button.classList.contains('btn-primary') && color[2] > color[1] && color[2] > color[0];
            }"));
        Assert.True(await buttons.EvaluateAllAsync<bool>(@"buttons => buttons.every(button => {
            const style = getComputedStyle(button);
            return ['text-white','text-nowrap','w-auto'].every(c => button.classList.contains(c)) &&
                style.color === 'rgb(255, 255, 255)' &&
                Math.abs(button.getBoundingClientRect().top - buttons[0].getBoundingClientRect().top) < 1;
        })"));
        Assert.Equal(back, await header.GetByRole(AriaRole.Link, new() { Name = "Quay lại", Exact = true }).GetAttributeAsync("href"));
        Assert.Equal(0, await main.Locator("[class*='btn-outline-']").CountAsync());
        foreach (var action in new[] { "Approve", "Reject" })
            Assert.Equal(1, await page.Locator($"form[action*='/Materials/{action}'] input[name='__RequestVerificationToken']").CountAsync());
        var modal = page.Locator("#material-reject-modal");
        await header.GetByRole(AriaRole.Button, new() { Name = "Từ chối", Exact = true }).ClickAsync();
        await modal.WaitForAsync(new() { State = WaitForSelectorState.Visible });
        Assert.Equal("500", await modal.Locator("#rejectionReason").GetAttributeAsync("maxlength"));
        Assert.NotNull(await modal.Locator("#rejectionReason").GetAttributeAsync("required"));
        await modal.GetByRole(AriaRole.Button, new() { Name = "Xác nhận từ chối" }).ClickAsync();
        Assert.False(await modal.Locator("#rejectionReason").EvaluateAsync<bool>("input => input.checkValidity()"));
        await modal.GetByRole(AriaRole.Button, new() { Name = "Hủy", Exact = true }).ClickAsync();
        await modal.WaitForAsync(new() { State = WaitForSelectorState.Hidden });
        await using (var db = fixture.OpenDb())
            Assert.Equal(MaterialRequestStatus.Pending, (await db.MaterialRequests.SingleAsync(item => item.Id == setup.PendingId)).Status);
        await page.GotoAsync($"{fixture.BaseUrl}/Materials/Details/{setup.ApprovedId}?returnUrl={Uri.EscapeDataString(back)}");
        var issueForm = page.Locator("form[action*='/Materials/Issue']");
        Assert.True(await issueForm.GetByRole(AriaRole.Button, new() { Name = "Xuất vật tư" }).IsVisibleAsync());
        Assert.Equal(back, await issueForm.GetByRole(AriaRole.Link, new() { Name = "Hủy", Exact = true }).GetAttributeAsync("href"));
        Assert.Equal(1, await issueForm.Locator("input[name='__RequestVerificationToken']").CountAsync());
    }

    [Theory]
    [InlineData("0")]
    [InlineData("12345.678")]
    public async Task MaterialCategoryDropdown_SelectsActiveGroupAndPreservesInactiveGroupOnEdit(string stock)
    {
        var marker = "SELECT-" + Guid.NewGuid().ToString("N").ToUpperInvariant();
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Admin");
        await page.GotoAsync(fixture.BaseUrl + "/Materials/Create");
        var select = page.Locator("#material-category-select");
        var category = "Thép & cốt liệu";
        await select.SelectOptionAsync(category);
        Assert.Equal(category, await page.Locator("#Category").InputValueAsync());
        await page.Locator("#MaterialCode").FillAsync(marker);
        await page.Locator("#Name").FillAsync(marker);
        await page.Locator("#Unit").FillAsync("kg");
        await page.Locator("#CurrentStock").FillAsync(stock);
        if (stock != "0")
            await page.Locator("#OpeningProjectId").SelectOptionAsync(fixture.ActiveId.ToString());
        await page.GetByRole(AriaRole.Button, new() { Name = "Lưu", Exact = true }).ClickAsync();
        await page.WaitForURLAsync(url => new Uri(url).AbsolutePath == "/Materials");
        int materialId;
        await using (var db = fixture.OpenDb())
        {
            var material = await db.Materials.SingleAsync(item => item.MaterialCode == marker);
            Assert.Equal(category, material.Category);
            materialId = material.Id;
            var group = await db.MaterialCategories.SingleAsync(item => item.Name == category);
            group.IsActive = false;
            await db.SaveChangesAsync();
        }
        try
        {
            await page.GotoAsync($"{fixture.BaseUrl}/Materials/Edit/{materialId}");
            Assert.Equal(category, await page.Locator("#Category").InputValueAsync());
            Assert.Equal(0, await select.Locator("option").Filter(new() { HasText = category }).CountAsync());
            Assert.Equal(decimal.Parse(stock, System.Globalization.CultureInfo.InvariantCulture),
                decimal.Parse(await page.Locator("#CurrentStock").InputValueAsync(), System.Globalization.CultureInfo.InvariantCulture));
            Assert.NotNull(await page.Locator("#CurrentStock").GetAttributeAsync("readonly"));
            await page.GetByRole(AriaRole.Button, new() { Name = "Lưu", Exact = true }).ClickAsync();
            Assert.True(new Uri(page.Url).AbsolutePath == "/Materials", await page.Locator("body").InnerTextAsync());
            await using var db = fixture.OpenDb();
            var updated = await db.Materials.AsNoTracking().SingleAsync(item => item.Id == materialId);
            Assert.Equal(category, updated.Category);
            Assert.Equal(decimal.Parse(stock, System.Globalization.CultureInfo.InvariantCulture), updated.CurrentStock);
        }
        finally
        {
            await using var db = fixture.OpenDb();
            var group = await db.MaterialCategories.SingleAsync(item => item.Name == category);
            group.IsActive = true;
            await db.SaveChangesAsync();
        }
    }

    [Fact]
    public async Task MaterialGroups_CreateRenameFilterAndToggleWithoutReload()
    {
        var marker = "GROUP-" + Guid.NewGuid().ToString("N").ToUpperInvariant();
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Admin");
        await page.GotoAsync(fixture.BaseUrl + "/Materials");
        await page.EvaluateAsync("window.groupSentinel = 1");
        await page.GetByRole(AriaRole.Button, new() { Name = "Tạo nhóm vật tư" }).ClickAsync();
        var modal = page.Locator("#material-category-modal");
        await modal.Locator("#Name").FillAsync(marker);
        await modal.Locator("#Description").FillAsync("Nhóm kiểm thử");
        await modal.GetByRole(AriaRole.Button, new() { Name = "Lưu" }).ClickAsync();
        var panel = page.Locator("#material-groups-tab");
        await panel.Locator("tr").Filter(new() { HasText = marker }).WaitForAsync();
        Assert.EndsWith("#material-groups-tab", page.Url);
        Assert.Equal(1, await page.EvaluateAsync<int>("window.groupSentinel"));
        var search = panel.Locator("#table-search-groupPage");
        await search.FillAsync(marker);
        await panel.Locator("select[name=groupStatus]").SelectOptionAsync("active");
        Assert.DoesNotContain("groupStatus=", page.Url);
        await panel.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("groupStatus=active", StringComparison.Ordinal));
        var row = panel.Locator("tr").Filter(new() { HasText = marker });
        await row.GetByRole(AriaRole.Button, new() { Name = "Sửa" }).ClickAsync();
        await modal.Locator("#Name").FillAsync(marker + "-RENAMED");
        await modal.GetByRole(AriaRole.Button, new() { Name = "Lưu" }).ClickAsync();
        row = panel.Locator("tr").Filter(new() { HasText = marker + "-RENAMED" });
        await row.WaitForAsync();
        await row.GetByRole(AriaRole.Button, new() { Name = "Ngừng hoạt động" }).ClickAsync();
        await row.WaitForAsync(new() { State = WaitForSelectorState.Detached });
        await panel.Locator("select[name=groupStatus]").SelectOptionAsync("inactive");
        await panel.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("groupStatus=inactive", StringComparison.Ordinal));
        row = panel.Locator("tr").Filter(new() { HasText = marker + "-RENAMED" });
        Assert.True(await row.GetByRole(AriaRole.Button, new() { Name = "Kích hoạt" }).IsVisibleAsync());
        await page.ReloadAsync();
        Assert.True(await panel.IsVisibleAsync());
        Assert.Equal("inactive", await panel.Locator("select[name=groupStatus]").InputValueAsync());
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
    public async Task MaterialGroups_RoleVisibilityAndDirectAccess(string role, bool canView, bool canManage)
    {
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, role);
        var response = await page.GotoAsync(fixture.BaseUrl + "/Materials");
        if (canView)
        {
            Assert.Equal(200, response!.Status);
            Assert.True(await page.Locator("#material-groups-button").IsVisibleAsync());
            Assert.Equal(canManage, await page.GetByRole(AriaRole.Button, new() { Name = "Tạo nhóm vật tư" }).IsVisibleAsync());
        }
        else Assert.Equal(403, response!.Status);
        var direct = await page.GotoAsync(fixture.BaseUrl + "/Materials/CreateCategory");
        Assert.Equal(canManage ? 200 : 403, direct!.Status);
    }

    [Fact]
    public async Task MaterialCategoryAndAdjustment_AreAvailableThroughCatalogAndHistory()
    {
        var marker = "GROUP-" + Guid.NewGuid().ToString("N").ToUpperInvariant();
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Admin");
        await page.GotoAsync(fixture.BaseUrl + "/Materials/Create");
        await page.Locator("#MaterialCode").FillAsync(marker);
        await page.Locator("#Name").FillAsync(marker);
        await page.Locator("#Category").FillAsync(marker);
        await page.Locator("#Unit").FillAsync("kg");
        await page.GetByRole(AriaRole.Button, new() { Name = "Lưu", Exact = true }).ClickAsync();
        await page.WaitForURLAsync(url => new Uri(url).AbsolutePath == "/Materials");
        var catalog = page.Locator("#material-catalog-tab");
        await catalog.Locator("#table-search-catalogPage").FillAsync(marker);
        await catalog.Locator("select[name=catalogCategory]").SelectOptionAsync(marker);
        Assert.DoesNotContain("catalogCategory=", page.Url);
        await catalog.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("catalogCategory=", StringComparison.Ordinal));
        var row = catalog.Locator("tr").Filter(new() { HasText = marker });
        Assert.True(await row.IsVisibleAsync());
        await row.GetByRole(AriaRole.Link, new() { Name = "Nhập / điều chỉnh" }).ClickAsync();
        await page.Locator("#ProjectId").SelectOptionAsync(fixture.ActiveId.ToString());
        await page.Locator("#Kind").SelectOptionAsync("Restock");
        await page.Locator("#Quantity").FillAsync("2");
        await page.Locator("#Reason").FillAsync("Nhập bổ sung kiểm thử");
        await page.GetByRole(AriaRole.Button, new() { Name = "Lưu", Exact = true }).ClickAsync();
        await page.WaitForURLAsync(url => new Uri(url).AbsolutePath == "/Materials");
        await using var db = fixture.OpenDb();
        var item = await db.Materials.AsNoTracking().SingleAsync(material => material.MaterialCode == marker);
        Assert.Equal(marker, item.Category);
        Assert.Equal(2m, item.CurrentStock);
        Assert.True(await db.MaterialTransactions.AnyAsync(transaction => transaction.MaterialId == item.Id &&
            transaction.AdjustmentKind == MaterialAdjustmentKind.Restock));
        await page.Locator("#material-history-button").ClickAsync();
        var history = page.Locator("#material-history-transactions");
        await history.Locator("#table-search-transactionPage").FillAsync(marker);
        await history.Locator("select[name=transactionType]").SelectOptionAsync("Adjustment");
        await history.Locator("select[name=transactionAdjustment]").SelectOptionAsync("Restock");
        await history.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("transactionAdjustment=Restock", StringComparison.Ordinal));
        Assert.Contains("Nhập bổ sung", await history.InnerTextAsync());
    }

    [Fact]
    public async Task ProjectResourceTabs_RetainFiltersAndHideWorkerMaterialQuantities()
    {
        var setup = await Prepare();
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Admin");
        await page.GotoAsync($"{fixture.BaseUrl}/Projects/Details/{fixture.ActiveId}#project-materials");
        Assert.True(await page.Locator("#project-materials").IsVisibleAsync());
        await page.EvaluateAsync("window.projectResourcesSentinel = 1");
        await page.Locator("#project-equipment-button").ClickAsync();
        var equipment = page.Locator("#project-equipment");
        var search = equipment.Locator("input[type=search]");
        Assert.True(await equipment.Locator(".table-search-bar").EvaluateAsync<bool>(@"bar => {
            const controls = [...bar.querySelectorAll('input[type=search], select, button[type=submit]')];
            return controls[0].matches('input[type=search]') && controls.at(-1).matches('button[type=submit]');
        }"));
        await search.FillAsync(setup.Marker);
        await equipment.Locator("select[name=projectEquipmentStatus]").SelectOptionAsync("using");
        Assert.DoesNotContain("projectEquipmentStatus=", page.Url);
        await equipment.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains(setup.Marker, StringComparison.Ordinal));
        Assert.Contains("projectEquipmentStatus=using", page.Url);
        Assert.EndsWith("#project-equipment", page.Url);
        Assert.Equal(1, await page.EvaluateAsync<int>("window.projectResourcesSentinel"));
        await page.ReloadAsync();
        Assert.True(await equipment.IsVisibleAsync());
        Assert.Equal(setup.Marker, await search.InputValueAsync());
        await using var workerContext = await fixture.Browser.NewContextAsync();
        var worker = await fixture.LoginAsync(workerContext, "Worker");
        await worker.GotoAsync($"{fixture.BaseUrl}/Projects/Details/{fixture.ActiveId}#project-materials");
        var materials = worker.Locator("#project-materials");
        Assert.True(await materials.IsVisibleAsync());
        Assert.DoesNotContain("Tổng đã xuất", await materials.InnerTextAsync());
        Assert.DoesNotContain("Tổng đã dùng", await materials.InnerTextAsync());
    }

    [Theory]
    [InlineData("/Materials/Create", "#MaterialCode", "Lưu", "#material-catalog-tab")]
    [InlineData("/Materials/CreateRequest", "#Notes", "Lưu phiếu", "#material-requests-tab")]
    public async Task CreateForms_CancelReturnsToTabWithoutSaving_AndButtonsFitTheirLabels(
        string path, string field, string saveLabel, string expectedTab)
    {
        var marker = "CANCEL-" + Guid.NewGuid().ToString("N");
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Admin");
        await page.AddInitScriptAsync(@"window.materialLayoutShift = 0; window.materialLayoutShiftDetails = [];
            new PerformanceObserver(list => {
                for (const entry of list.getEntries()) if (!entry.hadRecentInput &&
                    entry.sources.some(source => source.node && source.node !== document.body && source.node !== document.documentElement &&
                        source.previousRect.width > 0 && source.previousRect.height > 0 &&
                        source.currentRect.width > 0 && source.currentRect.height > 0)) {
                    window.materialLayoutShift += entry.value;
                    window.materialLayoutShiftDetails.push({value: entry.value, sources: entry.sources.map(source => ({
                        tag: source.node?.tagName, id: source.node?.id, className: source.node?.className,
                        previous: source.previousRect, current: source.currentRect
                    }))});
                }
            }).observe({ type: 'layout-shift', buffered: true });");
        await page.GotoAsync(fixture.BaseUrl + path);
        Assert.Equal(0, await page.Locator("main").GetByRole(AriaRole.Link, new() { Name = "Quản lý vật tư", Exact = true }).CountAsync());
        Assert.Equal(0, await page.Locator("main").GetByRole(AriaRole.Link, new() { Name = "Quản lý thiết bị", Exact = true }).CountAsync());
        await page.Locator(field).FillAsync(marker);
        var save = page.GetByRole(AriaRole.Button, new() { Name = saveLabel, Exact = true });
        var cancel = page.GetByRole(AriaRole.Link, new() { Name = "Hủy", Exact = true });
        Assert.True(await save.EvaluateAsync<bool>(@"save => {
            const cancel = save.nextElementSibling;
            const fits = el => {
                const style = getComputedStyle(el), range = document.createRange();
                range.selectNodeContents(el);
                const expected = range.getBoundingClientRect().width + parseFloat(style.paddingLeft) +
                    parseFloat(style.paddingRight) + parseFloat(style.borderLeftWidth) + parseFloat(style.borderRightWidth);
                return Math.abs(el.getBoundingClientRect().width - expected) < 2;
            };
            return cancel?.textContent.trim() === 'Hủy' && fits(save) && fits(cancel) &&
                Math.abs(save.getBoundingClientRect().top - cancel.getBoundingClientRect().top) < 1;
        }"));
        await cancel.ClickAsync();
        await page.WaitForURLAsync(url => new Uri(url).AbsolutePath == "/Materials");
        Assert.True(await page.Locator(expectedTab).IsVisibleAsync());
        Assert.Equal("", new Uri(page.Url).Fragment);
        Assert.Equal(expectedTab == "#material-requests-tab" ? "?materialTab=requests" : "", new Uri(page.Url).Query);
        Assert.Equal(0, await page.EvaluateAsync<int>("Math.round(window.scrollY)"));
        Assert.NotEqual(expectedTab[1..], await page.EvaluateAsync<string>("document.activeElement.id"));
        await page.WaitForTimeoutAsync(300);
        var shift = await page.EvaluateAsync<double>("window.materialLayoutShift");
        Assert.True(shift < 0.1, await page.EvaluateAsync<string>("JSON.stringify(window.materialLayoutShiftDetails)"));
        await page.Locator(expectedTab).EvaluateAsync("panel => panel.focus({ preventScroll: true })");
        Assert.True(await page.Locator(expectedTab).EvaluateAsync<bool>(@"panel => {
            const style = getComputedStyle(panel);
            return style.outlineStyle === 'none' || style.outlineColor === 'rgb(134, 183, 254)';
        }"));
        await page.ReloadAsync();
        Assert.True(await page.Locator(expectedTab).IsVisibleAsync());
        if (expectedTab == "#material-requests-tab")
        {
            await page.Locator("#table-search-requestPage").FillAsync(marker);
            await page.Locator("#table-search-requestPage").PressAsync("Enter");
            await page.WaitForURLAsync(url => url.Contains("requestKeyword=" + marker, StringComparison.Ordinal));
            await page.Locator("#material-catalog-button").ClickAsync();
            await page.GoBackAsync();
            await page.WaitForFunctionAsync("() => document.querySelector('#material-requests-tab').classList.contains('active')");
            Assert.Equal("?materialTab=requests", new Uri(page.Url).Query);
        }
        await using var db = fixture.OpenDb();
        Assert.False(await db.Materials.AnyAsync(item => item.MaterialCode == marker));
        Assert.False(await db.MaterialRequests.AnyAsync(item => item.Notes == marker));
    }

    [Theory]
    [InlineData(375)]
    [InlineData(1440)]
    public async Task MaterialsIndex_ShellIsStableWhileStylesheetLoads(int width)
    {
        await using var context = await fixture.Browser.NewContextAsync(new() { ViewportSize = new() { Width = width, Height = 900 } });
        var page = await fixture.LoginAsync(context, "Admin");
        var stylesheetRequested = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseStylesheet = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await page.RouteAsync("**/css/site.css**", async route =>
        {
            stylesheetRequested.TrySetResult();
            await releaseStylesheet.Task;
            await route.ContinueAsync();
        });
        double[] initial;
        try
        {
            await page.GotoAsync(fixture.BaseUrl + "/Materials?materialTab=requests", new() { WaitUntil = WaitUntilState.Commit });
            await stylesheetRequested.Task.WaitAsync(TimeSpan.FromSeconds(10));
            await page.Locator(".topbar").WaitForAsync(new() { State = WaitForSelectorState.Attached });
            await page.WaitForFunctionAsync("() => !!document.querySelector('link[href*=\"bootstrap.min.css\"]').sheet");
            initial = await page.EvaluateAsync<double[]>(@"() => {
                const sidebar = document.querySelector('.sidebar').getBoundingClientRect();
                const topbar = document.querySelector('.topbar').getBoundingClientRect();
                return [sidebar.x, sidebar.width, topbar.x, topbar.width, topbar.height];
            }");
        }
        finally
        {
            releaseStylesheet.TrySetResult();
        }
        await page.WaitForLoadStateAsync();
        Assert.True(await page.Locator("#material-requests-tab").IsVisibleAsync());
        var final = await page.EvaluateAsync<double[]>(@"() => {
            const sidebar = document.querySelector('.sidebar').getBoundingClientRect();
            const topbar = document.querySelector('.topbar').getBoundingClientRect();
            return [sidebar.x, sidebar.width, topbar.x, topbar.width, topbar.height];
        }");
        Assert.All(initial.Zip(final), pair => Assert.InRange(Math.Abs(pair.First - pair.Second), 0, 1));
    }

    [Fact]
    public async Task HistoryTabs_FilterAndPageIndependentlyWithinMaterialIndex()
    {
        var setup = await Prepare();
        await using (var db = fixture.OpenDb())
        {
            var admin = await db.Users.SingleAsync(user => user.Email == fixture.Emails["Admin"]);
            for (var i = 0; i < 25; i++)
                db.MaterialTransactions.Add(new MaterialTransaction { MaterialId = setup.MaterialId,
                    ProjectId = fixture.ActiveId, PerformedById = admin.Id, Type = MaterialTransactionType.Receipt,
                    Quantity = 1, QuantityBefore = 10 + i, QuantityAfter = 11 + i });
            db.MaterialAuditLogs.Add(new MaterialAuditLog { EntityType = "MaterialRequest", EntityId = setup.PendingId,
                ProjectId = fixture.ActiveId, Action = "TEST-TABS", PerformedByUserId = admin.Id, Detail = setup.Marker });
            await db.SaveChangesAsync();
        }
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Admin");
        await page.GotoAsync(fixture.BaseUrl + "/Materials");
        await page.EvaluateAsync("window.materialHistoryTest = 1");
        await page.Locator("#material-history-button").ClickAsync();
        var transactions = page.Locator("#material-history-transactions");
        var audit = page.Locator("#material-history-audit");
        Assert.True(await transactions.IsVisibleAsync());
        await transactions.Locator("#table-search-transactionPage").FillAsync(setup.Marker + "-0");
        await transactions.Locator("select[name=transactionType]").SelectOptionAsync("Receipt");
        await transactions.Locator("select[name=transactionProject]").SelectOptionAsync(fixture.ActiveId.ToString());
        await page.WaitForTimeoutAsync(250);
        Assert.DoesNotContain("transactionType=", page.Url);
        await transactions.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("transactionType=Receipt", StringComparison.Ordinal));
        Assert.Contains("trên tổng 26 mục", await transactions.Locator(".table-pagination").InnerTextAsync());
        await transactions.Locator(".table-pagination").GetByRole(AriaRole.Link, new() { Name = "2", Exact = true }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("transactionPage=2", StringComparison.Ordinal));
        Assert.Contains("Hiển thị 21–26", await transactions.Locator(".table-pagination").InnerTextAsync());

        await page.Locator("#material-history-audit-button").ClickAsync();
        await audit.Locator("#table-search-auditPage").FillAsync(setup.Marker);
        await audit.Locator("select[name=auditEntity]").SelectOptionAsync("MaterialRequest");
        await audit.Locator("select[name=auditAction]").SelectOptionAsync("TEST-TABS");
        await audit.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("auditAction=TEST-TABS", StringComparison.Ordinal));
        Assert.Contains("transactionPage=2", page.Url);
        Assert.EndsWith("#material-history-audit", page.Url);
        Assert.Contains("TEST-TABS", await audit.Locator("#material-audit").InnerTextAsync());
        Assert.Equal(1, await page.EvaluateAsync<int>("window.materialHistoryTest"));
        await page.ReloadAsync();
        Assert.True(await audit.IsVisibleAsync());
        Assert.Equal("TEST-TABS", await audit.Locator("select[name=auditAction]").InputValueAsync());
        await page.Locator("#material-history-transactions-button").ClickAsync();
        Assert.Contains("Hiển thị 21–26", await transactions.Locator(".table-pagination").InnerTextAsync());
        Assert.Equal("Receipt", await transactions.Locator("select[name=transactionType]").InputValueAsync());
    }

    [Fact]
    public async Task MaterialsTabs_FiltersApplyOnSubmitAndKeepIndependentStateWithoutReload()
    {
        var setup = await Prepare();
        await using (var db = fixture.OpenDb())
        {
            for (var i = 0; i < 25; i++)
            {
                var name = $"{setup.Marker}-PAGE-{i:D2}";
                db.Materials.Add(new Material { MaterialCode = name, Name = name, NormalizedName = name,
                    Unit = "kg", IsActive = true });
            }
            await db.SaveChangesAsync();
        }
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Admin");
        await page.GotoAsync(fixture.BaseUrl + "/Materials");
        await page.EvaluateAsync("window.materialTestSentinel = 1");
        var catalog = page.Locator("#material-catalog-tab");
        var initialRows = await catalog.Locator("#material-catalog-rows").InnerTextAsync();
        await catalog.Locator("#table-search-catalogPage").FillAsync(setup.Marker + "-PAGE");
        await catalog.Locator("select[name=catalogStatus]").SelectOptionAsync("active");
        await catalog.Locator("select[name=catalogUnit]").SelectOptionAsync("kg");
        await page.WaitForTimeoutAsync(250);
        Assert.DoesNotContain("catalogStatus=", page.Url);
        Assert.Equal(initialRows, await catalog.Locator("#material-catalog-rows").InnerTextAsync());
        await catalog.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("catalogStatus=active", StringComparison.Ordinal));
        Assert.Equal(1, await page.EvaluateAsync<int>("window.materialTestSentinel"));
        Assert.Contains("trên tổng 25 mục", await catalog.Locator(".table-pagination").InnerTextAsync());
        await catalog.Locator(".table-pagination").GetByRole(AriaRole.Link, new() { Name = "2", Exact = true }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("catalogPage=2", StringComparison.Ordinal));
        Assert.Contains("Hiển thị 21–25", await catalog.Locator(".table-pagination").InnerTextAsync());
        Assert.EndsWith("#material-catalog-tab", page.Url);

        await page.Locator("#material-requests-button").ClickAsync();
        var requests = page.Locator("#material-requests-tab");
        await requests.Locator("#table-search-requestPage").FillAsync("#" + setup.PendingId);
        await requests.Locator("select[name=requestStatus]").SelectOptionAsync("Pending");
        await requests.Locator("select[name=requestProject]").SelectOptionAsync(fixture.ActiveId.ToString());
        await requests.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("requestStatus=Pending", StringComparison.Ordinal));
        Assert.EndsWith("#material-requests-tab", page.Url);
        Assert.Contains("catalogPage=2", page.Url);
        Assert.Contains("catalogStatus=active", page.Url);
        Assert.True(await requests.Locator($"tr[data-request-id='{setup.PendingId}']").IsVisibleAsync());
        Assert.Equal(1, await page.EvaluateAsync<int>("window.materialTestSentinel"));
        await page.ReloadAsync();
        Assert.True(await requests.IsVisibleAsync());
        Assert.Equal("Pending", await requests.Locator("select[name=requestStatus]").InputValueAsync());
        await page.Locator("#material-catalog-button").ClickAsync();
        Assert.Contains("Hiển thị 21–25", await catalog.Locator(".table-pagination").InnerTextAsync());
        Assert.Equal("kg", await catalog.Locator("select[name=catalogUnit]").InputValueAsync());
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
    public async Task EightRoles_MenuButtonsAndRealEndpointsRespectPermissions(string role, bool catalog,
        bool creates, bool reviews, bool issues, bool history)
    {
        var setup = await Prepare();
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, role);
        Assert.Equal(role == "Client Representative" ? 0 : 1,
            await page.Locator("nav a[href='/Materials']").CountAsync());
        var token = await Token(page);
        foreach (var (path, allowed) in new[]
        {
            ("/Materials", role != "Client Representative"), ("/Materials/Create", catalog),
            ($"/Materials/Edit/{setup.MaterialId}", catalog), ("/Materials/CreateRequest", creates),
            ("/Materials/History", history), ($"/Materials/Details/{setup.PendingId}", creates)
        })
            Assert.Equal(allowed ? 200 : 403,
                (await context.APIRequest.GetAsync(fixture.BaseUrl + path, new() { MaxRedirects = 0 })).Status);
        if (creates)
        {
            await page.GotoAsync($"{fixture.BaseUrl}/Materials/Details/{setup.PendingId}");
            Assert.Equal(role is "Admin" or "Project Director" or "Site Manager" ? 1 : 0,
                await page.GetByRole(AriaRole.Link, new() { Name = "Sửa phiếu", Exact = true }).CountAsync());
            Assert.Equal(reviews ? 1 : 0, await page.GetByRole(AriaRole.Button, new() { Name = "Duyệt", Exact = true }).CountAsync());
            Assert.Equal(reviews ? 1 : 0, await page.GetByRole(AriaRole.Button, new() { Name = "Từ chối", Exact = true }).CountAsync());
            await page.GotoAsync($"{fixture.BaseUrl}/Materials/Details/{setup.ApprovedId}");
            Assert.Equal(issues ? 1 : 0, await page.GetByRole(AriaRole.Button, new() { Name = "Xuất vật tư", Exact = true }).CountAsync());
        }
        var save = await Post(context, "/Materials/Create", token, new()
        {
            ["MaterialCode"] = setup.Marker + "-POST", ["Name"] = setup.Marker + "-POST",
            ["Unit"] = "kg", ["CurrentStock"] = "0", ["IsActive"] = "true"
        });
        Assert.Equal(catalog ? 302 : 403, save.Status);
        var create = await Post(context, "/Materials/CreateRequest", token, new()
        {
            ["ProjectId"] = fixture.ActiveId.ToString(), ["Items[0].MaterialId"] = setup.MaterialId.ToString(),
            ["Items[0].QuantityRequested"] = "1"
        });
        Assert.Equal(creates ? 302 : 403, create.Status);
        var approve = await Post(context, "/Materials/Approve", token, new()
        {
            ["id"] = setup.PendingId.ToString(), ["concurrencyStamp"] = setup.PendingStamp
        });
        Assert.Equal(reviews ? 302 : 403, approve.Status);
        var issue = await Post(context, "/Materials/Issue", token, new()
        {
            ["id"] = setup.ApprovedId.ToString(), ["ConcurrencyStamp"] = setup.ApprovedStamp
        });
        Assert.Equal(issues ? 302 : 403, issue.Status);
        if (role != "Client Representative")
        {
            await page.GotoAsync(fixture.BaseUrl + "/Materials");
            Assert.Equal(catalog ? 1 : 0, await page.GetByRole(AriaRole.Link, new() { Name = "Thêm vật tư", Exact = true }).CountAsync());
            Assert.Equal(creates ? 1 : 0, await page.GetByRole(AriaRole.Link, new() { Name = "Tạo yêu cầu", Exact = true }).CountAsync());
            Assert.Equal(role == "Worker" ? 0 : 1, await page.Locator("#material-catalog th").Filter(
                new() { HasText = "Tồn kho chung" }).CountAsync());
            Assert.Equal(role == "Worker" ? 0 : 1, await page.Locator("#material-requests").CountAsync());
            Assert.Equal(history ? 1 : 0, await page.Locator("#material-history-button").CountAsync());
        }
        await using var verify = fixture.OpenDb();
        Assert.Equal(reviews ? MaterialRequestStatus.Approved : MaterialRequestStatus.Pending,
            (await verify.MaterialRequests.SingleAsync(item => item.Id == setup.PendingId)).Status);
        Assert.Equal(issues ? MaterialRequestStatus.Issued : MaterialRequestStatus.Approved,
            (await verify.MaterialRequests.SingleAsync(item => item.Id == setup.ApprovedId)).Status);
    }

    [Fact]
    public async Task RequestForm_AddRemoveReindexFilterTasksAndPersistFractionalQuantities()
    {
        var setup = await Prepare();
        int firstTask, secondTask, secondary;
        await using (var db = fixture.OpenDb())
        {
            var user = await db.Users.SingleAsync(item => item.Email == fixture.Emails["Site Manager"]);
            var p = new Project { ProjectCode = setup.Marker[..30], Name = setup.Marker, Status = ProjectStatus.InProgress };
            db.Projects.Add(p);
            await db.SaveChangesAsync();
            secondary = p.Id;
            db.ProjectMembers.Add(new ProjectMember { ProjectId = secondary, UserId = user.Id });
            var a = new WorkTask { ProjectId = fixture.ActiveId, Title = setup.Marker + "-TASK-A", PlannedEndDate = DateTime.Today.AddDays(10) };
            var b = new WorkTask { ProjectId = secondary, Title = setup.Marker + "-TASK-B", PlannedEndDate = DateTime.Today.AddDays(10) };
            db.Tasks.AddRange(a, b);
            await db.SaveChangesAsync();
            firstTask = a.Id; secondTask = b.Id;
        }
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Site Manager");
        await page.GotoAsync(fixture.BaseUrl + "/Materials/CreateRequest");
        await page.Locator("#ProjectId").SelectOptionAsync(fixture.ActiveId.ToString());
        Assert.Equal(1, await page.Locator($"#TaskId option[value='{firstTask}']").CountAsync());
        Assert.Equal(0, await page.Locator($"#TaskId option[value='{secondTask}']").CountAsync());
        await page.Locator("#TaskId").SelectOptionAsync(firstTask.ToString());
        await page.Locator("#ProjectId").SelectOptionAsync(secondary.ToString());
        Assert.Equal("", await page.Locator("#TaskId").InputValueAsync());
        Assert.Equal(0, await page.Locator($"#TaskId option[value='{firstTask}']").CountAsync());
        await page.Locator("#ProjectId").SelectOptionAsync(fixture.ActiveId.ToString());
        await page.Locator("#TaskId").SelectOptionAsync(firstTask.ToString());
        await page.Locator("#add-material-line").ClickAsync();
        await page.Locator("#add-material-line").ClickAsync();
        await page.Locator("#material-lines tr").Nth(1).Locator(".remove-material-line").ClickAsync();
        Assert.Equal(2, await page.Locator("#material-lines tr").CountAsync());
        await page.Locator("select[name='Items[0].MaterialId']").SelectOptionAsync(setup.MaterialId.ToString());
        await page.Locator("input[name='Items[0].QuantityRequested']").FillAsync("1.125");
        await page.Locator("select[name='Items[1].MaterialId']").SelectOptionAsync(setup.SecondMaterialId.ToString());
        await page.Locator("input[name='Items[1].QuantityRequested']").FillAsync("0.125");
        await page.Locator("#Notes").FillAsync(setup.Marker + "-FORM");
        await page.GetByRole(AriaRole.Button, new() { Name = "Lưu phiếu", Exact = true }).ClickAsync();
        await page.WaitForURLAsync("**/Materials");
        Assert.Contains("Đã tạo phiếu", await page.Locator(".alert-success").InnerTextAsync());
        await using var verify = fixture.OpenDb();
        var saved = await verify.MaterialRequests.Include(item => item.Items).SingleAsync(item => item.Notes == setup.Marker + "-FORM");
        Assert.Equal(firstTask, saved.TaskId);
        Assert.Equal(2, saved.Items.Count);
        Assert.Contains(saved.Items, item => item.MaterialId == setup.MaterialId && item.QuantityRequested == 1.125m);
        Assert.Contains(saved.Items, item => item.MaterialId == setup.SecondMaterialId && item.QuantityRequested == 0.125m);
    }

    [Fact]
    public async Task CatalogForm_CreatesOpeningReceipt_RejectsTamperedStock_AndRequestValidationIsVisible()
    {
        var setup = await Prepare();
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Admin");
        await page.GotoAsync(fixture.BaseUrl + "/Materials/Create");
        await page.Locator("#MaterialCode").FillAsync(setup.Marker + "-NEW");
        await page.Locator("#Name").FillAsync(setup.Marker + "-NEW");
        await page.Locator("#Unit").FillAsync("kg");
        await page.Locator("#CurrentStock").FillAsync("3.125");
        await page.Locator("#OpeningProjectId").SelectOptionAsync(fixture.ActiveId.ToString());
        await page.GetByRole(AriaRole.Button, new() { Name = "Lưu", Exact = true }).ClickAsync();
        await page.WaitForURLAsync("**/Materials");
        int id; string stamp;
        await using (var db = fixture.OpenDb())
        {
            var item = await db.Materials.SingleAsync(item => item.MaterialCode == setup.Marker + "-NEW");
            id = item.Id; stamp = item.ConcurrencyStamp;
            Assert.Equal(3.125m, item.CurrentStock);
            Assert.True(await db.MaterialTransactions.AnyAsync(tx => tx.MaterialId == id &&
                tx.Type == MaterialTransactionType.Receipt && tx.QuantityAfter == 3.125m));
        }
        await page.GotoAsync($"{fixture.BaseUrl}/Materials/Edit/{id}");
        Assert.False(await page.Locator("#CurrentStock").IsEditableAsync());
        var response = await Post(context, $"/Materials/Edit/{id}", await Token(page), new()
        {
            ["Id"] = id.ToString(), ["MaterialCode"] = setup.Marker + "-NEW", ["Name"] = setup.Marker + "-NEW",
            ["Unit"] = "kg", ["CurrentStock"] = "999", ["ConcurrencyStamp"] = stamp, ["IsActive"] = "true"
        });
        Assert.Equal(200, response.Status);
        Assert.Contains("Không được sửa tồn kho", System.Net.WebUtility.HtmlDecode(await response.TextAsync()));
        await page.GotoAsync(fixture.BaseUrl + "/Materials/CreateRequest");
        var invalid = await Post(context, "/Materials/CreateRequest", await Token(page), new()
        {
            ["ProjectId"] = fixture.ActiveId.ToString(), ["Items[0].MaterialId"] = setup.MaterialId.ToString(),
            ["Items[0].QuantityRequested"] = "0"
        });
        Assert.Equal(200, invalid.Status);
        Assert.Contains("field-validation-error", await invalid.TextAsync());
        await using var verify = fixture.OpenDb();
        Assert.Equal(3.125m, (await verify.Materials.SingleAsync(item => item.Id == id)).CurrentStock);
    }

    [Fact]
    public async Task CreateRequest_ShowsAllLinesAndSavesAfterRemoval()
    {
        var setup = await Prepare();
        var materialIds = new List<int>();
        await using (var db = fixture.OpenDb())
        {
            for (var index = 0; index < 22; index++)
            {
                var name = $"{setup.Marker}-LINE-{index:D2}";
                var material = new Material { MaterialCode = name, Name = name, NormalizedName = name, Unit = "kg" };
                db.Materials.Add(material);
            }
            await db.SaveChangesAsync();
            materialIds = await db.Materials.Where(item => item.MaterialCode.StartsWith(setup.Marker + "-LINE-"))
                .OrderBy(item => item.MaterialCode).Select(item => item.Id).ToListAsync();
        }

        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Admin");
        var back = "/Materials?requestKeyword=" + setup.Marker + "#material-requests-tab";
        await page.GotoAsync(fixture.BaseUrl + "/Materials/CreateRequest?returnUrl=" + Uri.EscapeDataString(back));
        var header = page.GetByRole(AriaRole.Heading, new() { Name = "Tạo phiếu yêu cầu vật tư" }).Locator("..");
        Assert.Equal(0, await header.GetByRole(AriaRole.Link, new() { Name = "Quay lại", Exact = true }).CountAsync());
        Assert.Equal(back, await page.Locator("#material-request-form").GetByRole(AriaRole.Link, new() { Name = "Hủy", Exact = true }).GetAttributeAsync("href"));
        Assert.Equal(0, await page.Locator("main").GetByRole(AriaRole.Link, new() { Name = "Quản lý vật tư", Exact = true }).CountAsync());
        Assert.Equal(0, await page.Locator("main").GetByRole(AriaRole.Link, new() { Name = "Quản lý thiết bị", Exact = true }).CountAsync());
        Assert.Equal(0, await page.Locator("#material-lines-search, #material-lines-pagination, #material-lines-search-form").CountAsync());
        Assert.Equal(0, await page.Locator("#material-request-form [class*='btn-outline-']").CountAsync());
        Assert.True(await page.Locator("#material-request-form input[name='__RequestVerificationToken']").CountAsync() > 0);
        await page.Locator("#ProjectId").SelectOptionAsync(fixture.ActiveId.ToString());
        await page.Locator("#Notes").FillAsync(setup.Marker + "-MANY");
        for (var index = 1; index < materialIds.Count; index++)
            await page.Locator("#add-material-line").ClickAsync();
        Assert.Equal(22, await page.Locator("#material-lines tr:visible").CountAsync());
        for (var index = 0; index < materialIds.Count; index++)
        {
            var row = page.Locator("#material-lines tr").Nth(index);
            await row.Locator("select").SelectOptionAsync(materialIds[index].ToString());
            await row.Locator("input[type=number]").FillAsync((index + 1).ToString());
        }
        await page.Locator("#material-lines tr").Nth(5).GetByRole(AriaRole.Button, new() { Name = "Xóa dòng" }).ClickAsync();
        Assert.Equal(21, await page.Locator("#material-lines tr:visible").CountAsync());
        Assert.Equal(materialIds[6].ToString(), await page.Locator("select[name='Items[5].MaterialId']").InputValueAsync());
        Assert.Equal("7", await page.Locator("input[name='Items[5].QuantityRequested']").InputValueAsync());
        foreach (var button in new[] { "#add-material-line", "#material-lines .remove-material-line", "#material-request-form button[type=submit]", "#material-request-form a" })
            Assert.True(await page.Locator(button).First.EvaluateAsync<bool>("el => ['text-white','text-nowrap','w-auto'].every(c => el.classList.contains(c))"));
        await page.GetByRole(AriaRole.Button, new() { Name = "Lưu phiếu", Exact = true }).ClickAsync();
        await page.WaitForURLAsync(url => new Uri(url).AbsolutePath == "/Materials");
        await using var verify = fixture.OpenDb();
        var saved = await verify.MaterialRequests.Include(item => item.Items)
            .SingleAsync(item => item.Notes == setup.Marker + "-MANY");
        Assert.Equal(21, saved.Items.Count);
        for (var index = 0; index < materialIds.Count; index++)
        {
            if (index == 5) Assert.DoesNotContain(saved.Items, item => item.MaterialId == materialIds[index]);
            else Assert.Contains(saved.Items, item => item.MaterialId == materialIds[index] && item.QuantityRequested == index + 1);
        }
    }

    [Fact]
    public async Task RequestEditor_ShowsAllLinesAndSavesAfterRemoval()
    {
        var setup = await Prepare();
        var materialIds = new List<int> { setup.MaterialId };
        await using (var db = fixture.OpenDb())
        {
            for (var index = 0; index < 21; index++)
            {
                var name = $"{setup.Marker}-EDIT-LINE-{index:D2}";
                db.Materials.Add(new Material { MaterialCode = name, Name = name, NormalizedName = name, Unit = "kg" });
            }
            await db.SaveChangesAsync();
            materialIds.AddRange(await db.Materials.Where(item => item.MaterialCode.StartsWith(setup.Marker + "-EDIT-LINE-"))
                .OrderBy(item => item.MaterialCode).Select(item => item.Id).ToListAsync());
        }
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Admin");
        var back = "/Materials?requestKeyword=" + setup.Marker + "#material-requests-tab";
        await page.GotoAsync($"{fixture.BaseUrl}/Materials/EditRequest/{setup.PendingId}?returnUrl={Uri.EscapeDataString(back)}");
        var main = page.Locator("main");
        Assert.True(await main.GetByRole(AriaRole.Heading, new() { Name = $"Sửa phiếu yêu cầu vật tư PYC-{setup.PendingId:D4}" }).IsVisibleAsync());
        foreach (var label in new[] { "Quay lại", "Quản lý vật tư", "Quản lý thiết bị" })
            Assert.Equal(0, await main.GetByRole(AriaRole.Link, new() { Name = label, Exact = true }).CountAsync());
        Assert.Equal(0, await page.Locator("#material-lines-search, #material-lines-pagination, #material-lines-search-form, #material-request-form input[type=search], #material-request-form .pagination").CountAsync());
        Assert.Equal(0, await page.Locator("#material-request-form [class*='btn-outline-']").CountAsync());
        Assert.True(await page.Locator("#material-request-form input[name='__RequestVerificationToken']").CountAsync() > 0);
        Assert.True(await page.Locator("select[name='ProjectId']").IsDisabledAsync());
        Assert.Equal(back, await page.Locator("#material-request-form").GetByRole(AriaRole.Link, new() { Name = "Hủy", Exact = true }).GetAttributeAsync("href"));
        await page.Locator("#Notes").FillAsync(setup.Marker + "-EDIT-MANY");
        for (var index = 0; index < 21; index++)
            await page.Locator("#add-material-line").ClickAsync();
        Assert.Equal(22, await page.Locator("#material-lines tr:visible").CountAsync());
        for (var index = 0; index < materialIds.Count; index++)
        {
            var row = page.Locator("#material-lines tr").Nth(index);
            await row.Locator("select").SelectOptionAsync(materialIds[index].ToString());
            await row.Locator("input[type=number]").FillAsync((index + 1).ToString());
        }
        await page.Locator("#material-lines tr").Nth(5).GetByRole(AriaRole.Button, new() { Name = "Xóa dòng" }).ClickAsync();
        Assert.Equal(21, await page.Locator("#material-lines tr:visible").CountAsync());
        Assert.Equal(materialIds[6].ToString(), await page.Locator("select[name='Items[5].MaterialId']").InputValueAsync());
        Assert.Equal("7", await page.Locator("input[name='Items[5].QuantityRequested']").InputValueAsync());
        foreach (var button in new[] { "#add-material-line", "#material-lines .remove-material-line", "#material-request-form button[type=submit]", "#material-request-form a" })
            Assert.True(await page.Locator(button).First.EvaluateAsync<bool>("el => ['text-white','text-nowrap','w-auto'].every(c => el.classList.contains(c))"));
        await page.GetByRole(AriaRole.Button, new() { Name = "Lưu phiếu", Exact = true }).ClickAsync();
        await page.WaitForURLAsync(url => new Uri(url).AbsolutePath == "/Materials");
        await using var verify = fixture.OpenDb();
        var saved = await verify.MaterialRequests.Include(item => item.Items).SingleAsync(item => item.Id == setup.PendingId);
        Assert.Equal(fixture.ActiveId, saved.ProjectId);
        Assert.Equal(setup.Marker + "-EDIT-MANY", saved.Notes);
        Assert.Equal(21, saved.Items.Count);
        for (var index = 0; index < materialIds.Count; index++)
        {
            if (index == 5) Assert.DoesNotContain(saved.Items, item => item.MaterialId == materialIds[index]);
            else Assert.Contains(saved.Items, item => item.MaterialId == materialIds[index] && item.QuantityRequested == index + 1);
        }
        await page.GotoAsync($"{fixture.BaseUrl}/Materials/EditRequest/{setup.PendingId}");
        Assert.Equal(21, await page.Locator("#material-lines tr:visible").CountAsync());
        Assert.Equal(setup.Marker + "-EDIT-MANY", await page.Locator("#Notes").InputValueAsync());
    }

    [Fact]
    public async Task RequestDetails_ShowsEveryItemWithoutSearchOrPagination()
    {
        var setup = await Prepare();
        await using (var db = fixture.OpenDb())
        {
            for (var index = 0; index < 21; index++)
            {
                var name = $"{setup.Marker}-DETAIL-{index:D2}";
                db.MaterialRequestItems.Add(new MaterialRequestItem
                {
                    MaterialRequestId = setup.PendingId,
                    Material = new Material { MaterialCode = name, Name = name, NormalizedName = name, Unit = "kg" },
                    QuantityRequested = index + 1
                });
            }
            await db.SaveChangesAsync();
        }
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Admin");
        await page.GotoAsync($"{fixture.BaseUrl}/Materials/Details/{setup.PendingId}?itemPage=2&itemKeyword=none");
        Assert.Equal(0, await page.Locator("main .table-search-bar, main .table-pagination").CountAsync());
        Assert.Equal(22, await page.Locator("#material-items tbody tr:visible").CountAsync());
        Assert.Contains(setup.Marker + "-DETAIL-20", await page.Locator("#material-items tbody").InnerTextAsync());
        var card = page.Locator(".card").Filter(new() { Has = page.GetByRole(AriaRole.Heading, new() { Name = "Thông tin tổng hợp" }) });
        foreach (var label in new[] { "Dự án", "Người lập", "Ghi chú", "Trạng thái", "Lý do từ chối", "Người duyệt / Thời điểm", "Người từ chối / Thời điểm", "Người xuất / Thời điểm", "Người nhận", "Bàn giao / Chứng từ" })
            Assert.Equal(1, await card.GetByText(label, new() { Exact = true }).CountAsync());
        Assert.Contains(setup.Marker, await card.InnerTextAsync());
    }

    [Fact]
    public async Task ReviewRejectAndIssue_UseRealFormsAndDisplayHistory()
    {
        var setup = await Prepare();
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Admin");
        await page.GotoAsync($"{fixture.BaseUrl}/Materials/Details/{setup.PendingId}");
        await page.GetByRole(AriaRole.Button, new() { Name = "Duyệt", Exact = true }).ClickAsync();
        await page.WaitForURLAsync("**/Materials");
        await page.GotoAsync($"{fixture.BaseUrl}/Materials/Details/{setup.PendingId}");
        await page.Locator("#ReceiverName").FillAsync("Đội nhận mẫu");
        await page.Locator("#HandoverNote").FillAsync("Bàn giao UI");
        await page.Locator("#DocumentReference").FillAsync("PX-UI");
        await page.GetByRole(AriaRole.Button, new() { Name = "Xuất vật tư", Exact = true }).ClickAsync();
        await page.WaitForURLAsync("**/Materials");
        await page.GotoAsync($"{fixture.BaseUrl}/Materials/Details/{setup.RejectId}");
        await page.GetByRole(AriaRole.Button, new() { Name = "Từ chối", Exact = true }).ClickAsync();
        await page.Locator("#rejectionReason").FillAsync("Không phù hợp");
        await page.GetByRole(AriaRole.Button, new() { Name = "Xác nhận từ chối", Exact = true }).ClickAsync();
        await page.WaitForURLAsync("**/Materials");
        await page.GotoAsync($"{fixture.BaseUrl}/Materials/Details/{setup.RejectId}");
        Assert.Contains("Không phù hợp", await page.Locator(".card").InnerTextAsync());
        await page.GotoAsync($"{fixture.BaseUrl}/Materials/Details/{setup.PendingId}");
        Assert.Contains("Đội nhận mẫu", await page.Locator(".card").InnerTextAsync());
        Assert.Contains("Bàn giao UI / PX-UI", await page.Locator(".card").InnerTextAsync());
        await page.GotoAsync(fixture.BaseUrl + "/Materials/History?auditAction=IssueRequest");
        Assert.Contains("PX-UI", await (await context.APIRequest.GetAsync(
            $"{fixture.BaseUrl}/Materials/Details/{setup.PendingId}")).TextAsync());
        Assert.True(await page.Locator("#material-transactions tbody tr").CountAsync() > 0);
        Assert.True(await page.Locator("#material-audit [data-search-extra='IssueRequest']").CountAsync() > 0);
        Assert.Contains("Xuất vật tư", await page.Locator("#material-audit").InnerTextAsync());
        var issueRow = page.Locator("#material-audit tr").Filter(new() { Has = page.Locator("[data-search-extra='IssueRequest']") });
        Assert.Contains($"Phiếu yêu cầu vật tư PYC-{setup.PendingId:D4}", await issueRow.InnerTextAsync());
        Assert.Contains(setup.Marker + "-0", await issueRow.Locator("td").First.InnerTextAsync());
        await page.GotoAsync(fixture.BaseUrl + "/Materials/History?auditAction=IssueRequest&auditKeyword=" + setup.Marker + "-0");
        Assert.Equal(1, await page.Locator("#material-audit tr[data-search-row]").CountAsync());
        foreach (var keyword in new[] { $"PYC-{setup.PendingId:D4}", setup.PendingId.ToString() })
        {
            await page.GotoAsync($"{fixture.BaseUrl}/Materials/History?transactionType=Issue&transactionKeyword={keyword}");
            var transaction = page.Locator("#material-transactions tr[data-search-row]")
                .Filter(new() { HasText = $"PYC-{setup.PendingId:D4}" });
            Assert.Equal(1, await transaction.CountAsync());
            Assert.Equal($"PYC-{setup.PendingId:D4}", (await transaction.Locator("td").Nth(1).InnerTextAsync()).Trim());
        }
        await using var verify = fixture.OpenDb();
        var rejected = await verify.MaterialRequests.SingleAsync(item => item.Id == setup.RejectId);
        Assert.Equal(MaterialRequestStatus.Rejected, rejected.Status);
        Assert.Equal("Không phù hợp", rejected.RejectionReason);
        Assert.Equal("Đội nhận mẫu", (await verify.MaterialRequests.SingleAsync(item => item.Id == setup.PendingId)).ReceiverName);
    }

    [Fact]
    public async Task History_ShowsMaterialNamesAndKeepsAuditIndependentOfProjectFilter()
    {
        var setup = await Prepare();
        int missingAuditId;
        await using (var db = fixture.OpenDb())
        {
            var admin = await db.Users.SingleAsync(user => user.Email == fixture.Emails["Admin"]);
            var missing = new MaterialAuditLog { EntityType = "Material", EntityId = int.MaxValue,
                ProjectId = fixture.ActiveId, Action = "AdjustStock", PerformedByUserId = admin.Id,
                Detail = """{"OldValue":{"Stock":1},"NewValue":{"Stock":2,"Quantity":1,"Reason":"Bổ sung đủ."}}""" };
            db.MaterialAuditLogs.Add(missing);
            await db.SaveChangesAsync();
            missingAuditId = missing.Id;
        }
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Admin");
        await page.GotoAsync($"{fixture.BaseUrl}/Materials/History?transactionProject={fixture.OutsideId}&auditKeyword={setup.Marker}-0");
        var transactionFilters = page.Locator("#material-history-transactions .table-search-filter");
        Assert.Equal("transactionProject", await transactionFilters.Nth(0).GetAttributeAsync("name"));
        Assert.Equal("transactionType", await transactionFilters.Nth(1).GetAttributeAsync("name"));
        await page.Locator("#material-history-audit-button").ClickAsync();
        Assert.Contains("không phụ thuộc bộ lọc dự án", await page.Locator("#material-history-audit p").First.InnerTextAsync());
        var materialRow = page.Locator("#material-audit tr[data-search-row]")
            .Filter(new() { HasText = $"(#{setup.MaterialId})" }).First;
        Assert.True(await materialRow.IsVisibleAsync());
        Assert.Contains(setup.Marker + "-0", await materialRow.Locator("td").First.InnerTextAsync());
        await page.GotoAsync(fixture.BaseUrl + "/Materials/History?auditAction=AdjustStock");
        await page.Locator("#material-history-audit-button").ClickAsync();
        var missingRow = page.Locator($"#material-audit tr[data-audit-id='{missingAuditId}']");
        Assert.Contains($"Vật tư #{int.MaxValue}", await missingRow.Locator("td").First.InnerTextAsync());
        Assert.Contains("Lý do: Bổ sung đủ.", await missingRow.InnerTextAsync());
        Assert.DoesNotContain("đủ..", await missingRow.InnerTextAsync());
    }

    [Fact]
    public async Task RequestTable_AlignsMultipleMaterialLinesAndKeepsDetailLink()
    {
        var setup = await Prepare();
        var secondName = setup.Marker + "-vật tư thứ hai với tên dài để kiểm tra xuống dòng";
        await using (var db = fixture.OpenDb())
        {
            var second = await db.Materials.SingleAsync(item => item.Id == setup.SecondMaterialId);
            second.Name = secondName;
            second.NormalizedName = secondName.ToUpperInvariant();
            second.Unit = "tấn";
            db.MaterialRequestItems.Add(new MaterialRequestItem
            {
                MaterialRequestId = setup.PendingId, MaterialId = setup.SecondMaterialId, QuantityRequested = 7
            });
            await db.SaveChangesAsync();
        }
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Admin");
        await page.GotoAsync($"{fixture.BaseUrl}/Materials?materialTab=requests&requestKeyword=PYC-{setup.PendingId:D4}");
        var table = page.Locator("#material-requests");
        Assert.Equal(new[] { "Mã phiếu", "Dự án", "Người tạo", "Vật tư", "Số lượng", "Đơn vị", "Trạng thái", "Thao tác" },
            await table.Locator("thead th").AllInnerTextsAsync());
        var first = table.Locator($"tr[data-request-id='{setup.PendingId}']");
        var secondRow = first.Locator("xpath=following-sibling::tr[1]");
        Assert.Equal("2", await first.Locator("td").First.GetAttributeAsync("rowspan"));
        Assert.Equal(setup.Marker + "-0", (await first.Locator("td").Nth(3).InnerTextAsync()).Trim());
        Assert.Equal(1m, decimal.Parse((await first.Locator("td").Nth(4).InnerTextAsync()).Trim().Replace(',', '.'),
            System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal("kg", (await first.Locator("td").Nth(5).InnerTextAsync()).Trim());
        Assert.Equal(secondName, (await secondRow.Locator("td").Nth(0).InnerTextAsync()).Trim());
        Assert.Equal(7m, decimal.Parse((await secondRow.Locator("td").Nth(1).InnerTextAsync()).Trim().Replace(',', '.'),
            System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal("tấn", (await secondRow.Locator("td").Nth(2).InnerTextAsync()).Trim());
        var link = first.Locator("td").First.Locator("a");
        Assert.True(await link.EvaluateAsync<bool>("el => getComputedStyle(el).color === 'rgb(33, 37, 41)' && getComputedStyle(el).textDecorationLine === 'none'"));
        foreach (var width in new[] { 375, 1440 })
        {
            await page.SetViewportSizeAsync(width, 900);
            for (var index = 0; index < 3; index++)
            {
                var top = await first.Locator("td").Nth(index + 3).BoundingBoxAsync();
                var bottom = await secondRow.Locator("td").Nth(index).BoundingBoxAsync();
                Assert.NotNull(top);
                Assert.NotNull(bottom);
                Assert.InRange(Math.Abs(top.X - bottom.X), 0, 1);
            }
        }
        await link.ClickAsync();
        Assert.Equal($"/Materials/Details/{setup.PendingId}", new Uri(page.Url).AbsolutePath);
        await page.GotoAsync($"{fixture.BaseUrl}/Materials?materialTab=requests&requestKeyword={Uri.EscapeDataString(secondName)}");
        Assert.True(await page.Locator($"#material-requests tr[data-request-id='{setup.PendingId}']").IsVisibleAsync());
        await page.GotoAsync($"{fixture.BaseUrl}/Materials?materialTab=requests&requestKeyword=khong-co-phieu-nay");
        Assert.Equal("8", await page.Locator("#material-request-rows [data-empty-row] td").GetAttributeAsync("colspan"));
    }

    [Fact]
    public async Task MaterialSearches_AreIndependent_AndAuditShowsFullSafeDetails()
    {
        var setup = await Prepare();
        int auditId, legacyId, rejectionAuditId;
        string actorName;
        var detailText = setup.Marker + "-CHI-TIET-<img src=x onerror=alert(1)>";
        var rejectionReason = setup.Marker + "\n" + new string('x', 500) + "\nKết thúc";
        await using (var db = fixture.OpenDb())
        {
            var admin = await db.Users.SingleAsync(item => item.Email == fixture.Emails["Admin"]);
            actorName = MaterialAuditPresentation.ActorName(admin.FullName, admin.UserName, admin.Email, admin.Id);
            var audit = new MaterialAuditLog { EntityType = "MaterialRequest", EntityId = setup.PendingId,
                ProjectId = fixture.ActiveId, Action = "CreateRequest", PerformedByUserId = admin.Id,
                Detail = System.Text.Json.JsonSerializer.Serialize(new { OldValue = "cũ", NewValue = new
                {
                    Notes = detailText,
                    Items = new[] { new { MaterialId = 246813579, QuantityRequested = 4, StorageName = "secret-hash-marker" } }
                } }) };
            var legacy = new MaterialAuditLog { EntityType = "LegacyType", EntityId = setup.PendingId,
                ProjectId = fixture.ActiveId, Action = "LegacyAction", PerformedByUserId = admin.Id,
                Detail = setup.Marker + "-LEGACY <raw>" };
            var rejection = new MaterialAuditLog { EntityType = "MaterialRequest", EntityId = setup.PendingId,
                ProjectId = fixture.ActiveId, Action = "RejectRequest", PerformedByUserId = admin.Id,
                Detail = System.Text.Json.JsonSerializer.Serialize(new
                {
                    OldValue = new { Status = 0 },
                    NewValue = new { Status = 2, RejectionReason = rejectionReason }
                }) };
            db.MaterialAuditLogs.AddRange(audit, legacy, rejection);
            await db.SaveChangesAsync();
            auditId = audit.Id;
            legacyId = legacy.Id;
            rejectionAuditId = rejection.Id;
        }
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Admin");
        await page.GotoAsync(fixture.BaseUrl + "/Materials");
        async Task SearchAsync(string pageName, string value)
        {
            var tabButton = pageName switch
            {
                "catalogPage" => "#material-catalog-button",
                "requestPage" => "#material-requests-button",
                "transactionPage" => "#material-history-transactions-button",
                _ => "#material-history-audit-button"
            };
            await page.Locator(tabButton).ClickAsync();
            var input = page.Locator($"#table-search-{pageName}");
            await input.FillAsync(value);
            await input.PressAsync("Enter");
            var keywordName = pageName.Replace("Page", "Keyword", StringComparison.Ordinal);
            await page.WaitForFunctionAsync("([name, value]) => new URL(location.href).searchParams.get(name) === value",
                new[] { keywordName, value });
        }
        await SearchAsync("catalogPage", setup.Marker + "-0");
        Assert.True(await page.Locator($"#material-catalog tr[data-material-id='{setup.MaterialId}']").IsVisibleAsync());
        Assert.False(await page.Locator($"#material-catalog tr[data-material-id='{setup.SecondMaterialId}']").IsVisibleAsync());
        Assert.Contains("tổng 1 mục", await page.Locator(".table-pagination").Nth(0).InnerTextAsync());
        await SearchAsync("requestPage", "#" + setup.PendingId);
        Assert.True(await page.Locator($"#material-requests tr[data-request-id='{setup.PendingId}']").IsVisibleAsync());
        Assert.False(await page.Locator($"#material-requests tr[data-request-id='{setup.ApprovedId}']").IsVisibleAsync());
        Assert.True(await page.Locator($"#material-requests tr[data-request-id='{setup.PendingId}'] a").CountAsync() > 0);
        foreach (var keyword in new[] { $"PYC-{setup.PendingId:D4}", setup.PendingId.ToString() })
        {
            await SearchAsync("requestPage", keyword);
            var requestLink = page.Locator($"#material-requests tr[data-request-id='{setup.PendingId}'] td").First.Locator("a");
            Assert.True(await requestLink.IsVisibleAsync());
            Assert.Equal($"PYC-{setup.PendingId:D4}", (await requestLink.InnerTextAsync()).Trim());
            Assert.Contains($"/Materials/Details/{setup.PendingId}?", await requestLink.GetAttributeAsync("href"));
        }
        await SearchAsync("requestPage", "Chờ duyệt");
        Assert.True(await page.Locator($"#material-requests tr[data-request-id='{setup.PendingId}']").IsVisibleAsync());
        Assert.False(await page.Locator($"#material-requests tr[data-request-id='{setup.ApprovedId}']").IsVisibleAsync());
        await SearchAsync("requestPage", setup.Marker + "-0");
        Assert.True(await page.Locator($"#material-requests tr[data-request-id='{setup.PendingId}']").IsVisibleAsync());
        await page.Locator("#table-search-requestPage").Locator("xpath=..").GetByRole(AriaRole.Link, new() { Name = "Xóa lọc" }).ClickAsync();
        await page.WaitForFunctionAsync("() => !new URL(location.href).searchParams.has('requestKeyword')");
        Assert.Equal("", await page.Locator("#table-search-requestPage").InputValueAsync());
        await SearchAsync("requestPage", "#" + setup.ApprovedId);
        Assert.True(await page.Locator($"#material-requests tr[data-request-id='{setup.ApprovedId}']").IsVisibleAsync());
        await page.Locator("#material-catalog-button").ClickAsync();
        Assert.False(await page.Locator($"#material-catalog tr[data-material-id='{setup.SecondMaterialId}']").IsVisibleAsync());
        await SearchAsync("catalogPage", "không-có-vật-tư-này");
        Assert.True(await page.Locator("#material-catalog [data-empty-row]").IsVisibleAsync());
        await page.Locator("#table-search-catalogPage").Locator("xpath=..").GetByRole(AriaRole.Link, new() { Name = "Xóa lọc" }).ClickAsync();
        await page.WaitForFunctionAsync("() => !new URL(location.href).searchParams.has('catalogKeyword')");
        await SearchAsync("catalogPage", setup.Marker);
        Assert.True(await page.Locator($"#material-catalog tr[data-material-id='{setup.SecondMaterialId}']").IsVisibleAsync());

        await page.GotoAsync(fixture.BaseUrl + "/Materials/History");
        var auditRow = page.Locator($"#material-audit tr[data-audit-id='{auditId}']");
        Assert.Equal(1, await auditRow.CountAsync());
        Assert.Contains("Phiếu yêu cầu vật tư", await auditRow.InnerTextAsync());
        Assert.Contains("Tạo phiếu", await auditRow.InnerTextAsync());
        Assert.Contains(actorName, await auditRow.InnerTextAsync());
        var rejectionRow = page.Locator($"#material-audit tr[data-audit-id='{rejectionAuditId}']");
        var summary = rejectionRow.Locator(".material-audit-summary");
        Assert.Contains("Chờ duyệt → Bị từ chối", await summary.InnerTextAsync());
        Assert.Contains("Lý do:", await summary.InnerTextAsync());
        await page.Locator("#material-history-audit-button").ClickAsync();
        Assert.Contains(rejectionReason, await summary.InnerTextAsync());
        Assert.True(await summary.EvaluateAsync<bool>("el => getComputedStyle(el).whiteSpace === 'pre-wrap' && el.scrollHeight <= el.clientHeight + 1"));
        Assert.Equal(0, await rejectionRow.Locator("button, a, pre").CountAsync());
        Assert.Equal(0, await page.Locator("#material-audit-modal").CountAsync());
        await SearchAsync("transactionPage", setup.Marker + "-0");
        Assert.Contains("trên tổng 1 mục", await page.Locator(".table-pagination").First.InnerTextAsync());
        var transactionRow = page.Locator("#material-transactions tr[data-search-row]").Filter(new() { HasText = setup.Marker + "-0" });
        foreach (var column in new[] { 0, 3, 4, 5, 6, 7, 8 })
        {
            var value = (await transactionRow.Locator("td").Nth(column).InnerTextAsync()).Trim();
            await SearchAsync("transactionPage", value);
            Assert.True(await transactionRow.IsVisibleAsync());
        }
        await SearchAsync("transactionPage", setup.Marker + "-0");
        await SearchAsync("auditPage", actorName);
        Assert.True(await auditRow.IsVisibleAsync());
        await SearchAsync("auditPage", detailText);
        Assert.True(await auditRow.IsVisibleAsync());
        var summaryText = await auditRow.Locator(".material-audit-summary").InnerTextAsync();
        Assert.Contains("Số dòng vật tư yêu cầu: 1", summaryText);
        Assert.Contains(detailText, summaryText);
        Assert.DoesNotContain("246813579", summaryText);
        Assert.DoesNotContain("secret-hash-marker", await auditRow.InnerHTMLAsync());
        Assert.DoesNotContain("data-audit-raw", await auditRow.InnerHTMLAsync());
        Assert.DoesNotContain("JSON", summaryText);
        Assert.Equal(0, await auditRow.Locator("img").CountAsync());
        Assert.Equal(0, await auditRow.Locator("button, a").CountAsync());
        await page.Locator("#table-search-auditPage").Locator("xpath=..").GetByRole(AriaRole.Link, new() { Name = "Xóa lọc" }).ClickAsync();
        await page.WaitForFunctionAsync("() => !new URL(location.href).searchParams.has('auditKeyword')");
        Assert.Equal(setup.Marker + "-0", await page.Locator("#table-search-transactionPage").InputValueAsync());
        await SearchAsync("auditPage", setup.Marker + "-LEGACY");
        var legacyRow = page.Locator($"#material-audit tr[data-audit-id='{legacyId}']");
        Assert.True(await legacyRow.IsVisibleAsync());
        Assert.Contains("Không có thông tin bổ sung.", await legacyRow.Locator(".material-audit-summary").InnerTextAsync());
        Assert.Equal(0, await legacyRow.Locator("button, a").CountAsync());
        await SearchAsync("auditPage", "không-có-audit-này");
        Assert.True(await page.Locator("#material-audit [data-empty-row]").IsVisibleAsync());
        await page.GotoAsync(fixture.BaseUrl + "/Materials?auditKeyword=" + Uri.EscapeDataString(detailText));
        await page.Locator("#material-history-button").ClickAsync();
        await page.Locator("#material-history-audit-button").ClickAsync();
        Assert.Contains(detailText, await auditRow.Locator(".material-audit-summary").InnerTextAsync());
        Assert.Equal(0, await auditRow.Locator("button, a").CountAsync());
        Assert.Equal(0, await page.Locator("#material-audit-modal").CountAsync());
        await using var verify = fixture.OpenDb();
        Assert.Contains(detailText, System.Text.Json.JsonDocument.Parse(
            (await verify.MaterialAuditLogs.SingleAsync(item => item.Id == auditId)).Detail)
            .RootElement.GetProperty("NewValue").GetProperty("Notes").GetString());
        Assert.Equal(setup.Marker + "-LEGACY <raw>",
            (await verify.MaterialAuditLogs.SingleAsync(item => item.Id == legacyId)).Detail);
    }

    [Fact]
    public async Task ScopeAndReadOnlyProjects_AreEnforcedOnDirectEndpointsAndForms()
    {
        var setup = await Prepare();
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Materials Staff");
        await page.GotoAsync(fixture.BaseUrl + "/Materials/CreateRequest");
        Assert.Equal(0, await page.Locator($"#ProjectId option[value='{fixture.OutsideId}']").CountAsync());
        var token = await Token(page);
        Assert.Equal(403, (await context.APIRequest.GetAsync(
            $"{fixture.BaseUrl}/Materials/Details/{setup.OutsideRequestId}", new() { MaxRedirects = 0 })).Status);
        Assert.Equal(403, (await Post(context, "/Materials/Approve", token, new()
            { ["id"] = setup.OutsideRequestId.ToString(), ["concurrencyStamp"] = setup.OutsideStamp })).Status);
        await using (var db = fixture.OpenDb())
        {
            (await db.Projects.SingleAsync(item => item.Id == fixture.ActiveId)).Status = ProjectStatus.Completed;
            await db.SaveChangesAsync();
        }
        try
        {
            await page.GotoAsync($"{fixture.BaseUrl}/Materials/Details/{setup.PendingId}");
            Assert.Equal(0, await page.GetByRole(AriaRole.Button, new() { Name = "Duyệt", Exact = true }).CountAsync());
            var response = await Post(context, "/Materials/Issue", token, new()
                { ["id"] = setup.ApprovedId.ToString(), ["ConcurrencyStamp"] = setup.ApprovedStamp });
            Assert.Equal(302, response.Status);
            await page.GotoAsync(fixture.BaseUrl + "/Materials");
            Assert.Contains("Dự án đã hoàn thành", await page.Locator(".alert-danger").InnerTextAsync());
            await using var verify = fixture.OpenDb();
            Assert.Equal(MaterialRequestStatus.Approved, (await verify.MaterialRequests.SingleAsync(item => item.Id == setup.ApprovedId)).Status);
        }
        finally
        {
            await using var db = fixture.OpenDb();
            (await db.Projects.SingleAsync(item => item.Id == fixture.ActiveId)).Status = ProjectStatus.InProgress;
            await db.SaveChangesAsync();
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task StaleLoginCookie_CannotBypassInactiveAccountOrRevokedDatabaseRole(bool revokeRole)
    {
        await Prepare();
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Materials Staff");
        var token = await Token(page);
        await using var db = fixture.OpenDb();
        var actor = await db.Users.SingleAsync(item => item.Email == fixture.Emails["Materials Staff"]);
        var role = await db.UserRoles.SingleAsync(item => item.UserId == actor.Id);
        if (revokeRole) db.UserRoles.Remove(role);
        else actor.IsActive = false;
        await db.SaveChangesAsync();
        try
        {
            Assert.Equal(403, (await context.APIRequest.GetAsync(fixture.BaseUrl + "/Materials", new() { MaxRedirects = 0 })).Status);
            Assert.Equal(403, (await Post(context, "/Materials/Create", token, new()
                { ["MaterialCode"] = "STALE", ["Name"] = "Stale", ["Unit"] = "kg" })).Status);
        }
        finally
        {
            if (revokeRole) db.UserRoles.Add(role);
            else actor.IsActive = true;
            await db.SaveChangesAsync();
        }
    }

    [Fact]
    public async Task PendingEdit_UsesSameMultiLineViewAndPreservesProject()
    {
        var setup = await Prepare();
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Site Manager");
        await page.GotoAsync($"{fixture.BaseUrl}/Materials/EditRequest/{setup.PendingId}");
        Assert.True(await page.Locator("select[name='ProjectId']").IsDisabledAsync());
        await page.Locator("#Notes").FillAsync(setup.Marker + "-EDITED");
        await page.Locator("#add-material-line").ClickAsync();
        await page.Locator("select[name='Items[1].MaterialId']").SelectOptionAsync(setup.SecondMaterialId.ToString());
        await page.Locator("input[name='Items[1].QuantityRequested']").FillAsync("0.125");
        await page.GetByRole(AriaRole.Button, new() { Name = "Lưu phiếu", Exact = true }).ClickAsync();
        await page.WaitForURLAsync("**/Materials");
        Assert.Contains("Đã cập nhật phiếu", await page.Locator(".alert-success").InnerTextAsync());
        await using var verify = fixture.OpenDb();
        var saved = await verify.MaterialRequests.Include(item => item.Items).SingleAsync(item => item.Id == setup.PendingId);
        Assert.Equal(fixture.ActiveId, saved.ProjectId);
        Assert.Equal(2, saved.Items.Count);
        Assert.Equal(setup.Marker + "-EDITED", saved.Notes);
    }

    [Fact]
    public async Task AdminSelfApprovalAndMissingAntiforgery_DoNotChangeRequest()
    {
        var setup = await Prepare();
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Admin");
        await page.GotoAsync($"{fixture.BaseUrl}/Materials/Details/{setup.OutsideRequestId}");
        Assert.Equal(0, await page.GetByRole(AriaRole.Button, new() { Name = "Duyệt", Exact = true }).CountAsync());
        Assert.Equal(302, (await Post(context, "/Materials/Approve", await Token(page), new()
            { ["id"] = setup.OutsideRequestId.ToString(), ["concurrencyStamp"] = setup.OutsideStamp })).Status);
        await page.GotoAsync(fixture.BaseUrl + "/Materials");
        Assert.Contains("Không được tự duyệt", await page.Locator(".alert-danger").InnerTextAsync());
        var form = context.APIRequest.CreateFormData();
        form.Append("id", setup.PendingId.ToString());
        form.Append("concurrencyStamp", setup.PendingStamp);
        Assert.Equal(400, (await context.APIRequest.PostAsync(fixture.BaseUrl + "/Materials/Approve",
            new() { Form = form, MaxRedirects = 0 })).Status);
        var reject = context.APIRequest.CreateFormData();
        reject.Append("id", setup.PendingId.ToString());
        reject.Append("concurrencyStamp", setup.PendingStamp);
        reject.Append("rejectionReason", "Không hợp lệ");
        Assert.Equal(400, (await context.APIRequest.PostAsync(fixture.BaseUrl + "/Materials/Reject",
            new() { Form = reject, MaxRedirects = 0 })).Status);
        await using var verify = fixture.OpenDb();
        Assert.Equal(MaterialRequestStatus.Pending,
            (await verify.MaterialRequests.SingleAsync(item => item.Id == setup.PendingId)).Status);
        Assert.Equal(MaterialRequestStatus.Pending,
            (await verify.MaterialRequests.SingleAsync(item => item.Id == setup.OutsideRequestId)).Status);
    }

    [Fact]
    public async Task LinkedSeed_IsIdempotent_AndAllEightNewAccountsCanUseUiWithCorrectRestrictions()
    {
        await using var db = fixture.OpenDb();
        var oldPasswords = await db.Users.AsNoTracking().ToDictionaryAsync(u => u.Id, u => u.PasswordHash);
        var linked = new Project { ProjectCode = "T05F26-A", Name = "Existing linked project", Status = ProjectStatus.InProgress };
        var outside = new Project { ProjectCode = "FAKE-TASK03-P01", Name = "Existing outside project", Status = ProjectStatus.InProgress };
        db.Projects.AddRange(linked, outside);
        await db.SaveChangesAsync();
        var phase = new ProjectPhase { ProjectId = linked.Id, Name = "Existing phase" };
        db.ProjectPhases.Add(phase);
        await db.SaveChangesAsync();
        var item = new WorkItem { ProjectId = linked.Id, ProjectPhaseId = phase.Id,
            WbsCode = "OLD.1", Name = "Existing item", Level = 1 };
        db.WorkItems.Add(item);
        await db.SaveChangesAsync();
        db.Tasks.AddRange(
            new WorkTask { ProjectId = linked.Id, WorkItemId = item.Id, Title = "Existing linked task",
                PlannedStartDate = DateTime.Today, PlannedEndDate = DateTime.Today.AddDays(10) },
            new WorkTask { ProjectId = outside.Id, Title = "Existing outside task",
                PlannedStartDate = DateTime.Today, PlannedEndDate = DateTime.Today.AddDays(10) });
        db.ConstructionTeams.Add(new() { ProjectId = linked.Id, Name = "[TASK07] Đội thi công A" });
        var oldAdmin = await db.Users.SingleAsync(u => u.Email == fixture.Emails["Admin"]);
        db.ConstructionLogs.Add(new() { ProjectId = linked.Id, CreatedById = oldAdmin.Id,
            WorkPerformed = "[TASK07] Nhật ký đội thi công A", LogDate = DateTime.Today });
        await db.SaveChangesAsync();
        var services = new ServiceCollection();
        services.AddLogging().AddSingleton(db);
        services.AddIdentityCore<ApplicationUser>().AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<ApplicationDbContext>();
        await using var provider = services.BuildServiceProvider();
        var seeder = new Task08TestDataSeeder(db, provider.GetRequiredService<UserManager<ApplicationUser>>());
        var password = "Test08-" + Guid.NewGuid().ToString("N") + "!";
        var first = await seeder.SeedAsync(password);
        Assert.False(first.AlreadySeeded);
        var catalogService = new MaterialService(db);
        var edited = await catalogService.GetMaterialAsync(first.Materials.Single(m => m.Code == "TASK08-CEMENT").Id,
            Task08TestDataSeeder.UserId("materials"));
        edited!.Name += " (UI)";
        var savedMetadata = await catalogService.SaveMaterialAsync(edited, Task08TestDataSeeder.UserId("materials"));
        Assert.True(savedMetadata.Succeeded, savedMetadata.Error);
        var counts = new[] { await db.Users.CountAsync(), await db.MaterialRequests.CountAsync(),
            await db.MaterialTransactions.CountAsync(), await db.MaterialAuditLogs.CountAsync(),
            await db.HrAuditLogs.CountAsync(), await db.TaskAuditLogs.CountAsync(), await db.ProjectMembers.CountAsync() };
        var second = await seeder.SeedAsync(password);
        Assert.True(second.AlreadySeeded);
        Assert.Equal(edited.Name, second.Materials.Single(m => m.Code == "TASK08-CEMENT").Name);
        Assert.Equal(counts, new[] { await db.Users.CountAsync(), await db.MaterialRequests.CountAsync(),
            await db.MaterialTransactions.CountAsync(), await db.MaterialAuditLogs.CountAsync(),
            await db.HrAuditLogs.CountAsync(), await db.TaskAuditLogs.CountAsync(), await db.ProjectMembers.CountAsync() });
        foreach (var (id, hash) in oldPasswords)
            Assert.Equal(hash, (await db.Users.AsNoTracking().SingleAsync(u => u.Id == id)).PasswordHash);
        var outsideRequest = first.Requests.Single(r => r.Label == "[TASK08] OUTSIDE");
        var approved = first.Requests.Single(r => r.Label == "[TASK08] APPROVED");
        var shortage = first.Requests.Single(r => r.Label == "[TASK08] SHORTAGE");
        foreach (var account in Task08TestDataSeeder.Accounts)
        {
            await using var context = await fixture.Browser.NewContextAsync();
            var page = await context.NewPageAsync();
            await page.GotoAsync(fixture.BaseUrl + "/Identity/Account/Login");
            await page.Locator("#Input_Email").FillAsync(Task08TestDataSeeder.Email(account.Key));
            await page.Locator("#Input_Password").FillAsync(password);
            await page.Locator("form").Filter(new() { Has = page.Locator("#Input_Password") })
                .Locator("button[type=submit]").ClickAsync();
            await page.WaitForURLAsync(url => !url.Contains("/Account/Login", StringComparison.OrdinalIgnoreCase));
            Assert.Equal(account.Key == "client" ? 403 : 200,
                (await context.APIRequest.GetAsync(fixture.BaseUrl + "/Materials", new() { MaxRedirects = 0 })).Status);
            if (account.Key == "client") continue;
            await page.GotoAsync(fixture.BaseUrl + "/Materials");
            Assert.Equal(account.Key == "worker" ? 0 : 1,
                await page.Locator("#material-catalog th").Filter(new() { HasText = "Tồn kho chung" }).CountAsync());
            Assert.Equal(account.Key is "admin" or "director" ? 200 : 403,
                (await context.APIRequest.GetAsync($"{fixture.BaseUrl}/Materials/Details/{outsideRequest.Id}",
                    new() { MaxRedirects = 0 })).Status);
            var token = await Token(page);
            if (account.Key == "manager")
                Assert.Equal(403, (await Post(context, "/Materials/Issue", token, new()
                    { ["id"] = approved.Id.ToString(), ["ConcurrencyStamp"] =
                        (await db.MaterialRequests.AsNoTracking().SingleAsync(r => r.Id == approved.Id)).ConcurrencyStamp })).Status);
            if (account.Key is "admin" or "director" or "manager" or "materials")
            {
                var self = await db.MaterialRequests.AsNoTracking().SingleAsync(r =>
                    r.Notes == "[TASK08] SELF-" + account.Key.ToUpperInvariant());
                Assert.Equal(302, (await Post(context, "/Materials/Approve", token, new()
                    { ["id"] = self.Id.ToString(), ["concurrencyStamp"] = self.ConcurrencyStamp })).Status);
                Assert.Equal(MaterialRequestStatus.Pending,
                    (await db.MaterialRequests.AsNoTracking().SingleAsync(r => r.Id == self.Id)).Status);
            }
            if (account.Key != "materials") continue;
            var pendingShortage = await db.MaterialRequests.AsNoTracking().SingleAsync(r => r.Id == shortage.Id);
            Assert.Equal(302, (await Post(context, "/Materials/Issue", token, new()
                { ["id"] = shortage.Id.ToString(), ["ConcurrencyStamp"] = pendingShortage.ConcurrencyStamp })).Status);
            await page.GotoAsync(fixture.BaseUrl + "/Materials");
            Assert.Contains("thiếu", await page.Locator(".alert-danger").InnerTextAsync());
            var closed = await db.MaterialRequests.AsNoTracking().Include(r => r.Project)
                .SingleAsync(r => r.Notes == "[TASK08] COMPLETE-APPROVED");
            Assert.Equal(302, (await Post(context, "/Materials/Issue", await Token(page), new()
                { ["id"] = closed.Id.ToString(), ["ConcurrencyStamp"] = closed.ConcurrencyStamp })).Status);
            Assert.Equal(MaterialRequestStatus.Approved,
                (await db.MaterialRequests.AsNoTracking().SingleAsync(r => r.Id == closed.Id)).Status);
        }
        Assert.Equal(counts[2], await db.MaterialTransactions.CountAsync());
        Assert.Equal(counts[3], await db.MaterialAuditLogs.CountAsync());
    }

    private sealed record Setup(string Marker, int MaterialId, int SecondMaterialId,
        int PendingId, string PendingStamp, int ApprovedId, string ApprovedStamp,
        int RejectId, int OutsideRequestId, string OutsideStamp);

    private async Task<Setup> Prepare()
    {
        var marker = "MU-" + Guid.NewGuid().ToString("N").ToUpperInvariant();
        await using var db = fixture.OpenDb();
        var admin = (await db.Users.SingleAsync(item => item.Email == fixture.Emails["Admin"])).Id;
        var manager = (await db.Users.SingleAsync(item => item.Email == fixture.Emails["Project Manager"])).Id;
        var maker = (await db.Users.SingleAsync(item => item.Email == fixture.Emails["Site Manager"])).Id;
        (await db.Projects.SingleAsync(item => item.Id == fixture.ActiveId)).ProjectManagerId = manager;
        await db.SaveChangesAsync();
        var service = new MaterialService(db);
        var ids = new List<int>();
        for (var index = 0; index < 2; index++)
        {
            var code = marker + "-" + index;
            var saved = await service.SaveMaterialAsync(new()
            {
                MaterialCode = code, Name = code, Unit = "kg", CurrentStock = 10, OpeningProjectId = fixture.ActiveId
            }, admin);
            Assert.True(saved.Succeeded, saved.Error);
            ids.Add((await db.Materials.SingleAsync(item => item.MaterialCode == code)).Id);
        }
        async Task<MaterialRequest> New(int projectId, string actor)
        {
            var result = await service.CreateRequestAsync(new()
            {
                ProjectId = projectId, Notes = marker,
                Items = [new() { MaterialId = ids[0], QuantityRequested = 1 }]
            }, actor);
            Assert.True(result.Succeeded, result.Error);
            return await db.MaterialRequests.AsNoTracking().OrderByDescending(item => item.Id).FirstAsync();
        }
        var pending = await New(fixture.ActiveId, maker);
        var approved = await New(fixture.ActiveId, maker);
        Assert.True((await service.SetRequestStatusAsync(approved.Id, MaterialRequestStatus.Approved,
            admin, approved.ConcurrencyStamp)).Succeeded);
        approved = await db.MaterialRequests.AsNoTracking().SingleAsync(item => item.Id == approved.Id);
        var reject = await New(fixture.ActiveId, maker);
        var outside = await New(fixture.OutsideId, admin);
        return new(marker, ids[0], ids[1], pending.Id, pending.ConcurrencyStamp,
            approved.Id, approved.ConcurrencyStamp, reject.Id, outside.Id, outside.ConcurrencyStamp);
    }

    private static Task<string> Token(IPage page) =>
        page.Locator("form[action*='/Account/Logout'] input[name='__RequestVerificationToken']").InputValueAsync();

    private Task<IAPIResponse> Post(IBrowserContext context, string path, string token, Dictionary<string, string> values)
    {
        var form = context.APIRequest.CreateFormData();
        form.Append("__RequestVerificationToken", token);
        foreach (var item in values) form.Append(item.Key, item.Value);
        return context.APIRequest.PostAsync(fixture.BaseUrl + path,
            new() { Form = form, MaxRedirects = 0 });
    }
}
