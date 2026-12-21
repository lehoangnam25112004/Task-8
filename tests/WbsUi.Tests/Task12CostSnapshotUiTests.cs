using ClosedXML.Excel;
using ConstructionProjectManagement.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using Task = System.Threading.Tasks.Task;

namespace WbsUi.Tests;

public sealed class Task12CostSnapshotUiTests(WbsUiFixture fixture) : IClassFixture<WbsUiFixture>
{
    [Fact]
    public async Task DirectorClientApprovesOnlyFrozenSummaryAndClientDownloadRechecksScope()
    {
        var marker = $"Secret-{Guid.NewGuid():N}";
        await using (var db = fixture.OpenDb())
        {
            var manager = await db.Users.SingleAsync(x => x.Email == fixture.Emails[RoleNames.ProjectManager]);
            var director = await db.Users.SingleAsync(x => x.Email == fixture.Emails[RoleNames.ProjectDirector]);
            var role = await db.Roles.SingleAsync(x => x.Name == RoleNames.ClientRepresentative);
            db.UserRoles.Add(new IdentityUserRole<string> { UserId = director.Id, RoleId = role.Id });
            db.ProjectExpenses.AddRange(
                new ProjectExpense { ProjectId = fixture.ActiveId, RecordedById = manager.Id,
                    Category = "Other", Description = marker, Amount = 123m,
                    ExpenseDate = new DateTime(2031, 3, 2), Status = ExpenseStatus.Confirmed },
                new ProjectExpense { ProjectId = fixture.ActiveId, RecordedById = manager.Id,
                    Category = "Draft", Description = marker + "-draft", Amount = 99999999999.99m,
                    ExpenseDate = new DateTime(2031, 3, 2), Status = ExpenseStatus.Draft });
            for (var index = 0; index < 21; index++)
                db.ProjectExpenses.Add(new ProjectExpense
                {
                    ProjectId = fixture.ActiveId, RecordedById = manager.Id, Category = "Other",
                    Description = marker + "-draft-" + index, Amount = 1m,
                    ExpenseDate = new DateTime(2031, 3, 2), Status = ExpenseStatus.Draft
                });
            var equipment = new Equipment { EquipmentCode = $"EQ-{Guid.NewGuid():N}", Name = "Snapshot equipment" };
            db.Equipment.Add(equipment);
            await db.SaveChangesAsync();
            db.EquipmentMaintenanceLogs.AddRange(
                new EquipmentMaintenanceLog { EquipmentId = equipment.Id, ProjectId = fixture.ActiveId,
                    MaintenanceType = "Repair", PerformedAt = new DateTime(2031, 3, 2), Cost = 1m },
                new EquipmentMaintenanceLog { EquipmentId = equipment.Id, ProjectId = fixture.ActiveId,
                    MaintenanceType = "Inspection", PerformedAt = new DateTime(2031, 3, 2), Cost = 2m });
            await db.SaveChangesAsync();
        }

        await using var managerContext = await fixture.Browser.NewContextAsync();
        var managerPage = await fixture.LoginAsync(managerContext, RoleNames.ProjectManager);
        await managerPage.GotoAsync($"{fixture.BaseUrl}/CostSnapshot?keyword=UI-ACTIVE");
        var openForm = managerPage.GetByRole(AriaRole.Button, new() { Name = "Chốt báo cáo kỳ" });
        var modal = managerPage.Locator("#cost-snapshot-create");
        Assert.False(await modal.IsVisibleAsync());
        var token = await modal.Locator("input[name=__RequestVerificationToken]").InputValueAsync();
        foreach (var target in new[] { "/CostSnapshot?keyword=UI-ACTIVE", "https://example.com" })
        {
            var invalid = managerContext.APIRequest.CreateFormData();
            invalid.Set("__RequestVerificationToken", token);
            invalid.Set("ProjectIds", fixture.ActiveId.ToString());
            invalid.Set("StartDate", "2031-03-03");
            invalid.Set("EndDate", "2031-03-01");
            var redirectResponse = await managerContext.APIRequest.PostAsync(
                $"{fixture.BaseUrl}/CostSnapshot/Create?returnUrl={Uri.EscapeDataString(target)}", new() { Form = invalid, MaxRedirects = 0 });
            Assert.Equal(302, redirectResponse.Status);
            Assert.Equal(target.StartsWith("/", StringComparison.Ordinal) ? target : "/CostSnapshot", redirectResponse.Headers["location"]);
        }
        await managerPage.ReloadAsync();
        Assert.True(await openForm.EvaluateAsync<bool>(@"el => {
            const title = el.parentElement.querySelector('h1').getBoundingClientRect(), button = el.getBoundingClientRect();
            const parent = el.parentElement.getBoundingClientRect(), s = getComputedStyle(el);
            return el.classList.contains('btn-primary') && el.classList.contains('w-auto') &&
                s.color === 'rgb(255, 255, 255)' && s.backgroundColor !== 'rgba(0, 0, 0, 0)' &&
                Math.abs(title.top - button.top) < 20 && Math.abs(button.right - parent.right) < 2;
        }"));
        await openForm.ClickAsync();
        await modal.WaitForAsync(new() { State = WaitForSelectorState.Visible });
        foreach (var width in new[] { 320, 768, 1366 })
        {
            await managerPage.SetViewportSizeAsync(width, 900);
            Assert.True(await modal.Locator(".modal-footer").EvaluateAsync<bool>(@"footer => {
                const buttons = [...footer.querySelectorAll('button')], a = buttons[0].getBoundingClientRect(), b = buttons[1].getBoundingClientRect();
                return buttons.length === 2 && Math.abs(a.top - b.top) < 2 && b.left >= a.right &&
                    buttons.every(button => button.classList.contains('w-auto') &&
                        getComputedStyle(button).color === 'rgb(255, 255, 255)' &&
                        getComputedStyle(button).backgroundColor !== 'rgba(0, 0, 0, 0)' &&
                        ![...button.classList].some(name => name.startsWith('btn-outline-')));
            }"));
            Assert.True(await managerPage.EvaluateAsync<bool>("() => document.documentElement.scrollWidth <= document.documentElement.clientWidth"));
        }
        await modal.GetByRole(AriaRole.Button, new() { Name = "Hủy" }).ClickAsync();
        await modal.WaitForAsync(new() { State = WaitForSelectorState.Hidden });
        await openForm.ClickAsync();
        await modal.WaitForAsync(new() { State = WaitForSelectorState.Visible });
        await managerPage.Locator("#StartDate").FillAsync("2031-03-01");
        await managerPage.Locator("#EndDate").FillAsync("2031-03-03");
        await managerPage.GetByRole(AriaRole.Button, new() { Name = "Chốt báo cáo chi phí" }).ClickAsync();
        Assert.True(await modal.Locator("#snapshot-project-error").IsVisibleAsync());
        await modal.Locator("#ProjectIds").ClickAsync();
        await modal.Locator($"input[name=ProjectIds][value='{fixture.ActiveId}']").CheckAsync();
        Assert.Contains("1 dự án", await modal.Locator("#ProjectIds").InnerTextAsync());
        Assert.False(await modal.Locator("#snapshot-project-error").IsVisibleAsync());
        await modal.Locator("#ProjectIds").ClickAsync();
        await managerPage.GetByRole(AriaRole.Button, new() { Name = "Chốt báo cáo chi phí" }).ClickAsync();
        Assert.Contains("/CostSnapshot/Details/", managerPage.Url);
        var id = new Uri(managerPage.Url).AbsolutePath.Split('/').Last();
        Assert.Contains("returnUrl=", managerPage.Url, StringComparison.OrdinalIgnoreCase);
        await managerPage.GetByRole(AriaRole.Link, new() { Name = "Quay lại" }).ClickAsync();
        Assert.Contains("keyword=UI-ACTIVE", managerPage.Url, StringComparison.OrdinalIgnoreCase);
        await managerPage.GoBackAsync();
        await managerPage.GetByRole(AriaRole.Tab, new() { Name = "Chi tiết chi phí" }).ClickAsync();
        Assert.Contains(marker, await managerPage.Locator("main").InnerTextAsync());
        var liveDetail = $"/CostReport/Details?ProjectId={fixture.ActiveId}&StartDate=2031-03-01&EndDate=2031-03-03#cost-summary";
        await managerPage.GotoAsync($"{fixture.BaseUrl}/CostSnapshot?filterProjectId={fixture.ActiveId}&returnReport={Uri.EscapeDataString(liveDetail)}");
        await Task12CostUiTests.AssertListAction(managerPage, "Chi tiết");
        var snapshotRow = managerPage.Locator("table.cost-list-table tbody tr").First;
        Assert.Contains("123", await snapshotRow.InnerTextAsync());
        Assert.Equal(new[] { "Dự án", "Kỳ chốt", "Ghi nhận trong kỳ", "Xác nhận trong kỳ", "Dự toán", "Thao tác" },
            (await managerPage.Locator("table.cost-list-table thead th").AllTextContentsAsync()).Select(x => x.Trim()));
        Assert.True(await snapshotRow.Locator("td[data-label='Kỳ chốt'] span").EvaluateAsync<bool>(@"el => {
            const range = document.createRange(); range.selectNodeContents(el);
            return range.getClientRects().length === 1 && !el.closest('td').querySelector('br');
        }"));
        await Task12CostReportUiTests.AssertReportListLayout(managerPage, filtered: true);
        await Task12CostUiTests.AssertMobileSearch(managerPage, ".quality-search-controls");
        var listUrl = managerPage.Url;
        await managerPage.Locator("#filterProjectId").SelectOptionAsync("");
        Assert.Equal(listUrl, managerPage.Url);
        await managerPage.Locator("#filterProjectId").SelectOptionAsync(fixture.ActiveId.ToString());
        await managerPage.Locator("#filterStartDate").FillAsync("2031-04-01");
        await managerPage.Locator("#filterEndDate").FillAsync("2031-04-03");
        await managerPage.Locator(".quality-search-controls input[type=search]").FillAsync("UI-ACTIVE");
        Assert.Equal(listUrl, managerPage.Url);
        await managerPage.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await managerPage.WaitForURLAsync(url => url.Contains("filterStartDate=2031-04-01", StringComparison.OrdinalIgnoreCase));
        Assert.Contains("Không tìm thấy dữ liệu phù hợp", await managerPage.Locator("table.cost-project-report-table").InnerTextAsync());
        await managerPage.Locator("#filterStartDate").FillAsync("2031-03-01");
        await managerPage.Locator("#filterEndDate").FillAsync("2031-03-03");
        await managerPage.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await managerPage.WaitForURLAsync(url => url.Contains("filterStartDate=2031-03-01", StringComparison.OrdinalIgnoreCase));
        Assert.Contains("filterProjectId=" + fixture.ActiveId, managerPage.Url, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("filterEndDate=2031-03-03", managerPage.Url, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("keyword=UI-ACTIVE", managerPage.Url, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("123", await snapshotRow.InnerTextAsync());
        await Task12CostUiTests.AssertMobileSearch(managerPage, ".quality-search-controls");
        await managerPage.Locator(".quality-search-controls").GetByRole(AriaRole.Link, new() { Name = "Xóa lọc" }).ClickAsync();
        Assert.DoesNotContain("filterProjectId=", managerPage.Url, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("filterStartDate=", managerPage.Url, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("filterEndDate=", managerPage.Url, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("keyword=", managerPage.Url, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("returnReport=", managerPage.Url, StringComparison.OrdinalIgnoreCase);
        await managerPage.Locator("#filterProjectId").SelectOptionAsync(fixture.ActiveId.ToString());
        await managerPage.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await snapshotRow.GetByRole(AriaRole.Link, new() { Name = "Chi tiết" }).ClickAsync();
        await managerPage.Locator("#snapshot-summary-panel").WaitForAsync(new() { State = WaitForSelectorState.Visible });
        Assert.Equal(5, await managerPage.GetByRole(AriaRole.Tab).CountAsync());
        Assert.Equal(0, await managerPage.Locator("main > .module-tabs").CountAsync());
        var general = managerPage.Locator("#snapshot-summary-panel > .card").First;
        var summaryLines = await general.Locator(".card-body > dl.row > dt").AllInnerTextsAsync();
        foreach (var label in new[] { "Từ ngày (UTC+07)", "Đến hết ngày (UTC+07)", "Người chốt",
                     "Thời điểm chốt (UTC)", "Trạng thái dữ liệu", "Trạng thái công bố" })
            Assert.Single(summaryLines, line => line == label);
        Assert.All(summaryLines, line => Assert.DoesNotContain("·", line));
        Assert.Equal("01/03/2031", (await general.Locator("dd").Nth(0).InnerTextAsync()).Trim());
        Assert.Equal("03/03/2031", (await general.Locator("dd").Nth(1).InnerTextAsync()).Trim());
        Assert.Equal("Chưa công bố", (await general.Locator("dd").Nth(5).InnerTextAsync()).Trim());
        var projectSummary = managerPage.Locator($"#snapshot-summary-panel [data-snapshot-project='{fixture.ActiveId}']");
        Assert.Equal(1, await projectSummary.Locator(".card-body > dl.row").CountAsync());
        Assert.Equal(new[] { "Dự án", "Truy xuất lúc UTC", "Tiền tệ", "Dự toán phiên bản", "Dự toán",
            "Ghi nhận trong kỳ", "Xác nhận trong kỳ", "Xác nhận lũy kế", "Chênh lệch",
            "Chưa phân bổ WBS ghi nhận", "Chưa phân bổ WBS xác nhận" },
            await projectSummary.Locator("dt").AllInnerTextsAsync());
        Assert.Equal("UI-ACTIVE", (await projectSummary.Locator("dd").Nth(0).InnerTextAsync()).Trim());
        Assert.Equal(123m.ToString("N2"), (await projectSummary.Locator("dd").Nth(6).InnerTextAsync()).Trim());
        Assert.Equal(0, await managerPage.Locator("main > p").Filter(new() { HasText = "Trạng thái công bố:" }).CountAsync());
        Assert.True(await managerPage.GetByRole(AriaRole.Link, new() { Name = "Quay lại" }).EvaluateAsync<bool>(@"el =>
            el.classList.contains('w-auto') && getComputedStyle(el).color === 'rgb(255, 255, 255)' &&
            getComputedStyle(el).backgroundColor !== 'rgba(0, 0, 0, 0)'"));
        var exportButtons = managerPage.Locator("a[href*='/CostSnapshot/Download/']");
        Assert.Equal(2, await exportButtons.CountAsync());
        Assert.True(await exportButtons.First.EvaluateAsync<bool>(@"el => {
            const next = el.nextElementSibling, a = el.getBoundingClientRect(), b = next.getBoundingClientRect();
            return el.classList.contains('btn-success') && next.classList.contains('btn-danger') &&
                Math.abs(a.top - b.top) < 2 && b.left >= a.right &&
                [el, next].every(x => x.classList.contains('w-auto') && getComputedStyle(x).color === 'rgb(255, 255, 255)');
        }"));
        foreach (var width in new[] { 320, 768, 1024, 1366 })
        {
            await managerPage.SetViewportSizeAsync(width, 900);
            Assert.True(await managerPage.EvaluateAsync<bool>("() => document.documentElement.scrollWidth <= document.documentElement.clientWidth"));
            if (width >= 1024)
                Assert.True(await exportButtons.First.EvaluateAsync<bool>(@"el => {
                    const group = el.parentElement.parentElement, header = group.parentElement;
                    const title = header.querySelector('h1').getBoundingClientRect();
                    const a = el.getBoundingClientRect(), b = el.nextElementSibling.getBoundingClientRect();
                    const c = group.lastElementChild.getBoundingClientRect();
                    return Math.abs(a.top - b.top) < 2 && Math.abs(a.top - c.top) < 2 &&
                        Math.abs(title.top - a.top) < 20 && title.right < a.left &&
                        Math.abs(c.right - header.getBoundingClientRect().right) < 2;
                }"));
        }
        foreach (var (tabName, panelId) in new[]
                 {
                     ("Danh mục chi phí", "snapshot-categories-panel"), ("Hạng mục WBS", "snapshot-work-items-panel"),
                     ("Chi phí bảo trì tham chiếu", "snapshot-maintenance-panel"), ("Chi tiết chi phí", "snapshot-expenses-panel")
                 })
        {
            await managerPage.GetByRole(AriaRole.Tab, new() { Name = tabName }).ClickAsync();
            var panel = managerPage.Locator("#" + panelId);
            Assert.True(await panel.Locator(".quality-search-filters select").CountAsync() >= 1);
            Assert.Equal(1, await panel.Locator(".quality-search-controls input[type=search]").CountAsync());
            Assert.True(await panel.EvaluateAsync<bool>("el => el.lastElementChild.matches('.cost-pagination')"));
            foreach (var width in new[] { 320, 768, 1366 })
            {
                await managerPage.SetViewportSizeAsync(width, 900);
                Assert.True(await managerPage.EvaluateAsync<bool>("() => document.documentElement.scrollWidth <= document.documentElement.clientWidth"));
            }
        }
        await managerPage.GetByRole(AriaRole.Tab, new() { Name = "Danh mục chi phí" }).ClickAsync();
        var categoriesPanel = managerPage.Locator("#snapshot-categories-panel");
        var initialUrl = managerPage.Url;
        await categoriesPanel.Locator($"select[name=project{fixture.ActiveId}CategoriesFilter]").SelectOptionAsync("Other");
        Assert.Equal(initialUrl, managerPage.Url);
        await categoriesPanel.Locator("input[type=search]").FillAsync("Other");
        await categoriesPanel.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await categoriesPanel.Locator("tbody tr").First.WaitForAsync();
        Assert.Single(await categoriesPanel.Locator("tbody tr").AllInnerTextsAsync());
        await Task12CostUiTests.AssertMobileSearch(managerPage, "#snapshot-categories-panel .quality-search-controls");
        await managerPage.GetByRole(AriaRole.Tab, new() { Name = "Hạng mục WBS" }).ClickAsync();
        var workPanel = managerPage.Locator("#snapshot-work-items-panel");
        await workPanel.Locator($"select[name=project{fixture.ActiveId}WorkItemsFilter]").SelectOptionAsync(fixture.ItemId.ToString());
        await workPanel.Locator("input[type=search]").FillAsync("UI");
        await workPanel.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await workPanel.Locator("tbody tr").First.WaitForAsync();
        Assert.Single(await workPanel.Locator("tbody tr").AllInnerTextsAsync());
        await managerPage.GetByRole(AriaRole.Tab, new() { Name = "Chi phí bảo trì tham chiếu" }).ClickAsync();
        var maintenancePanel = managerPage.Locator("#snapshot-maintenance-panel");
        await maintenancePanel.Locator($"select[name=project{fixture.ActiveId}MaintenanceType]").SelectOptionAsync("Inspection");
        await maintenancePanel.Locator("input[type=search]").FillAsync("Snapshot equipment");
        await maintenancePanel.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        Assert.Contains("Kiểm tra", await maintenancePanel.Locator("tbody").InnerTextAsync());
        Assert.DoesNotContain("Sửa chữa", await maintenancePanel.Locator("tbody").InnerTextAsync());
        await managerPage.GetByRole(AriaRole.Tab, new() { Name = "Chi tiết chi phí" }).ClickAsync();
        var expensePanel = managerPage.Locator("#snapshot-expenses-panel");
        await expensePanel.Locator($"select[name=project{fixture.ActiveId}ExpensesCategory]").SelectOptionAsync("Other");
        await expensePanel.Locator($"select[name=project{fixture.ActiveId}ExpensesStatus]").SelectOptionAsync("Confirmed");
        await expensePanel.Locator("input[type=search]").FillAsync(marker);
        await expensePanel.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await expensePanel.Locator("tbody tr").First.WaitForAsync();
        Assert.Single(await expensePanel.Locator("tbody tr").AllInnerTextsAsync());
        await Task12CostUiTests.AssertMobileSearch(managerPage, "#snapshot-expenses-panel .quality-search-controls");
        var internalExport = await managerContext.APIRequest.GetAsync(fixture.BaseUrl + (await exportButtons.First.GetAttributeAsync("href"))!);
        Assert.Equal(200, internalExport.Status);
        using (var workbook = new XLWorkbook(new MemoryStream(await internalExport.BodyAsync())))
            Assert.Contains(workbook.Worksheet("Chi phi").CellsUsed(), cell => cell.GetString().Contains(marker + "-draft-20"));
        await expensePanel.GetByRole(AriaRole.Link, new() { Name = "Xóa lọc" }).ClickAsync();
        Assert.Contains($"project{fixture.ActiveId}CategoriesFilter=Other", managerPage.Url);
        await expensePanel.Locator("input[type=search]").FillAsync(marker);
        await expensePanel.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        Assert.Contains("23 mục", await expensePanel.Locator(".table-pagination").InnerTextAsync());
        await expensePanel.Locator(".table-pagination").GetByRole(AriaRole.Link, new() { Name = "2", Exact = true }).ClickAsync();
        Assert.Contains($"project{fixture.ActiveId}ExpensesPage=2", managerPage.Url, StringComparison.OrdinalIgnoreCase);
        await managerPage.ReloadAsync();
        await expensePanel.WaitForAsync(new() { State = WaitForSelectorState.Visible });
        Assert.Equal(3, await expensePanel.Locator("tbody tr").CountAsync());
        await expensePanel.GetByRole(AriaRole.Link, new() { Name = "Xóa lọc" }).ClickAsync();
        await expensePanel.Locator("tbody tr").First.WaitForAsync();
        Assert.DoesNotContain($"project{fixture.ActiveId}ExpensesPage=2", managerPage.Url, StringComparison.OrdinalIgnoreCase);
        var filteredDetailUrl = managerPage.Url;
        await managerPage.GetByRole(AriaRole.Link, new() { Name = "Quay lại" }).ClickAsync();
        await managerPage.GetByRole(AriaRole.Navigation, new() { Name = "Chế độ báo cáo chi phí" })
            .GetByRole(AriaRole.Link, new() { Name = "Hiện hành" }).ClickAsync();
        await managerPage.WaitForURLAsync(url => new Uri(url).AbsolutePath.Equals("/CostReport/Details", StringComparison.OrdinalIgnoreCase));
        Assert.EndsWith("#cost-summary", managerPage.Url);
        Assert.Contains("StartDate=2031-03-01", managerPage.Url, StringComparison.OrdinalIgnoreCase);
        await managerPage.GotoAsync(filteredDetailUrl);
        Assert.Equal(0, await managerPage.Locator("#ProjectId, #StartDate, #EndDate").CountAsync());
        Assert.Equal(4, await managerPage.Locator(".quality-search-controls").CountAsync());
        await managerPage.GetByRole(AriaRole.Tab, new() { Name = "Danh mục chi phí" }).ClickAsync();
        var snapshotSearch = managerPage.Locator("#snapshot-categories-panel .quality-search-controls").First;
        await snapshotSearch.Locator("input[type=search]").FillAsync("Other");
        await snapshotSearch.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await managerPage.WaitForURLAsync(url => url.EndsWith($"#project{fixture.ActiveId}-categories", StringComparison.Ordinal));
        Assert.True(await managerPage.Locator("#snapshot-categories-panel").IsVisibleAsync());
        await managerPage.ReloadAsync();
        Assert.True(await managerPage.Locator("#snapshot-categories-panel").IsVisibleAsync());
        await Task12CostUiTests.AssertMobileSearch(managerPage, "#snapshot-categories-panel .quality-search-controls");
        await snapshotSearch.GetByRole(AriaRole.Link, new() { Name = "Xóa lọc" }).ClickAsync();
        var overflow = await managerPage.EvaluateAsync<string>(@"() => {
            const width = document.documentElement.clientWidth;
            return JSON.stringify({ width, scrollWidth: document.documentElement.scrollWidth,
                offenders: [...document.querySelectorAll('body *')].filter(el => el.getBoundingClientRect().right > width + 1)
                    .slice(0, 12).map(el => [el.tagName, el.className, el.textContent.trim().slice(0, 80), el.getBoundingClientRect().right]) });
        }");
        Assert.True(await managerPage.EvaluateAsync<bool>("() => document.documentElement.scrollWidth <= document.documentElement.clientWidth"), overflow);
        await managerPage.GetByRole(AriaRole.Link, new() { Name = "Quay lại" }).ClickAsync();
        Assert.Contains("filterProjectId=", managerPage.Url);
        var detail = $"{fixture.BaseUrl}/CostSnapshot/Details/{id}";
        var download = $"{fixture.BaseUrl}/CostSnapshot/Download/{id}?format=xlsx";
        await using var clientContext = await fixture.Browser.NewContextAsync();
        var clientPage = await fixture.LoginAsync(clientContext, RoleNames.ClientRepresentative);
        var unpublishedList = await clientContext.APIRequest.GetAsync($"{fixture.BaseUrl}/CostSnapshot");
        Assert.DoesNotContain("9999", await unpublishedList.TextAsync());
        Assert.DoesNotContain(marker, await unpublishedList.TextAsync());
        Assert.Equal(404, (await clientContext.APIRequest.GetAsync(detail)).Status);
        Assert.Equal(404, (await clientContext.APIRequest.GetAsync(download)).Status);
        await using var directorContext = await fixture.Browser.NewContextAsync();
        var directorPage = await fixture.LoginAsync(directorContext, RoleNames.ProjectDirector);
        await directorPage.GotoAsync(detail);
        var hidden = await directorPage.Locator("main").InnerTextAsync();
        Assert.DoesNotContain(marker, hidden);
        Assert.DoesNotContain("123.00", hidden);
        Assert.Equal(0, await directorPage.Locator(".table-search-bar").CountAsync());
        var hiddenExport = await directorContext.APIRequest.GetAsync(download);
        Assert.Equal(200, hiddenExport.Status);
        using (var workbook = new XLWorkbook(new MemoryStream(await hiddenExport.BodyAsync())))
        {
            var cells = workbook.Worksheet("Chi phi").CellsUsed().Select(x => x.GetString()).ToArray();
            Assert.DoesNotContain(cells, cell => cell.Contains(marker) || cell.Contains("123") || cell.Contains("Ghi nhận"));
        }
        await directorPage.GotoAsync($"{fixture.BaseUrl}/CostSnapshot/Preview/{id}");
        var preview = await directorPage.Locator("main").InnerTextAsync();
        Assert.DoesNotContain(marker, preview);
        Assert.Contains("123", preview);
        Assert.Equal(0, await directorPage.Locator("main > .module-tabs").CountAsync());
        var publishModal = directorPage.Locator("#cost-snapshot-publish");
        Assert.False(await publishModal.IsVisibleAsync());
        Assert.Equal(1, await publishModal.Locator("input[name='__RequestVerificationToken']").CountAsync());
        await directorPage.GetByRole(AriaRole.Button, new() { Name = "Công bố cho khách hàng" }).ClickAsync();
        await publishModal.WaitForAsync(new() { State = WaitForSelectorState.Visible });
        Assert.True(await publishModal.GetByLabel("Lý do", new() { Exact = true }).IsVisibleAsync());
        await publishModal.GetByRole(AriaRole.Button, new() { Name = "Hủy" }).ClickAsync();
        await publishModal.WaitForAsync(new() { State = WaitForSelectorState.Hidden });
        await directorPage.GetByRole(AriaRole.Button, new() { Name = "Công bố cho khách hàng" }).ClickAsync();
        await publishModal.GetByRole(AriaRole.Button, new() { Name = "Lưu" }).ClickAsync();
        await directorPage.WaitForURLAsync(url => url.Contains($"/CostSnapshot/Preview/{id}", StringComparison.OrdinalIgnoreCase));
        await clientPage.GotoAsync($"{fixture.BaseUrl}/CostSnapshot?filterProjectId={fixture.ActiveId}");
        var clientRow = clientPage.Locator("table.cost-list-table tbody tr").First;
        Assert.Equal("Không khả dụng", (await clientRow.Locator("td[data-label='Ghi nhận trong kỳ']").InnerTextAsync()).Trim());
        Assert.Equal("Không khả dụng", (await clientRow.Locator("td[data-label='Xác nhận trong kỳ']").InnerTextAsync()).Trim());
        Assert.DoesNotContain(marker, await clientPage.Locator("main").InnerTextAsync());
        var published = await clientContext.APIRequest.GetAsync(detail);
        Assert.Equal(200, published.Status);
        var text = await published.TextAsync();
        Assert.Contains("123", text);
        Assert.DoesNotContain(marker, text);
        await clientPage.GotoAsync(detail);
        Assert.Equal(0, await clientPage.Locator("main > .module-tabs").CountAsync());
        var clientSummary = clientPage.Locator($"#snapshot-summary-panel [data-snapshot-project='{fixture.ActiveId}']");
        Assert.Equal(new[] { "Dự án", "Truy xuất lúc UTC", "Tiền tệ", "Chi phí xác nhận lũy kế đến hết kỳ", "Dự toán", "Chênh lệch" },
            await clientSummary.Locator("dt").AllInnerTextsAsync());
        Assert.Equal(123m.ToString("N2"), (await clientSummary.Locator("dd").Nth(3).InnerTextAsync()).Trim());
        Assert.DoesNotContain("Ghi nhận trong kỳ", await clientSummary.InnerTextAsync());
        var response = await clientContext.APIRequest.GetAsync(download);
        Assert.Equal(200, response.Status);
        using (var workbook = new XLWorkbook(new MemoryStream(await response.BodyAsync())))
        {
            var sheet = workbook.Worksheet("Chi phi");
            Assert.Equal(123m, sheet.Cell(6, 2).GetValue<decimal>());
            Assert.DoesNotContain(sheet.CellsUsed(), cell => cell.GetString().Contains(marker) || cell.GetString().Contains("Ghi nhận"));
        }
        var pdf = await clientContext.APIRequest.GetAsync($"{fixture.BaseUrl}/CostSnapshot/Download/{id}?format=pdf");
        Assert.Equal(200, pdf.Status);
        Assert.Equal("%PDF-", System.Text.Encoding.ASCII.GetString(await pdf.BodyAsync(), 0, 5));
        await using (var db = fixture.OpenDb())
        {
            var client = await db.Users.SingleAsync(x => x.Email == fixture.Emails[RoleNames.ClientRepresentative]);
            client.OrganizationName = "Outside client";
            await db.SaveChangesAsync();
        }
        Assert.Equal(404, (await clientContext.APIRequest.GetAsync(download)).Status);
    }

    [Fact]
    public async Task MultiProjectSnapshotTabsKeepEachProjectsFiltersAndDeepLinks()
    {
        await using (var db = fixture.OpenDb())
        {
            var manager = await db.Users.SingleAsync(user => user.Email == fixture.Emails[RoleNames.ProjectManager]);
            db.ProjectMembers.Add(new ProjectMember { ProjectId = fixture.OutsideId, UserId = manager.Id, IsActive = true });
            await db.SaveChangesAsync();
        }
        try
        {
            await using var context = await fixture.Browser.NewContextAsync();
            var page = await fixture.LoginAsync(context, RoleNames.ProjectManager);
            await page.GotoAsync(fixture.BaseUrl + "/CostSnapshot");
            await page.GetByRole(AriaRole.Button, new() { Name = "Chốt báo cáo kỳ" }).ClickAsync();
            await page.Locator("#ProjectIds").ClickAsync();
            await page.Locator($"input[name=ProjectIds][value='{fixture.ActiveId}']").CheckAsync();
            await page.Locator($"input[name=ProjectIds][value='{fixture.OutsideId}']").CheckAsync();
            Assert.Contains("2 dự án", await page.Locator("#ProjectIds").InnerTextAsync());
            await page.Locator("#ProjectIds").ClickAsync();
            await page.Locator("#StartDate").FillAsync("2036-10-01");
            await page.Locator("#EndDate").FillAsync("2036-10-03");
            await page.GetByRole(AriaRole.Button, new() { Name = "Chốt báo cáo chi phí" }).ClickAsync();
            var summary = await page.Locator("#snapshot-summary-panel").InnerTextAsync();
            Assert.Contains("UI-ACTIVE", summary);
            Assert.Contains("UI-OUTSIDE", summary);
            Assert.Equal(2, await page.Locator("#snapshot-summary-panel [data-snapshot-project]").CountAsync());
            Assert.Contains("UI-ACTIVE", await page.Locator($"[data-snapshot-project='{fixture.ActiveId}']").InnerTextAsync());
            Assert.Contains("UI-OUTSIDE", await page.Locator($"[data-snapshot-project='{fixture.OutsideId}']").InnerTextAsync());
            await page.GetByRole(AriaRole.Tab, new() { Name = "Danh mục chi phí" }).ClickAsync();
            var panel = page.Locator("#snapshot-categories-panel");
            Assert.Equal(2, await panel.Locator(".quality-search-controls").CountAsync());
            Assert.Contains("UI-ACTIVE", await panel.InnerTextAsync());
            Assert.Contains("UI-OUTSIDE", await panel.InnerTextAsync());
            var search = panel.Locator(".quality-search-controls").Last;
            await search.Locator("input[type=search]").FillAsync("unmatched");
            await search.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
            await page.WaitForURLAsync(url => url.EndsWith($"#project{fixture.OutsideId}-categories", StringComparison.Ordinal));
            await panel.WaitForAsync(new() { State = WaitForSelectorState.Visible });
            await page.ReloadAsync();
            await panel.WaitForAsync(new() { State = WaitForSelectorState.Visible });
            Assert.Equal("unmatched", await panel.Locator(".quality-search-controls").Last.Locator("input[type=search]").InputValueAsync());
            Assert.Equal("", await panel.Locator(".quality-search-controls").First.Locator("input[type=search]").InputValueAsync());
        }
        finally
        {
            await using var db = fixture.OpenDb();
            var manager = await db.Users.SingleAsync(user => user.Email == fixture.Emails[RoleNames.ProjectManager]);
            var membership = await db.ProjectMembers.SingleAsync(member => member.ProjectId == fixture.OutsideId && member.UserId == manager.Id);
            db.ProjectMembers.Remove(membership);
            await db.SaveChangesAsync();
        }
    }
}

public sealed class Task12CostSnapshotRoleUiTests(WbsUiFixture fixture) : IClassFixture<WbsUiFixture>
{
    [Fact]
    public async Task CreateButtonIsOnlyRenderedForRolesAllowedToGenerateSnapshots()
    {
        foreach (var role in RoleNames.All)
        {
            await using var context = await fixture.Browser.NewContextAsync();
            await fixture.LoginAsync(context, role);
            var response = await context.APIRequest.GetAsync(fixture.BaseUrl + "/CostSnapshot", new() { MaxRedirects = 0 });
            var canCreate = role is RoleNames.Admin or RoleNames.ProjectDirector or RoleNames.ProjectManager;
            if (canCreate) Assert.Equal(200, response.Status);
            if (response.Status == 200)
                Assert.Equal(canCreate, (await response.TextAsync()).Contains("data-bs-target=\"#cost-snapshot-create\"", StringComparison.Ordinal));
            else
                Assert.Equal(302, response.Status);
        }
    }
}
