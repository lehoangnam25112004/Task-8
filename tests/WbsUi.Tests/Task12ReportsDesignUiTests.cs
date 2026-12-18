using ConstructionProjectManagement.Models;
using Microsoft.Playwright;
using Task = System.Threading.Tasks.Task;

namespace WbsUi.Tests;

public sealed class Task12ReportsDesignUiTests(WbsUiFixture fixture) : IClassFixture<WbsUiFixture>
{
    private static Task<string> PaginationStylesAsync(ILocator pagination) =>
        pagination.EvaluateAsync<string>(@"container => {
            const list = container.querySelector('.pagination');
            const active = list.querySelector('.active .page-link');
            const disabled = list.querySelector('.disabled .page-link');
            const item = active.parentElement.cloneNode(true);
            item.className = 'page-item';
            const ordinary = item.querySelector('.page-link');
            ordinary.removeAttribute('aria-current');
            list.insertBefore(item, active.parentElement);
            const style = element => {
                const s = getComputedStyle(element);
                return [s.color, s.backgroundColor, s.borderColor, s.borderWidth, s.borderRadius,
                    s.padding, s.fontSize, s.lineHeight, element.getBoundingClientRect().height];
            };
            const result = JSON.stringify([style(active), style(disabled), style(ordinary)]);
            item.remove();
            return result;
        }");

    private static Task<string> ButtonStyleAsync(ILocator button) =>
        button.EvaluateAsync<string>(@"element => {
            const s = getComputedStyle(element);
            return JSON.stringify([s.color, s.backgroundColor, s.borderColor, s.borderRadius,
                s.padding, s.fontSize, s.lineHeight, s.boxShadow]);
        }");

    [Fact]
    public async Task ReportNavigationAndAllPaginationMatchSystemStyles()
    {
        await using var context = await fixture.Browser.NewContextAsync(new() { ViewportSize = new() { Width = 1440, Height = 900 } });
        var reference = await fixture.LoginAsync(context, RoleNames.ProjectManager);
        await reference.GotoAsync($"{fixture.BaseUrl}/Quality");
        var activeReference = reference.Locator(".module-tabs a[aria-current=page]");
        var inactiveReference = reference.Locator(".module-tabs a:not([aria-current])").First;
        var activeStyle = await ButtonStyleAsync(activeReference);
        var inactiveStyle = await ButtonStyleAsync(inactiveReference);
        await activeReference.HoverAsync();
        await reference.WaitForTimeoutAsync(250);
        var activeHoverStyle = await ButtonStyleAsync(activeReference);
        await inactiveReference.HoverAsync();
        await reference.WaitForTimeoutAsync(250);
        var hoverStyle = await ButtonStyleAsync(inactiveReference);
        await reference.Mouse.MoveAsync(0, 0);
        await reference.WaitForTimeoutAsync(250);
        var paginationStyle = await PaginationStylesAsync(reference.Locator(".table-pagination:visible"));
        await reference.Keyboard.PressAsync("Tab");
        await inactiveReference.FocusAsync();
        Assert.True(await inactiveReference.EvaluateAsync<bool>("element => element.matches(':focus-visible')"));
        await reference.WaitForTimeoutAsync(250);
        var keyboardFocusStyle = await ButtonStyleAsync(inactiveReference);
        var referencePage = reference.Locator(".table-pagination:visible .active .page-link");
        await referencePage.FocusAsync();
        Assert.True(await referencePage.EvaluateAsync<bool>("element => element.matches(':focus-visible')"));
        await reference.WaitForTimeoutAsync(250);
        var pageFocusStyle = await ButtonStyleAsync(referencePage);
        await referencePage.EvaluateAsync("element => element.blur()");
        foreach (var path in new[] { "Handover", "Cost" })
        {
            var other = await context.NewPageAsync();
            await other.GotoAsync($"{fixture.BaseUrl}/{path}");
            Assert.Equal(paginationStyle, await PaginationStylesAsync(other.Locator(".table-pagination:visible").First));
            await other.CloseAsync();
        }

        var page = await context.NewPageAsync();
        foreach (var kind in new[] { "Progress", "Quality", "Resource" })
        {
            foreach (var snapshot in new[] { false, true })
            {
                var path = kind + (snapshot ? "Snapshot" : "Report");
                await page.GotoAsync($"{fixture.BaseUrl}/{path}");
                var buttons = page.Locator(".module-tabs:not(.nav-tabs) a");
                var active = page.Locator(".module-tabs:not(.nav-tabs) a[aria-current=page]");
                var inactive = page.Locator(".module-tabs:not(.nav-tabs) a:not([aria-current])").First;
                Assert.Equal(3, await buttons.CountAsync());
                Assert.Equal(activeStyle, await ButtonStyleAsync(active));
                Assert.Equal(inactiveStyle, await ButtonStyleAsync(inactive));
                await active.HoverAsync();
                await page.WaitForTimeoutAsync(250);
                Assert.Equal(activeHoverStyle, await ButtonStyleAsync(active));
                await inactive.HoverAsync();
                await page.WaitForTimeoutAsync(250);
                Assert.Equal(hoverStyle, await ButtonStyleAsync(inactive));
                await page.Mouse.MoveAsync(0, 0);
                await page.WaitForTimeoutAsync(250);
                Assert.Equal(paginationStyle, await PaginationStylesAsync(page.Locator(".table-pagination:visible")));
                await page.Keyboard.PressAsync("Tab");
                await inactive.FocusAsync();
                Assert.True(await inactive.EvaluateAsync<bool>("element => element.matches(':focus-visible')"));
                await page.WaitForTimeoutAsync(250);
                Assert.Equal(keyboardFocusStyle, await ButtonStyleAsync(inactive));
                var activePage = page.Locator(".table-pagination:visible .active .page-link");
                await activePage.FocusAsync();
                Assert.True(await activePage.EvaluateAsync<bool>("element => element.matches(':focus-visible')"));
                await page.WaitForTimeoutAsync(250);
                Assert.Equal(pageFocusStyle, await ButtonStyleAsync(activePage));
                await activePage.EvaluateAsync("element => element.blur()");

                if (snapshot)
                {
                    await page.GetByRole(AriaRole.Button, new() { Name = "Chốt báo cáo kỳ" }).ClickAsync();
                    await page.Locator("#ProjectIds").ClickAsync();
                    await page.Locator($"#report-project-{fixture.ActiveId}").CheckAsync();
                    await page.Locator("#ProjectIds").ClickAsync();
                    await page.Locator("#StartDate").FillAsync("2032-03-01");
                    await page.Locator("#EndDate").FillAsync("2032-03-03");
                    await page.GetByRole(AriaRole.Button, new() { Name = "Chốt báo cáo", Exact = true }).ClickAsync();
                }
                else
                {
                    await page.GotoAsync($"{fixture.BaseUrl}/{path}/Details?ProjectId={fixture.ActiveId}&StartDate=2032-03-01&EndDate=2032-03-03");
                }

                var tabs = page.Locator("[data-report-tab]");
                for (var index = 0; index < await tabs.CountAsync(); index++)
                {
                    await tabs.Nth(index).ClickAsync();
                    var pagination = page.Locator(".table-pagination:visible");
                    if (await pagination.CountAsync() == 0) continue;
                    await page.Mouse.MoveAsync(0, 0);
                    Assert.Equal(paginationStyle, await PaginationStylesAsync(pagination));
                }
            }
        }
    }

    [Theory]
    [InlineData("ProgressReport", "cancelled-tasks", "cancelledPage", "cancelledKeyword")]
    [InlineData("QualityReport", "report-rfis", "rfiPage", "rfiKeyword")]
    [InlineData("ResourceReport", "resource-rows", "rowsPage", "rowsKeyword")]
    public async Task LiveDetailTabsSearchTheirOwnTable(string path, string panel, string pageName, string keywordName)
    {
        await using var context = await fixture.Browser.NewContextAsync(new() { ViewportSize = new() { Width = 1366, Height = 768 } });
        var page = await fixture.LoginAsync(context, RoleNames.ProjectManager);
        await page.GotoAsync($"{fixture.BaseUrl}/{path}/Details?ProjectId={fixture.ActiveId}&StartDate=2026-03-01&EndDate=2026-03-03");
        var expectedTabs = path switch
        {
            "ProgressReport" => new[] { "Công việc chưa hủy", "Công việc đã hủy" },
            "QualityReport" => new[] { "Sự cố", "RFI", "Nghiệm thu" },
            _ => new[] { "Tổng nguồn lực", "Dòng dữ liệu", "Thiết bị bàn giao" }
        };
        Assert.Equal(expectedTabs, (await page.Locator("[data-report-tab]").AllInnerTextsAsync()).Select(text => text.Trim()));
        if (path == "ResourceReport")
        {
            var titleRow = page.Locator("main > div").Filter(new() { Has = page.Locator("h1") }).First;
            Assert.Equal(1, await titleRow.GetByRole(AriaRole.Link, new() { Name = "Xuất XLSX" }).CountAsync());
            Assert.Equal(1, await titleRow.GetByRole(AriaRole.Link, new() { Name = "Xuất PDF" }).CountAsync());
            Assert.Equal(1, await titleRow.GetByRole(AriaRole.Link, new() { Name = "Quay lại" }).CountAsync());
            Assert.DoesNotContain("Chỉ gồm nhật ký", await page.Locator("main").InnerTextAsync());
        }
        Assert.Equal(1, await page.Locator("[data-report-panel]:visible").CountAsync());
        await page.Locator($"#{panel}-tab").ClickAsync();
        Assert.EndsWith("#" + panel, page.Url);
        Assert.Equal(1, await page.Locator("[data-report-panel]:visible").CountAsync());
        Assert.True(await page.Locator("#" + panel).IsVisibleAsync());
        Assert.Equal(1, await page.Locator(".table-pagination:visible").CountAsync());
        var filters = page.Locator($"[data-report-filter-for='{panel}']");
        Assert.True(await filters.IsVisibleAsync());
        Assert.Equal(1, await page.Locator($"#{panel} [data-report-filter-for='{panel}']").CountAsync());
        Assert.Equal(1, await page.Locator($"#{panel} table").CountAsync());
        var expectedFilterCount = path == "ProgressReport" && panel == "active-tasks" ? 3 : 2;
        Assert.Equal(expectedFilterCount, await filters.Locator("select").CountAsync());
        Assert.Equal(0, await filters.Locator("select[name=ProjectId]").CountAsync());
        Assert.Equal(fixture.ActiveId.ToString(), await filters.Locator("input[type=hidden][name=ProjectId]").InputValueAsync());
        var pageText = await page.Locator("body").InnerTextAsync();
        Assert.DoesNotContain("Dự án và kỳ báo cáo là phạm vi chung", pageText);
        Assert.DoesNotContain("Trạng thái hiện tại tại thời điểm truy xuất UTC", pageText);
        Assert.DoesNotContain("Theo dõi tiến độ công việc theo dự án và kỳ báo cáo.", pageText);
        if (path == "ProgressReport")
        {
            Assert.Equal("WBS", (await filters.Locator(".report-tab-filter label").First.InnerTextAsync()).Trim());
            Assert.Equal("Tất cả WBS", (await filters.Locator("select[name$=Wbs] option").First.InnerTextAsync()).Trim());
            Assert.Contains("Không có WBS", await filters.Locator("select[name$=Wbs]").InnerTextAsync());
        }
        var firstRow = await filters.Locator(".quality-search-filters").BoundingBoxAsync();
        var secondRow = await filters.Locator(".quality-search-controls").BoundingBoxAsync();
        Assert.NotNull(firstRow);
        Assert.NotNull(secondRow);
        Assert.True(secondRow!.Y >= firstRow!.Y + firstRow.Height);
        Assert.True(await filters.Locator(".quality-search-filters label").EvaluateAllAsync<bool>(@"labels => labels.every(label =>
            label.getBoundingClientRect().width > 0 && label.scrollWidth <= label.clientWidth)"));
        Assert.True(await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth <= document.documentElement.clientWidth"));
        var oldUrl = page.Url;
        var oldRows = await page.Locator($"#{panel} tbody").InnerTextAsync();
        await filters.Locator($"#table-search-{pageName}").FillAsync("khong-khop-9876");
        await page.WaitForTimeoutAsync(400);
        Assert.Equal(oldUrl, page.Url);
        Assert.Equal(oldRows, await page.Locator($"#{panel} tbody").InnerTextAsync());
        await filters.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains(keywordName + "=khong-khop-9876") && url.EndsWith("#" + panel));
        await page.WaitForFunctionAsync(@"panel => {
            const visible = [...document.querySelectorAll('[data-report-panel]')].filter(item => !item.hidden);
            return visible.length === 1 && visible[0].id === panel;
        }", panel);
        Assert.Contains("Không tìm thấy dữ liệu phù hợp", await page.Locator($"#{panel} tbody").InnerTextAsync());
        Assert.Equal(1, await page.Locator("[data-report-panel]:visible").CountAsync());
    }

    [Theory]
    [InlineData("ProgressReport", false)]
    [InlineData("QualityReport", false)]
    [InlineData("ResourceReport", false)]
    [InlineData("ProgressSnapshot", true)]
    [InlineData("QualitySnapshot", true)]
    [InlineData("ResourceSnapshot", true)]
    public async Task ReportsUseSolidNavigationAndResponsiveTwoRowFilters(string path, bool snapshot)
    {
        await using var context = await fixture.Browser.NewContextAsync(new() { ViewportSize = new() { Width = 1440, Height = 900 } });
        var page = await fixture.LoginAsync(context, RoleNames.ProjectManager);
        Assert.Equal(200, (await page.GotoAsync($"{fixture.BaseUrl}/{path}"))!.Status);
        var content = await page.Locator("main").InnerTextAsync();
        Assert.DoesNotContain("Theo dõi tiến độ công việc theo dự án", content);
        Assert.DoesNotContain("Theo dõi sự cố, RFI và nghiệm thu", content);
        Assert.DoesNotContain("Theo dõi nguồn lực hiện trường", content);
        Assert.DoesNotContain("Tra cứu các báo cáo", content);
        Assert.DoesNotContain("Tên dự án hiển thị theo thông tin hiện tại", content);
        Assert.Equal(2, await page.Locator(".module-tabs a[aria-current=page]").CountAsync());
        Assert.True(await page.Locator("main .btn:not(.module-tabs .btn)").EvaluateAllAsync<bool>(@"elements => elements.every(element =>
            element.classList.contains('text-white') && element.classList.contains('w-auto') &&
            ![...element.classList].some(name => name.startsWith('btn-outline-')))"));
        Assert.True(await page.Locator(".module-tabs:not(.nav-tabs) a").EvaluateAllAsync<bool>(@"elements => elements.every(element =>
            element.classList.contains('w-auto') &&
            (element.getAttribute('aria-current') === 'page' ? element.classList.contains('btn-primary') :
             element.classList.contains('btn-outline-primary')))"));
        var modes = page.Locator(".module-tabs.nav-tabs[aria-label='Chế độ báo cáo']");
        Assert.Equal(1, await modes.CountAsync());
        Assert.Equal(snapshot ? "Đã chốt" : "Hiện hành", (await modes.Locator(".nav-link.active").InnerTextAsync()).Trim());
        var filters = page.Locator(".quality-search-filters").First;
        var controls = page.Locator(".quality-search-controls").First;
        Assert.Equal(1, await filters.Locator(snapshot ? "#filterProjectId" : "#listProjectId").CountAsync());
        Assert.Equal(1, await controls.Locator("input[type=search].flex-grow-1").CountAsync());
        var firstRow = await filters.BoundingBoxAsync();
        var secondRow = await controls.BoundingBoxAsync();
        Assert.NotNull(firstRow);
        Assert.NotNull(secondRow);
        Assert.True(secondRow!.Y >= firstRow!.Y + firstRow.Height);
        Assert.Equal(0, await controls.GetByRole(AriaRole.Link, new() { Name = "Xóa lọc" }).CountAsync());
        var oldUrl = page.Url;
        var oldRows = await page.Locator("tbody").First.InnerTextAsync();
        await page.EvaluateAsync(@"() => {
            window.reportRequests = 0;
            const original = window.fetch;
            window.fetch = (...args) => { window.reportRequests++; return original(...args); };
        }");
        var projectSelect = page.Locator(snapshot ? "#filterProjectId" : "#listProjectId");
        await projectSelect.SelectOptionAsync(fixture.ActiveId.ToString());
        await page.Locator(snapshot ? "#filterEndDate" : "#EndDate").FillAsync("2031-03-03");
        await page.Locator(snapshot ? "#filterStartDate" : "#StartDate").FillAsync("2031-03-01");
        await controls.Locator("input[type=search]").FillAsync("khong-co-ket-qua-9876");
        await page.WaitForTimeoutAsync(400);
        Assert.Equal(0, await page.EvaluateAsync<int>("() => window.reportRequests"));
        Assert.Equal(oldUrl, page.Url);
        Assert.Equal(oldRows, await page.Locator("tbody").First.InnerTextAsync());
        await controls.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("khong-co-ket-qua-9876"));
        Assert.Contains("khong-co-ket-qua-9876", page.Url);
        Assert.Contains("Không tìm thấy dữ liệu phù hợp", await page.Locator("tbody").First.InnerTextAsync());
        await page.Locator(".quality-search-controls").First.GetByRole(AriaRole.Link, new() { Name = "Xóa lọc" }).ClickAsync();
        await page.WaitForURLAsync(url => !url.Contains("khong-co-ket-qua-9876"));
        Assert.DoesNotContain("khong-co-ket-qua-9876", page.Url);
        Assert.DoesNotContain(snapshot ? "filterProjectId=" : "listProjectId=", page.Url, StringComparison.OrdinalIgnoreCase);
        if (snapshot)
        {
            Assert.Equal(404, (await context.APIRequest.GetAsync($"{fixture.BaseUrl}/{path}?filterProjectId={fixture.OutsideId}")).Status);
            Assert.Equal(400, (await context.APIRequest.GetAsync($"{fixture.BaseUrl}/{path}?filterStartDate=2031-03-04&filterEndDate=2031-03-03")).Status);
        }
        await page.SetViewportSizeAsync(390, 844);
        Assert.True(await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth <= document.documentElement.clientWidth"));
        if (snapshot)
        {
            var modal = page.Locator("#report-snapshot-create");
            await page.GetByRole(AriaRole.Button, new() { Name = "Chốt báo cáo kỳ" }).ClickAsync();
            await modal.WaitForAsync(new() { State = WaitForSelectorState.Visible });
            Assert.Equal(0, await modal.Locator("select[multiple]").CountAsync());
            Assert.True(await modal.Locator("#ProjectIds").EvaluateAsync<bool>(@"element =>
                element.classList.contains('btn-secondary') && element.classList.contains('text-white') &&
                element.classList.contains('w-auto')"));
            await modal.GetByRole(AriaRole.Button, new() { Name = "Chốt báo cáo", Exact = true }).ClickAsync();
            Assert.True(await modal.Locator("#report-project-error").IsVisibleAsync());
            await modal.GetByRole(AriaRole.Button, new() { Name = "Hủy" }).ClickAsync();
            await modal.WaitForAsync(new() { State = WaitForSelectorState.Hidden });
        }
    }

    [Theory]
    [InlineData("ProgressReport")]
    [InlineData("QualityReport")]
    [InlineData("ResourceReport")]
    public async Task LiveReportsShowScopedDefaultTableAndPreserveFiltersAcrossDetailAndModes(string path)
    {
    await using var context = await fixture.Browser.NewContextAsync();
    var page = await fixture.LoginAsync(context, RoleNames.ProjectManager);
    Assert.Equal(200, (await page.GotoAsync($"{fixture.BaseUrl}/{path}"))!.Status);
    Assert.Equal(1, await page.Locator("main table").CountAsync());
    var projectLabel = await page.Locator($"#listProjectId option[value='{fixture.ActiveId}']").InnerTextAsync();
    Assert.Contains(projectLabel, await page.Locator("main table tbody").InnerTextAsync());
    Assert.Equal(0, await page.Locator($"#listProjectId option[value='{fixture.OutsideId}']").CountAsync());
    Assert.Equal(404, (await context.APIRequest.GetAsync($"{fixture.BaseUrl}/{path}?listProjectId={fixture.OutsideId}")).Status);
    Assert.Equal(400, (await context.APIRequest.GetAsync($"{fixture.BaseUrl}/{path}?StartDate=2031-03-04&EndDate=2031-03-03")).Status);

    await page.EvaluateAsync("() => { window.reportDocumentMarker = 'unchanged'; }");
    await page.Locator("#listProjectId").SelectOptionAsync(fixture.ActiveId.ToString());
    await page.Locator("#EndDate").FillAsync("2038-03-03");
    await page.Locator("#StartDate").FillAsync("2031-03-01");
    Assert.Equal("unchanged", await page.EvaluateAsync<string>("() => window.reportDocumentMarker"));
    await page.EvaluateAsync(@"() => {
        window.reportRequests = 0;
        const original = window.fetch;
        window.fetch = (...args) => { window.reportRequests++; return original(...args); };
    }");
    var search = page.Locator("#table-search-page");
    await search.FillAsync("khong-khop");
    await page.WaitForTimeoutAsync(100);
    Assert.Equal(0, await page.EvaluateAsync<int>("() => window.reportRequests"));
    await search.FillAsync(projectLabel);
    await page.WaitForTimeoutAsync(400);
    Assert.Equal(0, await page.EvaluateAsync<int>("() => window.reportRequests"));
    await search.PressAsync("Enter");
    await page.WaitForURLAsync(url => url.Contains("keyword=") && !url.EndsWith("keyword="));
    Assert.Equal(1, await page.EvaluateAsync<int>("() => window.reportRequests"));
    Assert.Contains(projectLabel, await page.Locator("main table tbody").InnerTextAsync());
    Assert.Equal(1, await page.Locator(".table-pagination").CountAsync());
    var filteredUrl = page.Url;
    var modes = page.Locator(".module-tabs.nav-tabs[aria-label='Chế độ báo cáo']");
    var snapshotUrl = await modes.GetByRole(AriaRole.Link, new() { Name = "Đã chốt" }).GetAttributeAsync("href");
    Assert.Contains($"filterProjectId={fixture.ActiveId}", snapshotUrl);
    Assert.Contains("keyword=", snapshotUrl);

    await page.GetByRole(AriaRole.Link, new() { Name = "Chi tiết" }).ClickAsync();
    await page.WaitForURLAsync(url => url.Contains("/Details"));
    Assert.Equal(0, await page.Locator(".module-tabs").CountAsync());
    await page.GetByRole(AriaRole.Link, new() { Name = "Quay lại" }).ClickAsync();
    await page.WaitForURLAsync(url => url == filteredUrl);
    Assert.Equal(projectLabel, await page.Locator("#table-search-page").InputValueAsync());
    await page.Locator(".module-tabs.nav-tabs").GetByRole(AriaRole.Link, new() { Name = "Đã chốt" }).ClickAsync();
    await page.WaitForURLAsync(url => url.Contains("Snapshot"));
    Assert.Equal(fixture.ActiveId.ToString(), await page.Locator("#filterProjectId").InputValueAsync());
    Assert.Equal("2031-03-01", await page.Locator("#filterStartDate").InputValueAsync());
    await page.Locator(".module-tabs.nav-tabs").GetByRole(AriaRole.Link, new() { Name = "Hiện hành" }).ClickAsync();
    await page.WaitForURLAsync(url => url.Contains(path));
    Assert.Equal(fixture.ActiveId.ToString(), await page.Locator("#listProjectId").InputValueAsync());
    Assert.Equal(projectLabel, await page.Locator("#table-search-page").InputValueAsync());
    await page.Locator("#table-search-page").FillAsync("khong-khop-nhan-enter");
    await page.Locator("#table-search-page").PressAsync("Enter");
    await page.WaitForURLAsync(url => url.Contains("khong-khop-nhan-enter"));
    Assert.Contains("Không tìm thấy dữ liệu phù hợp", await page.Locator("main table tbody").InnerTextAsync());
    await page.GetByRole(AriaRole.Link, new() { Name = "Xóa lọc" }).ClickAsync();
    await page.WaitForURLAsync(url => !url.Contains("keyword="));
    Assert.Contains(projectLabel, await page.Locator("main table tbody").InnerTextAsync());
    Assert.Equal(0, await page.GetByRole(AriaRole.Link, new() { Name = "Xóa lọc" }).CountAsync());
    }

    [Fact]
    public async Task LiveReportListsRetainExistingEightRoleAccess()
    {
    foreach (var role in RoleNames.All)
    {
        await using var context = await fixture.Browser.NewContextAsync();
        await fixture.LoginAsync(context, role);
        foreach (var path in new[] { "ProgressReport", "QualityReport", "ResourceReport" })
        {
            var response = await context.APIRequest.GetAsync($"{fixture.BaseUrl}/{path}", new() { MaxRedirects = 0 });
            Assert.Equal(role == RoleNames.ClientRepresentative ? 302 : 200, response.Status);
            if (response.Status == 200)
            {
                Assert.Contains("cost-list-table", await response.TextAsync());
                var outside = await context.APIRequest.GetAsync($"{fixture.BaseUrl}/{path}?listProjectId={fixture.OutsideId}");
                Assert.Equal(role == RoleNames.Admin ? 200 : 404, outside.Status);
            }
        }
    }
    }
}
