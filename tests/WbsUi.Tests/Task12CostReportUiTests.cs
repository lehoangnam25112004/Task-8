using ConstructionProjectManagement.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using ClosedXML.Excel;
using Task = System.Threading.Tasks.Task;

namespace WbsUi.Tests;

public sealed class Task12CostReportUiTests(WbsUiFixture fixture) : IClassFixture<WbsUiFixture>
{
    internal static async Task AssertReportListLayout(IPage page, bool filtered)
    {
        foreach (var width in new[] { 320, 768, 1024, 1200, 1201, 1366, 1920 })
        {
            await page.SetViewportSizeAsync(width, 900);
            Assert.True(await page.Locator(".quality-search-bar").EvaluateAsync<bool>(@"bar => {
                const row = bar.querySelector('.quality-search-controls'), input = row.querySelector('input[type=search]');
                const button = row.querySelector('button'), clear = row.querySelector('a');
                const f = bar.querySelector('.quality-search-filters').getBoundingClientRect(), r = row.getBoundingClientRect();
                const i = input.getBoundingClientRect(), b = button.getBoundingClientRect(), s = getComputedStyle(button);
                const clearStyle = clear && getComputedStyle(clear);
                return !bar.classList.contains('card') && i.width >= 45 && i.height > 0 && i.right <= b.left + 1 &&
                    Math.abs(i.top - b.top) < 2 && r.top >= f.bottom - 1 &&
                    s.opacity === '1' && s.color === 'rgb(255, 255, 255)' && s.backgroundColor !== 'rgba(0, 0, 0, 0)' &&
                    input.classList.contains('flex-grow-1') && button.classList.contains('btn-primary') &&
                    button.classList.contains('w-auto') && button.classList.contains('flex-shrink-0') &&
                    (!clear || (Math.abs(clear.getBoundingClientRect().top - b.top) < 2 &&
                        clear.getBoundingClientRect().left >= b.right - 1 && clear.getBoundingClientRect().left - b.right < 12 &&
                        clear.classList.contains('w-auto') && clearStyle.color === 'rgb(255, 255, 255)' &&
                        clearStyle.backgroundColor !== 'rgba(0, 0, 0, 0)'));
            }"));
            Assert.Equal(0, await page.GetByRole(AriaRole.Button, new() { Name = "Xem báo cáo" }).CountAsync());
            Assert.Equal(filtered, await page.Locator(".quality-search-controls a").CountAsync() == 1);
            Assert.True(await page.Locator("table.cost-project-report-table").EvaluateAsync<bool>(@"table =>
                [...table.querySelectorAll('td[data-label=""Ghi nhận trong kỳ""] span, td[data-label=""Xác nhận trong kỳ""] span, td[data-label=""Dự toán""] span')]
                .every(span => {
                    const range = document.createRange();
                    range.selectNodeContents(span);
                    const rects = [...range.getClientRects()], cell = span.closest('td').getBoundingClientRect();
                    return rects.length === 1 && rects[0].left >= cell.left - 1 && rects[0].right <= cell.right + 1;
                })"));
            Assert.True(await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth <= document.documentElement.clientWidth"));
        }
    }

    [Fact]
    public async Task LiveReportShowsCompactValuesAndVisibleTwoRowSearch()
    {
        await using (var db = fixture.OpenDb())
        {
            var manager = await db.Users.SingleAsync(x => x.Email == fixture.Emails[RoleNames.ProjectManager]);
            db.ProjectExpenses.Add(new ProjectExpense
            {
                ProjectId = fixture.ActiveId, RecordedById = manager.Id, Category = "Other",
                Description = "Large report amount", ExpenseDate = new DateTime(2044, 8, 3),
                Amount = 9999999999999999.99m, Status = ExpenseStatus.Confirmed
            });
            await db.SaveChangesAsync();
        }
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, RoleNames.ProjectDirector);
        await page.GotoAsync(fixture.BaseUrl + "/CostReport");
        await AssertReportListLayout(page, filtered: false);
        var oldUrl = page.Url;
        await page.Locator("#ProjectId").SelectOptionAsync(fixture.ActiveId.ToString());
        await page.Locator("#StartDate").FillAsync("2044-08-01");
        await page.Locator("#EndDate").FillAsync("2044-08-05");
        Assert.Equal(oldUrl, page.Url);
        await page.Locator(".quality-search-controls input[type=search]").FillAsync("UI-ACTIVE");
        await page.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("keyword=UI-ACTIVE", StringComparison.OrdinalIgnoreCase));
        Assert.Contains("projectId=" + fixture.ActiveId, page.Url, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("startDate=2044-08-01", page.Url, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("endDate=2044-08-05", page.Url, StringComparison.OrdinalIgnoreCase);
        var table = page.Locator("table.cost-project-report-table");
        Assert.Equal(new[] { "Dự án", "Ghi nhận trong kỳ", "Xác nhận trong kỳ", "Dự toán", "Thao tác" },
            (await table.Locator("thead th").AllTextContentsAsync()).Select(x => x.Trim()));
        Assert.Contains("999", await table.Locator("td[data-label='Ghi nhận trong kỳ']").InnerTextAsync());
        await AssertReportListLayout(page, filtered: true);
        await Task12CostUiTests.AssertListAction(page, "Chi tiết");
        await table.GetByRole(AriaRole.Link, new() { Name = "Chi tiết" }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("/CostReport/Details", StringComparison.OrdinalIgnoreCase));
        var summary = await page.Locator("#cost-summary-panel").InnerTextAsync();
        Assert.Contains("Chi phí xác nhận lũy kế", summary);
        Assert.Contains("Trạng thái hiện tại", summary);
        await page.GetByRole(AriaRole.Link, new() { Name = "Quay lại" }).ClickAsync();
        await page.Locator(".quality-search-controls").GetByRole(AriaRole.Link, new() { Name = "Xóa lọc" }).ClickAsync();
        Assert.Equal("", new Uri(page.Url).Query);
        Assert.Equal("", await page.Locator("#ProjectId").InputValueAsync());
        Assert.Equal("", await page.Locator(".quality-search-controls input[type=search]").InputValueAsync());
        await AssertReportListLayout(page, filtered: false);
    }

    [Fact]
    public async Task DefaultListsShowScopedProjectsAndLiveDetailPreservesListFilters()
    {
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, RoleNames.ProjectManager);
        await page.GotoAsync(fixture.BaseUrl + "/CostReport");
        var table = page.Locator("table.cost-project-report-table");
        Assert.True(await table.IsVisibleAsync());
        Assert.Contains("UI-ACTIVE", await table.InnerTextAsync());
        Assert.DoesNotContain("UI-OUTSIDE", await table.InnerTextAsync());
        await Task12CostUiTests.AssertListAction(page, "Chi tiết");
        var oldUrl = page.Url;
        await page.Locator("#ProjectId").SelectOptionAsync(fixture.ActiveId.ToString());
        Assert.Equal(oldUrl, page.Url);
        await page.Locator(".quality-search-controls input[type=search]").FillAsync("UI-ACTIVE");
        await page.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("keyword=UI-ACTIVE", StringComparison.OrdinalIgnoreCase));
        Assert.Single(await table.Locator("tbody tr").AllInnerTextsAsync());
        await Task12CostUiTests.AssertMobileSearch(page, ".quality-search-controls");
        await table.GetByRole(AriaRole.Link, new() { Name = "Chi tiết" }).ClickAsync();
        await page.WaitForURLAsync(url => new Uri(url).AbsolutePath.Equals("/CostReport/Details", StringComparison.OrdinalIgnoreCase));
        Assert.True(await page.Locator("#cost-summary-panel").IsVisibleAsync());
        await page.GetByRole(AriaRole.Tab, new() { Name = "Danh mục chi phí trong kỳ" }).ClickAsync();
        Assert.True(await page.Locator("#cost-categories-panel").IsVisibleAsync());
        await page.GetByRole(AriaRole.Link, new() { Name = "Quay lại" }).ClickAsync();
        Assert.Contains("keyword=UI-ACTIVE", page.Url, StringComparison.OrdinalIgnoreCase);
        await page.GetByRole(AriaRole.Navigation, new() { Name = "Chế độ báo cáo chi phí" })
            .GetByRole(AriaRole.Link, new() { Name = "Đã chốt" }).ClickAsync();
        await page.WaitForURLAsync(url => new Uri(url).AbsolutePath.Equals("/CostSnapshot", StringComparison.OrdinalIgnoreCase));
        Assert.True(await page.Locator("table.cost-project-report-table").IsVisibleAsync());
        Assert.Contains("UI-ACTIVE", await page.Locator("table.cost-project-report-table").InnerTextAsync());
        foreach (var width in new[] { 320, 768, 1024 })
        {
            await page.SetViewportSizeAsync(width, 900);
            Assert.True(await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth <= document.documentElement.clientWidth"));
        }
        await page.GetByRole(AriaRole.Navigation, new() { Name = "Chế độ báo cáo chi phí" })
            .GetByRole(AriaRole.Link, new() { Name = "Hiện hành" }).ClickAsync();
        Assert.Contains("keyword=UI-ACTIVE", page.Url, StringComparison.OrdinalIgnoreCase);
        await page.GotoAsync($"{fixture.BaseUrl}/CostReport?ProjectId={fixture.ActiveId}&StartDate=2026-03-01&EndDate=2026-03-03#cost-categories");
        await page.WaitForURLAsync(url => url.Contains("/CostReport/Details", StringComparison.Ordinal) && url.EndsWith("#cost-categories", StringComparison.Ordinal));
        Assert.True(await page.Locator("#cost-categories-panel").IsVisibleAsync());
    }

    [Fact]
    public async Task CostReportDirectUrlChecksEightRolesAndProjectScope()
    {
        foreach (var role in RoleNames.All)
        {
            await using var context = await fixture.Browser.NewContextAsync();
            await fixture.LoginAsync(context, role);
            var url = $"{fixture.BaseUrl}/CostReport?ProjectId={fixture.ActiveId}&StartDate=2026-03-01&EndDate=2026-03-03";
            var response = await context.APIRequest.GetAsync(url, new() { MaxRedirects = 0 });
            Assert.Equal(role is RoleNames.Admin or RoleNames.ProjectDirector or RoleNames.ProjectManager ? 200 : 302, response.Status);
            foreach (var format in new[] { "xlsx", "pdf" })
            {
                var download = await context.APIRequest.GetAsync(
                    $"{fixture.BaseUrl}/CostReport/DownloadMaintenance?ProjectId={fixture.ActiveId}&StartDate=2026-03-01&EndDate=2026-03-03&format={format}",
                    new() { MaxRedirects = 0 });
                Assert.Equal(role is RoleNames.Admin or RoleNames.ProjectDirector or RoleNames.ProjectManager ? 200 : 404, download.Status);
            }
            var outside = await context.APIRequest.GetAsync(
                $"{fixture.BaseUrl}/CostReport?ProjectId={fixture.OutsideId}&StartDate=2026-03-01&EndDate=2026-03-03",
                new() { MaxRedirects = 0 });
            Assert.Equal(role == RoleNames.Admin ? 200 : role is RoleNames.ProjectDirector or RoleNames.ProjectManager ? 404 : 302, outside.Status);
        }
        await using (var db = fixture.OpenDb())
        {
            var manager = await db.Users.SingleAsync(x => x.Email == fixture.Emails[RoleNames.ProjectManager]);
            var clientRole = await db.Roles.SingleAsync(x => x.Name == RoleNames.ClientRepresentative);
            db.UserRoles.Add(new IdentityUserRole<string> { UserId = manager.Id, RoleId = clientRole.Id });
            await db.SaveChangesAsync();
        }
        await using var hybrid = await fixture.Browser.NewContextAsync();
        await fixture.LoginAsync(hybrid, RoleNames.ProjectManager);
        var denied = await hybrid.APIRequest.GetAsync(
            $"{fixture.BaseUrl}/CostReport?ProjectId={fixture.ActiveId}&StartDate=2026-03-01&EndDate=2026-03-03",
            new() { MaxRedirects = 0 });
        Assert.Equal(302, denied.Status);
        var hybridDownload = await hybrid.APIRequest.GetAsync(
            $"{fixture.BaseUrl}/CostReport/DownloadMaintenance?ProjectId={fixture.ActiveId}&StartDate=2026-03-01&EndDate=2026-03-03&format=xlsx");
        Assert.Equal(404, hybridDownload.Status);
    }

    [Fact]
    public async Task ReportShowsInclusiveEndDateAndUnknownVarianceWithoutBaseline()
    {
        var marker = $"Report-{Guid.NewGuid():N}";
        await using (var db = fixture.OpenDb())
        {
            var manager = await db.Users.SingleAsync(x => x.Email == fixture.Emails[RoleNames.ProjectManager]);
            db.ProjectExpenses.Add(new ProjectExpense
            {
                ProjectId = fixture.ActiveId, RecordedById = manager.Id, Category = "Legacy",
                Description = marker, ExpenseDate = new DateTime(2026, 3, 3), Amount = 20.25m
            });
            await db.SaveChangesAsync();
        }
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, RoleNames.ProjectDirector);
        var response = await page.GotoAsync(
            $"{fixture.BaseUrl}/CostReport/Details?ProjectId={fixture.ActiveId}&StartDate=2026-03-01&EndDate=2026-03-03&expenseKeyword={marker}");
        Assert.Equal(200, response!.Status);
        Assert.Contains("chênh lệch không xác định", await page.Locator("#cost-summary-panel").InnerTextAsync());
        await page.GetByRole(AriaRole.Tab, new() { Name = "Chi tiết chi phí trong kỳ" }).ClickAsync();
        var content = await page.Locator("main").InnerTextAsync();
        Assert.Contains(marker, content);
        Assert.False(await page.Locator("#cost-summary-panel").IsVisibleAsync());
        Assert.DoesNotContain("Phân bổ dự toán cả cây", content);
    }

    [Fact]
    public async Task MaintenanceReferenceIsShownSeparatelyOnlyToFinancialRoles()
    {
        var marker = $"Maintenance-{Guid.NewGuid():N}";
        await using (var db = fixture.OpenDb())
        {
            var equipment = new Equipment { EquipmentCode = $"EQ-{Guid.NewGuid():N}", Name = marker };
            db.Equipment.Add(equipment);
            await db.SaveChangesAsync();
            db.EquipmentMaintenanceLogs.Add(new EquipmentMaintenanceLog
            {
                EquipmentId = equipment.Id, ProjectId = fixture.ActiveId, MaintenanceType = "Repair",
                PerformedAt = new DateTime(2026, 3, 3, 23, 59, 59), Cost = 72.25m
            });
            await db.SaveChangesAsync();
        }
        var url = $"{fixture.BaseUrl}/CostReport/Details?ProjectId={fixture.ActiveId}&StartDate=2026-03-01&EndDate=2026-03-03&maintenanceKeyword={marker}";
        await using var directorContext = await fixture.Browser.NewContextAsync();
        var director = await fixture.LoginAsync(directorContext, RoleNames.ProjectDirector);
        Assert.Equal(200, (await director.GotoAsync(url))!.Status);
        await director.GetByRole(AriaRole.Tab, new() { Name = "Chi phí bảo trì tham chiếu trong kỳ" }).ClickAsync();
        var content = await director.Locator("main").InnerTextAsync();
        Assert.Contains(marker, content);
        Assert.DoesNotContain("Ngày thực hiện theo ngày địa phương TASK-09", content);
        await using var workerContext = await fixture.Browser.NewContextAsync();
        await fixture.LoginAsync(workerContext, RoleNames.Worker);
        var denied = await workerContext.APIRequest.GetAsync(url, new() { MaxRedirects = 0 });
        Assert.Equal(302, denied.Status);
        Assert.DoesNotContain(marker, await denied.TextAsync());
    }

    [Fact]
    public async Task ReportDetailSummaryUsesContractGridWithoutNavigationTabs()
    {
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, RoleNames.ProjectDirector);
        await page.GotoAsync($"{fixture.BaseUrl}/CostReport/Details?ProjectId={fixture.ActiveId}&StartDate=1900-01-01&EndDate=1900-01-02");
        Assert.Equal(0, await page.Locator("main > .module-tabs").CountAsync());
        var summary = page.Locator("#cost-report-summary.card .card-body > dl.row");
        Assert.Equal(1, await summary.CountAsync());
        Assert.Contains("Chưa có dự toán được phê duyệt", await summary.InnerTextAsync());
        Assert.Equal(1, await summary.Locator("dt", new() { HasText = "Trạng thái hiện tại" }).CountAsync());
        Assert.Equal(1, await page.GetByRole(AriaRole.Link, new() { Name = "Quay lại" }).CountAsync());
        foreach (var width in new[] { 320, 768, 1280 })
        {
            await page.SetViewportSizeAsync(width, 900);
            Assert.True(await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth <= document.documentElement.clientWidth"));
        }
    }

    [Fact]
    public async Task MaintenanceExportsFollowSelectedTabAndHistory()
    {
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, RoleNames.ProjectDirector);
        var url = $"{fixture.BaseUrl}/CostReport/Details?ProjectId={fixture.ActiveId}&StartDate=2032-03-01&EndDate=2032-03-03";
        await page.GotoAsync(url);
        var exports = page.Locator("main [data-detail-show-for=cost-maintenance-panel]");
        Assert.Equal(2, await exports.CountAsync());
        Assert.Equal(0, await page.Locator("#cost-maintenance-panel a[href*='DownloadMaintenance']").CountAsync());
        Assert.False(await exports.First.IsVisibleAsync());
        Assert.False(await exports.Last.IsVisibleAsync());
        foreach (var id in new[] { "cost-categories", "cost-work-items", "cost-maintenance", "cost-expenses", "cost-summary" })
        {
            await page.Locator($"[data-detail-tab='{id}-panel']").ClickAsync();
            Assert.Equal(id == "cost-maintenance", await exports.First.IsVisibleAsync());
            Assert.Equal(id == "cost-maintenance", await exports.Last.IsVisibleAsync());
        }
        await page.GotoAsync(url + "&maintenanceKeyword=kiemtra#cost-maintenance");
        Assert.True(await exports.First.IsVisibleAsync());
        Assert.True(await exports.Last.IsVisibleAsync());
        await page.ReloadAsync();
        Assert.True(await exports.First.IsVisibleAsync());
        Assert.Contains("maintenanceKeyword=kiemtra", page.Url);
        await page.Locator("[data-detail-tab=cost-expenses-panel]").ClickAsync();
        Assert.False(await exports.First.IsVisibleAsync());
        await page.GoBackAsync();
        await page.WaitForURLAsync(current => current.EndsWith("#cost-maintenance", StringComparison.Ordinal));
        await exports.First.WaitForAsync(new() { State = WaitForSelectorState.Visible });
        await page.GoForwardAsync();
        await page.WaitForURLAsync(current => current.EndsWith("#cost-expenses", StringComparison.Ordinal));
        await exports.First.WaitForAsync(new() { State = WaitForSelectorState.Hidden });
        await page.GotoAsync(url + "#unknown");
        Assert.False(await exports.First.IsVisibleAsync());
    }

    [Fact]
    public async Task ReportTabsFiltersExportsAndModeNavigationPreserveState()
    {
        var marker = "RPTUI-" + Guid.NewGuid().ToString("N");
        await using (var db = fixture.OpenDb())
        {
            var manager = await db.Users.SingleAsync(x => x.Email == fixture.Emails[RoleNames.ProjectManager]);
            var director = await db.Users.SingleAsync(x => x.Email == fixture.Emails[RoleNames.ProjectDirector]);
            var project = await db.Projects.SingleAsync(x => x.Id == fixture.ActiveId);
            var version = (await db.ProjectBudgetVersions.Where(x => x.ProjectId == fixture.ActiveId)
                .Select(x => (int?)x.VersionNo).MaxAsync() ?? 0) + 1;
            db.ProjectBudgetVersions.Add(new ProjectBudgetVersion
            {
                ProjectId = fixture.ActiveId, VersionNo = version, CreatedById = manager.Id, ApprovedById = director.Id,
                ApprovedAt = new DateTime(2031, 1, 1), EffectiveDate = new DateTime(2031, 1, 1),
                CreatedAt = new DateTime(2031, 1, 1), ChangeReason = marker, CurrencyCode = project.CurrencyCode,
                Status = BudgetVersionStatus.Approved, TotalBudgetAmount = 1000m
            });
            for (var index = 0; index < 23; index++)
                db.ProjectExpenses.Add(new ProjectExpense
                {
                    ProjectId = fixture.ActiveId, RecordedById = manager.Id, ExpenseDate = new DateTime(2032, 3, 2),
                    Category = index == 22 ? "UI-B" : "UI-A", Description = marker, Amount = 10m,
                    CurrencyCode = project.CurrencyCode, Status = index == 22 ? ExpenseStatus.Draft : ExpenseStatus.Confirmed
                });
            var equipment = new Equipment { EquipmentCode = $"EQ-{Guid.NewGuid():N}", Name = marker };
            db.Equipment.Add(equipment);
            await db.SaveChangesAsync();
            for (var index = 0; index < 24; index++)
                db.EquipmentMaintenanceLogs.Add(new EquipmentMaintenanceLog
                {
                    EquipmentId = equipment.Id, ProjectId = fixture.ActiveId, MaintenanceType = index == 23 ? "Inspection" : "Repair",
                    PerformedAt = new DateTime(2032, 3, 2).AddMinutes(index), Cost = 1m
                });
            await db.SaveChangesAsync();
        }
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, RoleNames.ProjectDirector);
        await page.GotoAsync($"{fixture.BaseUrl}/CostReport/Details?ProjectId={fixture.ActiveId}&StartDate=2032-03-01&EndDate=2032-03-03");
        Assert.Equal(0, await page.Locator("#ProjectId, #StartDate, #EndDate").CountAsync());
        Assert.Equal(0, await page.GetByRole(AriaRole.Button, new() { Name = "Xem báo cáo" }).CountAsync());
        Assert.Equal(0, await page.Locator("main > .module-tabs").CountAsync());
        Assert.Equal(5, await page.GetByRole(AriaRole.Tab).CountAsync());
        Assert.True(await page.Locator("#cost-summary-panel").IsVisibleAsync());
        Assert.False(await page.Locator("#cost-categories-panel").IsVisibleAsync());
        Assert.Equal(1, await page.Locator("#cost-report-summary.card .card-body > dl.row").CountAsync());
        var summary = await page.Locator("#cost-report-summary dt").AllInnerTextsAsync();
        Assert.All(summary, line => Assert.DoesNotContain("·", line));
        foreach (var label in new[] { "Dự án", "Tiền tệ", "Chi phí ghi nhận trong kỳ", "Chi phí xác nhận trong kỳ", "Dự toán phiên bản", "Chênh lệch", "Tỷ lệ" })
            Assert.Single(summary, line => line.StartsWith(label, StringComparison.Ordinal));
        Assert.Equal(230m.ToString("N2"), (await page.Locator("#cost-report-summary dt", new() { HasText = "Chi phí ghi nhận trong kỳ" }).Locator("+ dd").InnerTextAsync()).Trim());
        Assert.Equal(220m.ToString("N2"), (await page.Locator("#cost-report-summary dt", new() { HasText = "Chi phí xác nhận trong kỳ" }).Locator("+ dd").InnerTextAsync()).Trim());
        Assert.Equal(1000m.ToString("N2"), (await page.Locator("#cost-report-summary dt", new() { HasText = "Dự toán phiên bản" }).Locator("+ dd").InnerTextAsync()).Trim());
        var summaryText = await page.Locator("#cost-report-summary dl").EvaluateAsync<string>(@"dl =>
            [...dl.querySelectorAll('dt')].filter(dt => dt.textContent.trim() !== 'Trạng thái hiện tại')
                .map(dt => dt.textContent.trim() + ':' + dt.nextElementSibling.textContent.trim()).join('|')");
        foreach (var id in new[] { "cost-categories", "cost-work-items", "cost-maintenance", "cost-expenses" })
        {
            var tab = page.Locator($"[data-detail-tab='{id}-panel']");
            await tab.ClickAsync();
            Assert.EndsWith("#" + id, page.Url);
            var panel = page.Locator("#" + id + "-panel");
            Assert.True(await panel.IsVisibleAsync());
            Assert.True(await panel.EvaluateAsync<bool>("el => el.lastElementChild.matches('.cost-pagination')"));
            Assert.Equal(1, await panel.Locator(".quality-search-controls").CountAsync());
            Assert.True(await panel.Locator("table").EvaluateAsync<bool>(@"table =>
                [...table.querySelectorAll('thead th, tbody tr:first-child td')].every(cell =>
                    Math.abs(parseFloat(getComputedStyle(cell).paddingTop) -
                             parseFloat(getComputedStyle(document.documentElement).fontSize)) < .1)"));
        }
        foreach (var width in new[] { 320, 768, 1024 })
        {
            await page.SetViewportSizeAsync(width, 900);
            foreach (var id in new[] { "cost-categories", "cost-work-items", "cost-maintenance", "cost-expenses" })
            {
                await page.Locator($"[data-detail-tab='{id}-panel']").ClickAsync();
                Assert.True(await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth <= document.documentElement.clientWidth"));
            }
        }
        var expenses = page.Locator("#cost-expenses-panel");
        var oldUrl = page.Url;
        await expenses.Locator("select[name=expenseStatus]").SelectOptionAsync("Confirmed");
        await expenses.Locator("select[name=expenseCategory]").SelectOptionAsync("UI-A");
        Assert.Equal(oldUrl, page.Url);
        await expenses.Locator("input[type=search]").FillAsync(marker);
        await expenses.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("expenseStatus=Confirmed", StringComparison.Ordinal));
        Assert.Contains("22 mục", await expenses.Locator(".table-pagination").InnerTextAsync());
        await Task12CostUiTests.AssertMobileSearch(page, "#cost-expenses-panel .quality-search-controls");
        await expenses.Locator(".table-pagination").GetByRole(AriaRole.Link, new() { Name = "2", Exact = true }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("expensePage=2", StringComparison.OrdinalIgnoreCase) &&
            url.EndsWith("#cost-expenses", StringComparison.Ordinal));
        await page.ReloadAsync();
        await page.WaitForURLAsync(url => url.EndsWith("#cost-expenses", StringComparison.Ordinal));
        Assert.True(await expenses.IsVisibleAsync());
        await page.Locator("[data-detail-tab=cost-maintenance-panel]").ClickAsync();
        var maintenance = page.Locator("#cost-maintenance-panel");
        var exports = page.Locator("main [data-detail-show-for=cost-maintenance-panel]");
        Assert.Equal(2, await exports.CountAsync());
        Assert.Equal(0, await maintenance.Locator("a[href*='DownloadMaintenance']").CountAsync());
        foreach (var width in new[] { 320, 768, 1024, 1366, 1920 })
        {
            await page.SetViewportSizeAsync(width, 900);
            var geometry = await exports.First.EvaluateAsync<string>(@"el => {
                const next = el.nextElementSibling, a = el.getBoundingClientRect(), b = next.getBoundingClientRect();
                const back = next.nextElementSibling, c = back.getBoundingClientRect();
                const header = el.parentElement.parentElement, title = header.querySelector('h1').getBoundingClientRect();
                const bounds = header.getBoundingClientRect(), group = el.parentElement.getBoundingClientRect();
                const valid = el.classList.contains('btn-success') && next.classList.contains('btn-danger') &&
                    getComputedStyle(el).backgroundColor === 'rgb(25, 135, 84)' &&
                    getComputedStyle(next).backgroundColor === 'rgb(220, 53, 69)' &&
                    back.textContent.trim() === 'Quay lại' && Math.abs(group.right - bounds.right) < 2 &&
                    (bounds.width < 700 || (Math.abs(a.top - b.top) < 2 && Math.abs(b.top - c.top) < 2 &&
                        b.left - a.right >= 0 && b.left - a.right < 12 && c.left - b.right >= 0 &&
                        c.left - b.right < 12 && Math.abs(title.top - a.top) < 20 && title.right < a.left)) &&
                    [el, next, back].every(x => x.classList.contains('w-auto') && x.classList.contains('text-nowrap') &&
                        getComputedStyle(x).color === 'rgb(255, 255, 255)');
                return valid ? '' : JSON.stringify({ a: a.toJSON(), b: b.toJSON(), c: c.toJSON(),
                    bounds: bounds.toJSON(), group: group.toJSON(), title: title.toJSON() });
            }");
            Assert.True(string.IsNullOrEmpty(geometry), $"{width}: {geometry}");
            Assert.True(await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth <= document.documentElement.clientWidth"));
        }
        await maintenance.Locator("select[name=maintenanceType]").SelectOptionAsync("Repair");
        await maintenance.Locator("input[type=search]").FillAsync(marker);
        await maintenance.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("maintenanceType=Repair", StringComparison.Ordinal));
        Assert.Contains("expenseStatus=Confirmed", page.Url);
        Assert.Contains("23 mục", await maintenance.Locator(".table-pagination").InnerTextAsync());
        await Task12CostUiTests.AssertMobileSearch(page, "#cost-maintenance-panel .quality-search-controls");
        var xlsx = await context.APIRequest.GetAsync(fixture.BaseUrl + (await exports.First.GetAttributeAsync("href"))!);
        Assert.Equal(200, xlsx.Status);
        using (var workbook = new XLWorkbook(new MemoryStream(await xlsx.BodyAsync())))
            Assert.Contains(workbook.Worksheet("Bao tri").CellsUsed(), cell => cell.GetString() == "Kiểm tra");
        var pdf = await context.APIRequest.GetAsync(fixture.BaseUrl + (await exports.Last.GetAttributeAsync("href"))!);
        Assert.Equal(200, pdf.Status);
        Assert.Equal("%PDF-", System.Text.Encoding.ASCII.GetString(await pdf.BodyAsync(), 0, 5));
        var newSummary = await page.Locator("#cost-report-summary dl").EvaluateAsync<string>(@"dl =>
            [...dl.querySelectorAll('dt')].filter(dt => dt.textContent.trim() !== 'Trạng thái hiện tại')
                .map(dt => dt.textContent.trim() + ':' + dt.nextElementSibling.textContent.trim()).join('|')");
        Assert.Equal(summaryText, newSummary);
        await page.ReloadAsync();
        await page.WaitForURLAsync(url => url.EndsWith("#cost-maintenance", StringComparison.Ordinal));
        Assert.Contains("expenseStatus=Confirmed", page.Url);
        Assert.Contains("maintenanceType=Repair", page.Url);
        await maintenance.GetByRole(AriaRole.Link, new() { Name = "Xóa lọc" }).ClickAsync();
        Assert.DoesNotContain("maintenanceType=", page.Url);
        Assert.Contains("expenseStatus=Confirmed", page.Url);
        await page.Locator("[data-detail-tab=cost-categories-panel]").ClickAsync();
        await page.Locator("#cost-categories-panel select[name=categoryFilter]").SelectOptionAsync("UI-A");
        await page.Locator("#cost-categories-panel").GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("categoryFilter=UI-A", StringComparison.Ordinal));
        Assert.Single(await page.Locator("#cost-categories-panel tbody tr").AllInnerTextsAsync());
        await page.Locator("[data-detail-tab=cost-work-items-panel]").ClickAsync();
        await page.Locator("#cost-work-items-panel input[type=search]").FillAsync("not-a-work-item");
        await page.Locator("#cost-work-items-panel").GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("workItemKeyword=not-a-work-item", StringComparison.Ordinal));
        Assert.Contains("categoryFilter=UI-A", page.Url);
        await page.Locator("#cost-work-items-panel").GetByRole(AriaRole.Link, new() { Name = "Xóa lọc" }).ClickAsync();
        Assert.Contains("categoryFilter=UI-A", page.Url);
        Assert.Contains("expenseStatus=Confirmed", page.Url);
        await page.GotoAsync($"{fixture.BaseUrl}/CostReport/Details?ProjectId={fixture.ActiveId}&StartDate=2032-03-01&EndDate=2032-03-03#cost-categories");
        await page.WaitForURLAsync(url => url.EndsWith("#cost-categories", StringComparison.Ordinal));
        Assert.True(await page.Locator("#cost-categories-panel").IsVisibleAsync());
        Assert.Equal(0, await page.EvaluateAsync<int>("() => Math.round(window.scrollY)"));
        await page.GotoAsync(fixture.BaseUrl + "/CostSnapshot?returnReport=https%3A%2F%2Fexample.com");
        Assert.Equal("/CostReport", await page.GetByRole(AriaRole.Navigation, new() { Name = "Chế độ báo cáo chi phí" })
            .GetByRole(AriaRole.Link, new() { Name = "Hiện hành" }).GetAttributeAsync("href"));
    }

    [Fact]
    public async Task SubmittingLiveReportThenSwitchingModesKeepsSubmittedContextAndSummaryTab()
    {
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, RoleNames.ProjectDirector);
        await page.GotoAsync(fixture.BaseUrl + "/CostReport");
        await page.Locator("#ProjectId").SelectOptionAsync(fixture.ActiveId.ToString());
        await page.Locator("#StartDate").FillAsync("2026-03-01");
        await page.Locator("#EndDate").FillAsync("2026-03-03");
        await page.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("ProjectId=" + fixture.ActiveId, StringComparison.OrdinalIgnoreCase));
        await page.Locator("table.cost-project-report-table tbody").GetByRole(AriaRole.Link, new() { Name = "Chi tiết" }).ClickAsync();
        await page.WaitForURLAsync(url => new Uri(url).AbsolutePath.Equals("/CostReport/Details", StringComparison.OrdinalIgnoreCase));
        Assert.True(await page.Locator("#cost-summary-panel").IsVisibleAsync());
        await page.GetByRole(AriaRole.Tab, new() { Name = "Thông tin tổng hợp" }).ClickAsync();
        await page.ReloadAsync();
        Assert.EndsWith("#cost-summary", page.Url);
        Assert.True(await page.Locator("#cost-summary-panel").IsVisibleAsync());
        Assert.Equal(0, await page.Locator("main > .module-tabs").CountAsync());
        await page.GetByRole(AriaRole.Link, new() { Name = "Quay lại" }).ClickAsync();
        var modes = page.GetByRole(AriaRole.Navigation, new() { Name = "Chế độ báo cáo chi phí" });
        Assert.True(await modes.EvaluateAsync<bool>(@"nav => {
            const links = [...nav.querySelectorAll('a')], a = links[0].getBoundingClientRect(), b = links[1].getBoundingClientRect();
            return nav.classList.contains('nav-tabs') && Math.abs(a.top - b.top) < 2 && b.left >= a.right - 1 &&
                links.every(el => el.classList.contains('nav-link') && !el.classList.contains('btn')) &&
                links[0].classList.contains('active') && !links[1].classList.contains('active');
        }"));
        await modes.GetByRole(AriaRole.Link, new() { Name = "Đã chốt" }).ClickAsync();
        await page.WaitForURLAsync(url => new Uri(url).AbsolutePath.Equals("/CostSnapshot", StringComparison.OrdinalIgnoreCase));
        Assert.True(await page.GetByRole(AriaRole.Heading, new() { Name = "Báo cáo chi phí đã chốt" }).IsVisibleAsync());
        Assert.Equal("page", await page.GetByRole(AriaRole.Link, new() { Name = "Đã chốt" }).GetAttributeAsync("aria-current"));
        Assert.Contains("active", await page.GetByRole(AriaRole.Link, new() { Name = "Đã chốt" }).GetAttributeAsync("class"));
        Assert.DoesNotContain("active", await page.GetByRole(AriaRole.Link, new() { Name = "Hiện hành" }).GetAttributeAsync("class"));
        Assert.True(await page.Locator($"input[name=ProjectIds][value='{fixture.ActiveId}']").IsCheckedAsync());
        Assert.Equal("2026-03-01", await page.Locator("#StartDate").InputValueAsync());
        Assert.Equal("2026-03-03", await page.Locator("#EndDate").InputValueAsync());
        foreach (var width in new[] { 320, 768, 1024 })
        {
            await page.SetViewportSizeAsync(width, 900);
            Assert.True(await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth <= document.documentElement.clientWidth"));
        }
        await page.ReloadAsync();
        Assert.Equal("2026-03-01", await page.Locator("#StartDate").InputValueAsync());
        var snapshotSearch = page.Locator(".quality-search-controls");
        await snapshotSearch.Locator("input[type=search]").FillAsync("not-a-snapshot");
        await snapshotSearch.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("keyword=not-a-snapshot", StringComparison.OrdinalIgnoreCase));
        Assert.True(await page.Locator($"input[name=ProjectIds][value='{fixture.ActiveId}']").IsCheckedAsync());
        Assert.Equal("2026-03-01", await page.Locator("#StartDate").InputValueAsync());
        await snapshotSearch.GetByRole(AriaRole.Link, new() { Name = "Xóa lọc" }).ClickAsync();
        await page.WaitForURLAsync(url => !url.Contains("keyword=", StringComparison.OrdinalIgnoreCase));
        await page.GetByRole(AriaRole.Navigation, new() { Name = "Chế độ báo cáo chi phí" })
            .GetByRole(AriaRole.Link, new() { Name = "Hiện hành" }).ClickAsync();
        await page.WaitForURLAsync(url => new Uri(url).AbsolutePath.Equals("/CostReport", StringComparison.OrdinalIgnoreCase));
        Assert.True(await page.Locator("table.cost-project-report-table").IsVisibleAsync());
        Assert.Contains("StartDate=2026-03-01", page.Url, StringComparison.OrdinalIgnoreCase);

        await page.GotoAsync(fixture.BaseUrl + "/CostSnapshot");
        Assert.Equal(0, await page.Locator("input[name=ProjectIds]:checked").CountAsync());
        var outside = await context.APIRequest.GetAsync($"{fixture.BaseUrl}/CostSnapshot?projectId={fixture.OutsideId}");
        Assert.Equal(404, outside.Status);
        var invalid = await context.APIRequest.GetAsync($"{fixture.BaseUrl}/CostSnapshot?projectId={fixture.ActiveId}&startDate=2026-03-03&endDate=2026-03-01");
        Assert.Equal(400, invalid.Status);
    }
}
