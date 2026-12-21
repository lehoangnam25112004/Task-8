using ConstructionProjectManagement.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using Task = System.Threading.Tasks.Task;

namespace WbsUi.Tests;

public sealed class Task12CostUiTests(WbsUiFixture fixture) : IClassFixture<WbsUiFixture>
{
    internal static async Task AssertMobileSearch(IPage page, string selector)
    {
        await page.SetViewportSizeAsync(320, 900);
        Assert.True(await page.Locator(selector).EvaluateAsync<bool>(@"row => {
            const input = row.querySelector('input'), buttons = [...row.querySelectorAll('button, a')];
            const a = buttons[0].getBoundingClientRect(), b = buttons[1].getBoundingClientRect();
            return buttons.length === 2 && Math.abs(a.top - b.top) < 2 &&
                Math.abs(input.getBoundingClientRect().top - a.top) < 2 &&
                b.left - a.right >= 0 && b.left - a.right < 12 && row.scrollWidth <= row.clientWidth;
        }"));
        var overflow = await page.EvaluateAsync<string>(@"() => {
            const width = document.documentElement.clientWidth;
            return document.documentElement.scrollWidth <= width ? '' : JSON.stringify({
                width, scroll: document.documentElement.scrollWidth,
                offenders: [...document.querySelectorAll('body *')].filter(el =>
                    el.getBoundingClientRect().right + window.scrollX > width + 1)
                    .slice(0, 12).map(el => [el.tagName, el.className, Math.round(el.getBoundingClientRect().right + window.scrollX)])
            });
        }");
        Assert.True(string.IsNullOrEmpty(overflow), overflow);
    }

    [Fact]
    public async Task CostListFiltersOnlyOnSearchAndKeepsStateAcrossPages()
    {
        var marker = "FILTER-" + Guid.NewGuid().ToString("N");
        await using (var db = fixture.OpenDb())
        {
            var manager = await db.Users.SingleAsync(x => x.Email == fixture.Emails[RoleNames.ProjectManager]);
            for (var index = 0; index < 23; index++)
                db.ProjectExpenses.Add(new ProjectExpense
                {
                    ProjectId = fixture.ActiveId, ExpenseCode = $"{marker}-{index}", Category = "Other",
                    CategoryType = ExpenseCategory.Other, Discipline = ExpenseDiscipline.Site,
                    Description = marker, Amount = 10, RecordedById = manager.Id,
                    Status = index == 22 ? null : ExpenseStatus.Draft
                });
            await db.SaveChangesAsync();
        }
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, RoleNames.ProjectManager);
        await page.GotoAsync($"{fixture.BaseUrl}/Cost");
        var oldUrl = page.Url;
        await page.Locator("select[name=projectId]").SelectOptionAsync(fixture.ActiveId.ToString());
        await page.Locator("select[name=status]").SelectOptionAsync("Draft");
        await page.Locator("select[name=category]").SelectOptionAsync("Other");
        Assert.Equal(oldUrl, page.Url);
        await page.Locator("input[type=search]").FillAsync(marker);
        await page.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("status=Draft", StringComparison.Ordinal));
        Assert.Equal(20, await page.Locator("table.cost-list-table tbody tr").CountAsync());
        Assert.Contains("22 mục", await page.Locator(".table-pagination").InnerTextAsync());
        await AssertMobileSearch(page, ".quality-search-controls");
        await page.Locator(".table-pagination").GetByRole(AriaRole.Link, new() { Name = "2", Exact = true }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("page=2", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(2, await page.Locator("table.cost-list-table tbody tr").CountAsync());
        await page.Locator("table.cost-list-table tbody tr").First.GetByRole(AriaRole.Link, new() { Name = "Chi tiết" }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Quay lại", Exact = true }).ClickAsync();
        Assert.Contains("category=Other", page.Url);
        Assert.Contains("page=2", page.Url);
        await page.GetByRole(AriaRole.Link, new() { Name = "Xóa lọc" }).ClickAsync();
        Assert.DoesNotContain("status=", page.Url);
        Assert.DoesNotContain("projectId=", page.Url);
        Assert.DoesNotContain("category=", page.Url);
        Assert.DoesNotContain("keyword=", page.Url);
    }

    internal static async Task AssertListAction(IPage page, string label)
    {
        var table = page.Locator("table.cost-list-table");
        Assert.Equal("Thao tác", (await table.Locator("thead th").Last.InnerTextAsync()).Trim());
        var action = table.Locator("tbody tr").First.Locator("td").Last.GetByRole(AriaRole.Link, new() { Name = label, Exact = true });
        Assert.True(await action.EvaluateAsync<bool>(@"link => {
            const style = getComputedStyle(link), rect = link.getBoundingClientRect();
            const range = document.createRange();
            range.selectNodeContents(link);
            return link.classList.contains('btn-primary') && link.classList.contains('btn-sm') &&
                link.classList.contains('w-auto') && style.color === 'rgb(255, 255, 255)' &&
                style.backgroundColor !== 'rgba(0, 0, 0, 0)' &&
                Math.abs(rect.width - range.getBoundingClientRect().width - parseFloat(style.paddingLeft) -
                    parseFloat(style.paddingRight) - parseFloat(style.borderLeftWidth) - parseFloat(style.borderRightWidth)) < 2;
        }"));
        Assert.True(await table.EvaluateAsync<bool>(@"table => {
            const cells = [...table.querySelectorAll('thead th, tbody tr:first-child td')];
            const expected = parseFloat(getComputedStyle(document.documentElement).fontSize);
            return cells.length > 0 && cells.every(cell => {
                const style = getComputedStyle(cell);
                return Math.abs(parseFloat(style.paddingTop) - expected) < .1 &&
                    Math.abs(parseFloat(style.paddingBottom) - expected) < .1;
            });
        }"));
    }

    [Fact]
    public async Task EightRolesAndDirectUrlRespectCostPermissionsAndScope()
    {
        int expenseId;
        await using (var db = fixture.OpenDb())
        {
            var manager = await db.Users.SingleAsync(x => x.Email == fixture.Emails[RoleNames.ProjectManager]);
            var expense = new ProjectExpense
            {
                ProjectId = fixture.ActiveId, Category = "Other", CategoryType = ExpenseCategory.Other,
                Discipline = ExpenseDiscipline.Site, Description = "Scope UI", Amount = 12345m,
                RecordedById = manager.Id, Status = ExpenseStatus.Draft, ExpenseCode = "T12-UI-SCOPE"
            };
            db.ProjectExpenses.Add(expense);
            await db.SaveChangesAsync();
            expenseId = expense.Id;
        }
        foreach (var role in RoleNames.All)
        {
            await using var context = await fixture.Browser.NewContextAsync();
            var page = await fixture.LoginAsync(context, role);
            var canAccess = role is not (RoleNames.Worker or RoleNames.ClientRepresentative);
            var response = await context.APIRequest.GetAsync($"{fixture.BaseUrl}/Cost", new() { MaxRedirects = 0 });
            Assert.Equal(canAccess ? 200 : 302, response.Status);
            if (!canAccess) Assert.Contains("/Account/AccessDenied", response.Headers["location"], StringComparison.OrdinalIgnoreCase);
            var detailsResponse = await context.APIRequest.GetAsync($"{fixture.BaseUrl}/Cost/Details/{expenseId}", new() { MaxRedirects = 0 });
            var canSee = role is RoleNames.Admin or RoleNames.ProjectDirector or RoleNames.ProjectManager or RoleNames.SiteManager;
            Assert.Equal(canSee ? 200 : 404, detailsResponse.Status);
            if (canAccess)
            {
                await page.GotoAsync($"{fixture.BaseUrl}/Cost?keyword=T12-UI-SCOPE");
                var heading = page.GetByRole(AriaRole.Heading, new() { Name = "Chi phí dự án", Exact = true });
                var create = heading.Locator("..").GetByRole(AriaRole.Link, new() { Name = "Lập chi phí", Exact = true });
                Assert.Equal(1, await create.CountAsync());
                Assert.True(await heading.EvaluateAsync<bool>(@"heading => {
                    const button = heading.parentElement.querySelector('a');
                    const h = heading.getBoundingClientRect(), b = button.getBoundingClientRect();
                    const parent = heading.parentElement.getBoundingClientRect(), style = getComputedStyle(button);
                    const text = document.createRange(); text.selectNodeContents(button);
                    return Math.abs((h.top + h.bottom) / 2 - (b.top + b.bottom) / 2) < 2 &&
                        Math.abs(b.right - parent.right) < 2 && style.color === 'rgb(255, 255, 255)' &&
                        style.backgroundColor !== 'rgba(0, 0, 0, 0)' && button.classList.contains('w-auto') &&
                        Math.abs(b.width - text.getBoundingClientRect().width - parseFloat(style.paddingLeft) -
                            parseFloat(style.paddingRight) - parseFloat(style.borderLeftWidth) - parseFloat(style.borderRightWidth)) < 2;
                }"));
                if (canSee)
                {
                    await AssertListAction(page, "Chi tiết");
                    var link = page.Locator("table.cost-list-table tbody tr").First.GetByRole(AriaRole.Link, new() { Name = "Chi tiết" });
                    Assert.Contains("keyword%3DT12-UI-SCOPE", await link.GetAttributeAsync("href"), StringComparison.OrdinalIgnoreCase);
                }
            }
            if (role == RoleNames.SiteManager)
            {
                await page.GotoAsync($"{fixture.BaseUrl}/Cost/Details/{expenseId}");
                Assert.DoesNotContain("12,345", await page.Locator("main").InnerTextAsync());
            }
            if (canSee)
            {
                await page.GotoAsync($"{fixture.BaseUrl}/Cost/Details/{expenseId}");
                Assert.Equal(role == RoleNames.ProjectManager ? 1 : 0,
                    await page.GetByRole(AriaRole.Link, new() { Name = "Sửa", Exact = true }).CountAsync());
                Assert.Equal(role == RoleNames.ProjectManager ? 1 : 0,
                    await page.GetByRole(AriaRole.Button, new() { Name = "Delete", Exact = true }).CountAsync());
            }
        }
    }

    [Fact]
    public async Task ConfirmedCost_HeaderCorrectionAndInformationRespectPermissions()
    {
        int id;
        var description = "Chi phí " + new string('x', 240);
        await using (var db = fixture.OpenDb())
        {
            var user = await db.Users.SingleAsync(x => x.Email == fixture.Emails[RoleNames.ProjectManager]);
            var expense = new ProjectExpense
            {
                ProjectId = fixture.ActiveId, ExpenseCode = "T12-CONFIRMED-" + Guid.NewGuid().ToString("N")[..8],
                Category = "Other", CategoryType = ExpenseCategory.Other, Discipline = ExpenseDiscipline.Site,
                Description = description, Amount = 125000m, CurrencyCode = "VND",
                ExpenseDate = new DateTime(2026, 3, 10), RecordedById = user.Id, Status = ExpenseStatus.Confirmed
            };
            db.ProjectExpenses.Add(expense);
            await db.SaveChangesAsync();
            id = expense.Id;
        }
        foreach (var role in RoleNames.All)
        {
            await using var context = await fixture.Browser.NewContextAsync();
            var page = await fixture.LoginAsync(context, role);
            var url = $"{fixture.BaseUrl}/Cost/Details/{id}?returnUrl=%2FCost%3Fkeyword%3Dtest";
            var canSee = role is RoleNames.Admin or RoleNames.ProjectManager or RoleNames.ProjectDirector or RoleNames.SiteManager;
            var response = await context.APIRequest.GetAsync(url, new() { MaxRedirects = 0 });
            Assert.Equal(canSee ? 200 : 404, response.Status);
            if (!canSee) continue;
            await page.GotoAsync(url);
            Assert.Equal(0, await page.Locator("main .module-tabs").CountAsync());
            Assert.Equal(1, await page.Locator("#cost-detail-info.card .card-body dl.row").CountAsync());
            Assert.Contains(description, await page.Locator("#cost-detail-info").InnerTextAsync());
            var canCorrect = role is RoleNames.Admin or RoleNames.ProjectManager;
            var canSeeAmount = role != RoleNames.SiteManager;
            var correction = page.GetByRole(AriaRole.Link, new() { Name = "Lập điều chỉnh", Exact = true });
            Assert.Equal(canCorrect ? 1 : 0, await correction.CountAsync());
            var amount = page.Locator("#cost-detail-info dt").Filter(new() { HasText = "Số tiền" });
            Assert.Equal(canSeeAmount ? 1 : 0, await amount.CountAsync());
            if (canSeeAmount) Assert.Contains("125.000,00 VND", await page.Locator("#cost-detail-info").InnerTextAsync());
            if (canCorrect)
            {
                Assert.Equal(0, await page.Locator("#cost-detail [data-cost-correction]").CountAsync());
                Assert.True(await correction.EvaluateAsync<bool>(@"link => {
                    const back = link.nextElementSibling, a = link.getBoundingClientRect(), b = back.getBoundingClientRect();
                    const style = getComputedStyle(link);
                    return back.textContent.trim() === 'Quay lại' && Math.abs(a.top - b.top) < 2 &&
                        b.left - a.right >= 7 && b.left - a.right <= 9 && link.classList.contains('btn-success') &&
                        link.classList.contains('text-nowrap') && link.classList.contains('w-auto') &&
                        style.color === 'rgb(255, 255, 255)';
                }"));
                Assert.Contains("/Cost/Correction/" + id, await correction.GetAttributeAsync("href"));
                await page.GetByRole(AriaRole.Tab, new() { Name = "Lịch sử" }).ClickAsync();
                Assert.False(await correction.IsVisibleAsync());
                await page.ReloadAsync();
                Assert.False(await correction.IsVisibleAsync());
                await page.GetByRole(AriaRole.Tab, new() { Name = "Chi tiết & Xử lý" }).ClickAsync();
                Assert.True(await correction.IsVisibleAsync());
                Assert.Contains("%23cost-detail", await correction.GetAttributeAsync("href"), StringComparison.OrdinalIgnoreCase);
                await correction.ClickAsync();
                Assert.Contains("/Cost/Correction/" + id, page.Url);
                Assert.Equal(1, await page.Locator("main .module-tabs").CountAsync());
                await page.GetByRole(AriaRole.Link, new() { Name = "Hủy", Exact = true }).ClickAsync();
                await page.WaitForURLAsync(url => url.Contains($"/Cost/Details/{id}", StringComparison.Ordinal) &&
                    url.EndsWith("#cost-detail", StringComparison.Ordinal));
                await page.SetViewportSizeAsync(320, 900);
                Assert.True(await page.EvaluateAsync<bool>("document.documentElement.scrollWidth <= document.documentElement.clientWidth"));
            }
        }
    }

    [Fact]
    public async Task DetailActionsHistoryAndCancellationRemainUsable()
    {
        int id;
        await using (var db = fixture.OpenDb())
        {
            var user = await db.Users.SingleAsync(x => x.Email == fixture.Emails[RoleNames.ProjectManager]);
            var expense = new ProjectExpense
            {
                ProjectId = fixture.ActiveId, ExpenseCode = "T12-DETAIL-UI", Category = "Other",
                CategoryType = ExpenseCategory.Other, Discipline = ExpenseDiscipline.Site,
                Description = "Thông tin chi phí", Amount = 123m, CurrencyCode = "VND",
                RecordedById = user.Id, Status = ExpenseStatus.Draft
            };
            for (var index = 0; index < 23; index++)
                expense.History.Add(new ExpenseHistory
                {
                    ActionType = "Created", ActorId = user.Id, ActorNameSnapshot = "Người kiểm tra",
                    Reason = "HISTORY-MATCH", CreatedAt = DateTime.UtcNow.AddMinutes(index)
                });
            expense.History.Add(new ExpenseHistory
            {
                ActionType = "Updated", ActorId = user.Id, ActorNameSnapshot = "Người kiểm tra",
                Reason = "OTHER-HISTORY", CreatedAt = DateTime.UtcNow.AddMinutes(24)
            });
            db.ProjectExpenses.Add(expense);
            await db.SaveChangesAsync();
            id = expense.Id;
        }
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, RoleNames.ProjectManager);
        await page.GotoAsync($"{fixture.BaseUrl}/Cost/Details/{id}?returnUrl=%2FCost%3Fkeyword%3Dtest%26page%3D2");
        var heading = page.Locator("h1");
        Assert.True(await heading.EvaluateAsync<bool>(@"heading => {
            const box = heading.parentElement, edit = [...box.querySelectorAll('a')].find(a => a.textContent.trim() === 'Sửa');
            const back = [...box.querySelectorAll('a')].find(a => a.textContent.trim() === 'Quay lại');
            const h = heading.getBoundingClientRect(), a = edit.getBoundingClientRect(), b = back.getBoundingClientRect();
            const valid = el => {
                const s = getComputedStyle(el), r = el.getBoundingClientRect(), text = document.createRange();
                text.selectNodeContents(el);
                return el.classList.contains('w-auto') && s.color === 'rgb(255, 255, 255)' &&
                    s.backgroundColor !== 'rgba(0, 0, 0, 0)' &&
                    Math.abs(r.width - text.getBoundingClientRect().width - parseFloat(s.paddingLeft) - parseFloat(s.paddingRight) -
                        parseFloat(s.borderLeftWidth) - parseFloat(s.borderRightWidth)) < 2;
            };
            return valid(edit) && valid(back) && Math.abs(h.top + h.height / 2 - a.top - a.height / 2) < 2 &&
                Math.abs(a.top - b.top) < 2 && b.left - a.right >= 0 && b.left - a.right < 12;
        }"));
        var labels = await page.Locator("#cost-detail-info dl > dt").AllInnerTextsAsync();
        Assert.Equal(new[] { "Mã chi phí", "Dự án", "Trạng thái", "Ngày phát sinh", "Danh mục", "Mô tả", "Số tiền" }, labels);
        Assert.Equal(7, await page.Locator("#cost-detail-info dl > dd").CountAsync());
        Assert.Equal(0, await page.Locator("main .module-tabs").CountAsync());
        var detailTab = page.GetByRole(AriaRole.Tab, new() { Name = "Chi tiết & Xử lý" });
        var historyTab = page.GetByRole(AriaRole.Tab, new() { Name = "Lịch sử" });
        Assert.True(await page.Locator("#cost-detail").IsVisibleAsync());
        Assert.False(await page.Locator("#expense-history").IsVisibleAsync());
        var forms = page.Locator(".cost-transition-form");
        Assert.Equal(2, await forms.CountAsync());
        for (var index = 0; index < 2; index++)
            Assert.True(await forms.Nth(index).EvaluateAsync<bool>(@"form => {
                const buttons = [...form.querySelectorAll(':scope > div > button')];
                const [action, cancel] = buttons, a = action.getBoundingClientRect(), b = cancel.getBoundingClientRect();
                return buttons.length === 2 && buttons.every(button => {
                    const s = getComputedStyle(button), r = button.getBoundingClientRect(), text = document.createRange();
                    text.selectNodeContents(button);
                    return button.classList.contains('w-auto') && s.color === 'rgb(255, 255, 255)' &&
                        s.backgroundColor !== 'rgba(0, 0, 0, 0)' &&
                        Math.abs(r.width - text.getBoundingClientRect().width - parseFloat(s.paddingLeft) - parseFloat(s.paddingRight) -
                            parseFloat(s.borderLeftWidth) - parseFloat(s.borderRightWidth)) < 2;
                }) && Math.abs(a.top - b.top) < 2 && b.left - a.right >= 0 && b.left - a.right < 12;
            }"));
        await historyTab.ClickAsync();
        Assert.EndsWith("#expense-history", page.Url);
        Assert.True(await page.Locator("#expense-history").IsVisibleAsync());
        Assert.False(await page.Locator("#cost-detail").IsVisibleAsync());
        await page.ReloadAsync();
        Assert.True(await page.Locator("#expense-history").IsVisibleAsync());
        await historyTab.PressAsync("ArrowLeft");
        Assert.True(await page.Locator("#cost-detail").IsVisibleAsync());
        await page.GoBackAsync();
        Assert.True(await page.Locator("#expense-history").IsVisibleAsync());
        Assert.True(await page.Locator(".cost-history-table").EvaluateAsync<bool>(@"table =>
            table.nextElementSibling.matches('.table-pagination') &&
            [...table.querySelectorAll('thead th, tbody tr:first-child td')].every(cell =>
                Math.abs(parseFloat(getComputedStyle(cell).paddingTop) - 16) < .1 &&
                Math.abs(parseFloat(getComputedStyle(cell).paddingBottom) - 16) < .1)"));
        await page.SetViewportSizeAsync(320, 900);
        var search = page.Locator(".quality-search-controls");
        var filter = page.Locator("select[name=historyAction]");
        var beforeFilter = page.Url;
        await filter.SelectOptionAsync("Created");
        Assert.Equal(beforeFilter, page.Url);
        Assert.Equal(20, await page.Locator(".cost-history-table tbody tr").CountAsync());
        await search.Locator("input[type=search]").FillAsync("HISTORY-MATCH");
        await search.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("historyKeyword=HISTORY-MATCH", StringComparison.Ordinal));
        Assert.EndsWith("#expense-history", page.Url);
        Assert.Contains("historyAction=Created", page.Url);
        Assert.Equal("Created", await filter.InputValueAsync());
        Assert.True(await page.Locator(".cost-history-table tbody tr").EvaluateAllAsync<bool>(
            "rows => rows.every(row => row.firstElementChild.textContent.trim() === 'Created')"));
        Assert.True(await search.EvaluateAsync<bool>(@"row => {
            const input = row.querySelector('input'), buttons = [...row.querySelectorAll('button, a')];
            const a = buttons[0].getBoundingClientRect(), b = buttons[1].getBoundingClientRect();
            return buttons.length === 2 && Math.abs(a.top - b.top) < 2 && Math.abs(input.getBoundingClientRect().top - a.top) < 2 &&
                b.left - a.right >= 0 && b.left - a.right < 12 && row.scrollWidth <= row.clientWidth;
        }"));
        var overflow = await page.EvaluateAsync<string>(@"() => {
            const width = document.documentElement.clientWidth;
            return document.documentElement.scrollWidth <= width ? '' : JSON.stringify({
                width, scroll: document.documentElement.scrollWidth, scrollX: window.scrollX,
                offenders: [...document.querySelectorAll('body *')]
                    .filter(el => el.getBoundingClientRect().right + window.scrollX > width + 1)
                    .slice(0, 15).map(el => [el.tagName, el.className, Math.round(el.getBoundingClientRect().right + window.scrollX)])
            });
        }");
        Assert.True(string.IsNullOrEmpty(overflow), overflow);
        await page.Locator(".table-pagination").GetByRole(AriaRole.Link, new() { Name = "2", Exact = true }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("historyPage=2", StringComparison.OrdinalIgnoreCase));
        await page.GetByRole(AriaRole.Link, new() { Name = "Sửa", Exact = true }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Hủy", Exact = true }).ClickAsync();
        Assert.Contains("historyKeyword=HISTORY-MATCH", page.Url);
        Assert.Contains("historyPage=2", page.Url, StringComparison.OrdinalIgnoreCase);
        Assert.EndsWith("#expense-history", page.Url);
        await page.Locator("#expense-history").WaitForAsync(new() { State = WaitForSelectorState.Visible });
        await page.GetByRole(AriaRole.Link, new() { Name = "Sửa", Exact = true }).ClickAsync();
        await page.Locator("input[name=Description]").FillAsync("Thông tin đã sửa");
        await page.GetByRole(AriaRole.Button, new() { Name = "Lưu nháp" }).ClickAsync();
        await page.Locator("#expense-history").WaitForAsync(new() { State = WaitForSelectorState.Visible });
        Assert.EndsWith("#expense-history", page.Url);
        Assert.Contains("historyAction=Created", page.Url);
        Assert.Contains("historyPage=2", page.Url, StringComparison.OrdinalIgnoreCase);
        await detailTab.ClickAsync();
        var submit = page.Locator("form:has(input[name=operation][value=Submit])");
        await submit.Locator("input[name=Reason]").FillAsync("Không lưu");
        await submit.GetByRole(AriaRole.Button, new() { Name = "Hủy" }).ClickAsync();
        Assert.Equal("", await submit.Locator("input[name=Reason]").InputValueAsync());
        var token = await submit.Locator("input[name=__RequestVerificationToken]").GetAttributeAsync("value");
        foreach (var target in new[] { "https://example.com", "/Cost/Details/999999" })
        {
            var invalid = context.APIRequest.CreateFormData();
            invalid.Append("__RequestVerificationToken", token!);
            invalid.Append("operation", "Submit");
            invalid.Append("RowVersion", "invalid");
            var response = await context.APIRequest.PostAsync(
                $"{fixture.BaseUrl}/Cost/Transition/{id}?returnUrl={Uri.EscapeDataString(target)}",
                new() { Form = invalid, MaxRedirects = 0 });
            Assert.Equal(302, response.Status);
            Assert.Equal($"/Cost/Details/{id}", response.Headers["location"]);
        }
        var delete = page.Locator("form:has(input[name=operation][value=Delete])");
        await delete.GetByRole(AriaRole.Button, new() { Name = "Delete", Exact = true }).ClickAsync();
        var modal = page.Locator("#cost-delete-confirm");
        await modal.WaitForAsync(new() { State = WaitForSelectorState.Visible });
        await modal.GetByRole(AriaRole.Button, new() { Name = "Hủy" }).ClickAsync();
        await modal.WaitForAsync(new() { State = WaitForSelectorState.Hidden });
        await using (var db = fixture.OpenDb())
            Assert.False((await db.ProjectExpenses.SingleAsync(x => x.Id == id)).IsDeleted);
        await submit.GetByRole(AriaRole.Button, new() { Name = "Submit", Exact = true }).ClickAsync();
        await page.Locator(".alert-success").WaitForAsync();
        Assert.Contains("historyKeyword=HISTORY-MATCH", page.Url);
        Assert.Contains("historyPage=2", page.Url, StringComparison.OrdinalIgnoreCase);
        Assert.EndsWith("#cost-detail", page.Url);
        Assert.True(await page.Locator("#cost-detail").IsVisibleAsync());
        await historyTab.ClickAsync();
        Assert.Equal("2", await page.Locator(".table-pagination [aria-current=page]").InnerTextAsync());
        await search.GetByRole(AriaRole.Link, new() { Name = "Xóa lọc" }).ClickAsync();
        Assert.DoesNotContain("historyAction=", page.Url);
        Assert.DoesNotContain("historyKeyword=", page.Url);
        Assert.DoesNotContain("historyPage=", page.Url);
        Assert.Contains("returnUrl=", page.Url);
        Assert.EndsWith("#expense-history", page.Url);
    }

    [Fact]
    public async Task DeleteRequiresConfirmationAndReturnsToFilteredList()
    {
        int id;
        await using (var db = fixture.OpenDb())
        {
            var user = await db.Users.SingleAsync(x => x.Email == fixture.Emails[RoleNames.ProjectManager]);
            var expense = new ProjectExpense { ProjectId = fixture.ActiveId, Category = "Other",
                CategoryType = ExpenseCategory.Other, Discipline = ExpenseDiscipline.Site, Description = "Delete UI",
                Amount = 10m, CurrencyCode = "VND", RecordedById = user.Id, Status = ExpenseStatus.Draft };
            db.ProjectExpenses.Add(expense);
            await db.SaveChangesAsync();
            id = expense.Id;
        }
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, RoleNames.ProjectManager);
        await page.GotoAsync($"{fixture.BaseUrl}/Cost/Details/{id}?returnUrl=%2FCost%3Fkeyword%3DDelete%26page%3D2");
        await page.GetByRole(AriaRole.Button, new() { Name = "Delete", Exact = true }).ClickAsync();
        var modal = page.Locator("#cost-delete-confirm");
        await modal.GetByRole(AriaRole.Button, new() { Name = "Xác nhận xóa" }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("/Cost?keyword=Delete", StringComparison.Ordinal));
        Assert.Contains("page=2", page.Url);
        await using var dbVerify = fixture.OpenDb();
        Assert.True((await dbVerify.ProjectExpenses.SingleAsync(x => x.Id == id)).IsDeleted);
    }

    [Fact]
    public async Task LegacyCodesProjectNamesAndCancelKeepCostListState()
    {
        var rawCode = $"CP-{fixture.ActiveId}-{Guid.NewGuid():N}";
        int id;
        string projectName;
        await using (var db = fixture.OpenDb())
        {
            var manager = await db.Users.SingleAsync(x => x.Email == fixture.Emails[RoleNames.ProjectManager]);
            projectName = (await db.Projects.SingleAsync(x => x.Id == fixture.ActiveId)).Name;
            var expense = new ProjectExpense
            {
                ProjectId = fixture.ActiveId, ExpenseCode = rawCode, RecordedById = manager.Id,
                Category = "Other", CategoryType = ExpenseCategory.Other, Discipline = ExpenseDiscipline.Site,
                Description = "Legacy code test", Amount = 12m, Status = ExpenseStatus.Draft
            };
            db.ProjectExpenses.Add(expense);
            await db.SaveChangesAsync();
            id = expense.Id;
        }
        var displayCode = $"CP-CU-{id:D6}";
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, RoleNames.ProjectManager);
        await page.GotoAsync($"{fixture.BaseUrl}/Cost?keyword={rawCode}&page=2");
        var row = page.Locator("table.cost-list-table tbody tr").First;
        Assert.Equal(displayCode, (await row.Locator("td").First.InnerTextAsync()).Trim());
        Assert.Contains(projectName, await row.Locator("td").Nth(1).InnerTextAsync());
        await row.GetByRole(AriaRole.Link, new() { Name = "Chi tiết" }).ClickAsync();
        Assert.Contains(displayCode, await page.Locator("h1").InnerTextAsync());
        Assert.Contains(projectName, await page.Locator("main").InnerTextAsync());
        await page.GetByRole(AriaRole.Link, new() { Name = "Sửa", Exact = true }).ClickAsync();
        await page.Locator("#Description").FillAsync("Không lưu sửa");
        await page.GetByRole(AriaRole.Link, new() { Name = "Hủy", Exact = true }).ClickAsync();
        Assert.Contains("/Cost/Details/", page.Url);
        await page.GetByRole(AriaRole.Link, new() { Name = "Quay lại", Exact = true }).ClickAsync();
        Assert.Contains($"keyword={rawCode}", page.Url);
        Assert.Contains("page=2", page.Url);
        await page.Locator("h1").Locator("..").GetByRole(AriaRole.Link, new() { Name = "Lập chi phí" }).ClickAsync();
        var form = page.Locator("form[action*='/Cost/Save']");
        Assert.True(await form.EvaluateAsync<bool>(@"form => {
            const save = form.querySelector('button'), cancel = [...form.querySelectorAll('a')].find(link => link.textContent.trim() === 'Hủy');
            const valid = button => {
                const s = getComputedStyle(button), r = button.getBoundingClientRect(), text = document.createRange();
                text.selectNodeContents(button);
                return button.classList.contains('w-auto') && s.color === 'rgb(255, 255, 255)' &&
                    s.backgroundColor !== 'rgba(0, 0, 0, 0)' &&
                    Math.abs(r.width - text.getBoundingClientRect().width - parseFloat(s.paddingLeft) - parseFloat(s.paddingRight) -
                        parseFloat(s.borderLeftWidth) - parseFloat(s.borderRightWidth)) < 2;
            };
            const a = save.getBoundingClientRect(), b = cancel.getBoundingClientRect();
            return save.parentElement === cancel.parentElement && valid(save) && valid(cancel) &&
                Math.abs(a.top - b.top) < 2 && b.left - a.right >= 0 && b.left - a.right < 12;
        }"));
        await page.Locator("#Description").FillAsync("Không lưu tạo");
        await form.GetByRole(AriaRole.Button, new() { Name = "Lưu nháp" }).ClickAsync();
        await page.Locator(".validation-summary-errors").WaitForAsync();
        await form.GetByRole(AriaRole.Link, new() { Name = "Hủy" }).ClickAsync();
        Assert.Contains($"keyword={rawCode}", page.Url);
        Assert.Contains("page=2", page.Url);
        await page.GotoAsync($"{fixture.BaseUrl}/Cost?keyword={displayCode}");
        Assert.Contains(displayCode, await page.Locator("table.cost-list-table").InnerTextAsync());
        await page.GotoAsync($"{fixture.BaseUrl}/Cost?keyword={Uri.EscapeDataString(projectName)}");
        Assert.Contains(displayCode, await page.Locator("table.cost-list-table").InnerTextAsync());
        await page.GotoAsync($"{fixture.BaseUrl}/Cost/Create?returnUrl=https%3A%2F%2Fexample.com");
        Assert.Equal("/Cost", await page.GetByRole(AriaRole.Link, new() { Name = "Hủy", Exact = true }).GetAttributeAsync("href"));
        await using var verify = fixture.OpenDb();
        var saved = await verify.ProjectExpenses.SingleAsync(x => x.Id == id);
        Assert.Equal(rawCode, saved.ExpenseCode);
        Assert.Equal("Legacy code test", saved.Description);
        Assert.False(await verify.ProjectExpenses.AnyAsync(x => x.Description == "Không lưu tạo"));
    }

    [Fact]
    public async Task SiteManagerCreatesWriteOnlyDraftAndManagerConfirmsIndependently()
    {
        var title = $"T12-COST-{Guid.NewGuid():N}";
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, RoleNames.SiteManager);
        Assert.Equal(200, (await page.GotoAsync($"{fixture.BaseUrl}/Cost/Create"))!.Status);
        await page.Locator("#ProjectId").SelectOptionAsync(fixture.ActiveId.ToString());
        await page.Locator("#Discipline").SelectOptionAsync(((int)ExpenseDiscipline.Site).ToString());
        await page.Locator("#CategoryType").SelectOptionAsync(((int)ExpenseCategory.Other).ToString());
        await page.Locator("#Description").FillAsync(title);
        await page.Locator("#Amount").FillAsync("12345.67");
        await page.Locator("#CurrencyCode").FillAsync("VND");
        await page.GetByRole(AriaRole.Button, new() { Name = "Lưu nháp" }).ClickAsync();
        await page.WaitForURLAsync("**/Cost");
        int id;
        await using (var db = fixture.OpenDb())
        {
            var expense = await db.ProjectExpenses.SingleAsync(x => x.Description == title);
            Assert.Equal(12345.67m, expense.Amount);
            Assert.Equal(ExpenseStatus.Draft, expense.Status);
            id = expense.Id;
            Assert.Equal($"CP-{id:D6}", expense.ExpenseCode);
        }
        await page.GotoAsync($"{fixture.BaseUrl}/Cost/Edit/{id}");
        Assert.Equal(1, await page.Locator("main .module-tabs").CountAsync());
        Assert.Equal("", await page.Locator("#Amount").InputValueAsync());
        await page.GotoAsync($"{fixture.BaseUrl}/Cost/Details/{id}");
        Assert.DoesNotContain("12345", await page.Locator("main").InnerTextAsync());
        await page.GetByRole(AriaRole.Button, new() { Name = "Submit", Exact = true }).ClickAsync();
        await using (var db = fixture.OpenDb())
            Assert.Equal(ExpenseStatus.Submitted, (await db.ProjectExpenses.SingleAsync(x => x.Id == id)).Status);
        Assert.Equal(0, await page.GetByRole(AriaRole.Button, new() { Name = "Confirm", Exact = true }).CountAsync());
        await using var managerContext = await fixture.Browser.NewContextAsync();
        var manager = await fixture.LoginAsync(managerContext, RoleNames.ProjectManager);
        await manager.GotoAsync($"{fixture.BaseUrl}/Cost/Details/{id}");
        await manager.GetByRole(AriaRole.Button, new() { Name = "Confirm", Exact = true }).ClickAsync();
        await using var verify = fixture.OpenDb();
        Assert.Equal(ExpenseStatus.Confirmed, (await verify.ProjectExpenses.SingleAsync(x => x.Id == id)).Status);
        await manager.GotoAsync($"{fixture.BaseUrl}/Cost?keyword=CP-{id:D6}");
        Assert.Contains(title, await manager.Locator("table.cost-list-table").InnerTextAsync());
    }

    [Fact]
    public async Task NewCodeAvoidsExistingCustomCodeCollision()
    {
        await using (var db = fixture.OpenDb())
        {
            var manager = await db.Users.SingleAsync(x => x.Email == fixture.Emails[RoleNames.ProjectManager]);
            db.ProjectExpenses.Add(new ProjectExpense
            {
                Id = 2000000, ProjectId = fixture.ActiveId, ExpenseCode = "CP-2000001",
                Category = "Other", Description = "Existing custom code", RecordedById = manager.Id
            });
            await db.SaveChangesAsync();
        }
        var title = $"T12-COLLISION-{Guid.NewGuid():N}";
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, RoleNames.SiteManager);
        await page.GotoAsync($"{fixture.BaseUrl}/Cost/Create");
        await page.Locator("#ProjectId").SelectOptionAsync(fixture.ActiveId.ToString());
        await page.Locator("#Discipline").SelectOptionAsync(((int)ExpenseDiscipline.Site).ToString());
        await page.Locator("#CategoryType").SelectOptionAsync(((int)ExpenseCategory.Other).ToString());
        await page.Locator("#Description").FillAsync(title);
        await page.Locator("#Amount").FillAsync("50");
        await page.GetByRole(AriaRole.Button, new() { Name = "Lưu nháp" }).ClickAsync();
        await page.WaitForURLAsync("**/Cost");
        await using var verify = fixture.OpenDb();
        var expense = await verify.ProjectExpenses.SingleAsync(x => x.Description == title);
        Assert.Equal(2000001, expense.Id);
        Assert.Equal("CP-2000001-1", expense.ExpenseCode);
    }
}
