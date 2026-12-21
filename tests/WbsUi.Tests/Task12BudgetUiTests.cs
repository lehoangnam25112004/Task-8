using ConstructionProjectManagement.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using Task = System.Threading.Tasks.Task;

namespace WbsUi.Tests;

public sealed class Task12BudgetUiTests(WbsUiFixture fixture) : IClassFixture<WbsUiFixture>
{
    [Fact]
    public async Task BudgetDetail_HeaderKeepsActionsBesideLongTitleAndRespectsEditPermission()
    {
        int id, projectId;
        var projectName = "Dự án " + new string('x', 100);
        await using (var db = fixture.OpenDb())
        {
            var manager = await db.Users.SingleAsync(x => x.Email == fixture.Emails[RoleNames.ProjectManager]);
            var project = new Project
            {
                ProjectCode = "LONG-" + Guid.NewGuid().ToString("N")[..8], Name = projectName,
                ProjectManagerId = manager.Id, Status = ProjectStatus.InProgress,
                StartDate = DateTime.UtcNow, ExpectedEndDate = DateTime.UtcNow.AddYears(1)
            };
            var budget = new ProjectBudgetVersion
            {
                Project = project, VersionNo = 1, CreatedById = manager.Id, ChangeReason = "Kiểm thử tiêu đề dài",
                CurrencyCode = "VND", Status = BudgetVersionStatus.Draft, EffectiveDate = DateTime.UtcNow,
                CreatedAt = DateTime.UtcNow, TotalBudgetAmount = 100
            };
            db.ProjectBudgetVersions.Add(budget);
            await db.SaveChangesAsync();
            id = budget.Id;
            projectId = project.Id;
        }
        try
        {
            await VerifyHeaderAsync();
        }
        finally
        {
            await using var db = fixture.OpenDb();
            await db.ProjectBudgetVersions.Where(item => item.Id == id && item.ProjectId == projectId).ExecuteDeleteAsync();
            await db.ProjectManagerHistories.Where(item => item.ProjectId == projectId).ExecuteDeleteAsync();
            db.Projects.Remove(await db.Projects.SingleAsync(item => item.Id == projectId));
            await db.SaveChangesAsync();
        }

        async Task VerifyHeaderAsync()
        {
            foreach (var role in new[] { RoleNames.ProjectManager, RoleNames.Admin })
            {
                await using var context = await fixture.Browser.NewContextAsync();
                var page = await fixture.LoginAsync(context, role);
                await page.GotoAsync($"{fixture.BaseUrl}/Budget/Details/{id}?returnUrl=%2FBudget%3Fkeyword%3Dkeep");
                Assert.Equal(0, await page.Locator("main .module-tabs").CountAsync());
                var heading = page.Locator("main h1");
                Assert.Contains(projectName, await heading.InnerTextAsync());
                var edit = page.GetByRole(AriaRole.Link, new() { Name = "Sửa", Exact = true });
                Assert.Equal(role == RoleNames.ProjectManager ? 1 : 0, await edit.CountAsync());
                Assert.Equal(3, await page.Locator("[data-detail-tab]").CountAsync());
                foreach (var width in new[] { 320, 375, 768, 1280 })
                {
                    await page.SetViewportSizeAsync(width, 900);
                    var geometry = await heading.EvaluateAsync<string>(@"heading => {
                        const row = heading.parentElement, group = row.lastElementChild;
                        const h = heading.getBoundingClientRect(), r = row.getBoundingClientRect(), g = group.getBoundingClientRect();
                        const links = [...group.querySelectorAll('a')], rects = links.map(el => el.getBoundingClientRect());
                        const valid = links.every(el => {
                            const style = getComputedStyle(el);
                            return el.classList.contains('text-white') && el.classList.contains('text-nowrap') &&
                                el.classList.contains('w-auto') && !el.className.includes('btn-outline-') &&
                                style.color === 'rgb(255, 255, 255)' && style.backgroundColor !== 'rgba(0, 0, 0, 0)';
                        });
                        const gap = parseFloat(getComputedStyle(row).columnGap);
                        const ok = valid && Math.abs(h.top - g.top) < 2 && Math.abs(g.right - r.right) < 2 &&
                            Math.abs(g.left - h.right - gap) < 2 && rects.every(rect => Math.abs(rect.top - g.top) < 2) &&
                            (rects.length === 1 || Math.abs(rects[1].left - rects[0].right - 8) < 2) &&
                            document.documentElement.scrollWidth <= document.documentElement.clientWidth;
                        return ok ? '' : JSON.stringify({ h: h.toJSON(), g: g.toJSON(), r: r.toJSON(),
                            scroll: document.documentElement.scrollWidth, width: document.documentElement.clientWidth });
                    }");
                    Assert.True(string.IsNullOrEmpty(geometry), $"{role}, {width}: {geometry}");
                    if (width == 320)
                        Assert.True(await heading.EvaluateAsync<bool>("el => el.getBoundingClientRect().height > parseFloat(getComputedStyle(el).lineHeight) * 2"));
                }
                if (role == RoleNames.ProjectManager)
                {
                    await page.GetByRole(AriaRole.Tab, new() { Name = "Lịch sử" }).ClickAsync();
                    Assert.Contains("%23budget-history", await edit.GetAttributeAsync("href"), StringComparison.OrdinalIgnoreCase);
                    await page.ReloadAsync();
                    Assert.True(await page.Locator("#budget-history").IsVisibleAsync());
                }
            }
        }
    }

    [Fact]
    public async Task BudgetListFormsAndDetailTabsKeepFiltersAndAuditHistory()
    {
        int id, version;
        string projectCode, projectName;
        var marker = "AUDIT-" + Guid.NewGuid().ToString("N");
        await using (var db = fixture.OpenDb())
        {
            var manager = await db.Users.SingleAsync(x => x.Email == fixture.Emails[RoleNames.ProjectManager]);
            var project = await db.Projects.SingleAsync(x => x.Id == fixture.ActiveId);
            projectCode = project.ProjectCode;
            projectName = project.Name;
            version = (await db.ProjectBudgetVersions.Where(x => x.ProjectId == fixture.ActiveId)
                .Select(x => (int?)x.VersionNo).MaxAsync() ?? 0) + 1;
            var budget = new ProjectBudgetVersion
            {
                ProjectId = fixture.ActiveId, VersionNo = version, CreatedById = manager.Id,
                ChangeReason = marker, CurrencyCode = project.CurrencyCode, Status = BudgetVersionStatus.Draft,
                EffectiveDate = DateTime.UtcNow.AddDays(-1), CreatedAt = DateTime.UtcNow, TotalBudgetAmount = 100
            };
            budget.Allocations.Add(new ProjectBudgetAllocation
            {
                WorkItemId = fixture.ChildId, CategoryType = ExpenseCategory.Other, AllocatedAmount = 50, Notes = "allocation-note"
            });
            db.ProjectBudgetVersions.Add(budget);
            await db.SaveChangesAsync();
            id = budget.Id;
            for (var index = 0; index < 23; index++)
                db.Set<Task12AuditLog>().Add(new Task12AuditLog
                {
                    ProjectId = fixture.ActiveId, BudgetVersionId = id, Action = "BudgetUpdated",
                    ActorId = manager.Id, ActorNameSnapshot = "Người kiểm tra", Reason = marker,
                    CreatedAt = DateTime.UtcNow.AddSeconds(index)
                });
            db.Set<Task12AuditLog>().Add(new Task12AuditLog
            {
                ProjectId = fixture.ActiveId, BudgetVersionId = id, Action = "BudgetProposed",
                ActorId = manager.Id, ActorNameSnapshot = "Người kiểm tra", Reason = "other"
            });
            await db.SaveChangesAsync();
        }
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, RoleNames.ProjectManager);
        await page.GotoAsync($"{fixture.BaseUrl}/Budget");
        var heading = page.GetByRole(AriaRole.Heading, new() { Name = "Dự toán dự án", Exact = true });
        Assert.True(await heading.EvaluateAsync<bool>(@"heading => {
            const button = heading.parentElement.querySelector('a');
            const h = heading.getBoundingClientRect(), b = button.getBoundingClientRect(), p = heading.parentElement.getBoundingClientRect();
            const s = getComputedStyle(button);
            return Math.abs(h.top + h.height / 2 - b.top - b.height / 2) < 2 && Math.abs(b.right - p.right) < 2 &&
                button.classList.contains('w-auto') && s.color === 'rgb(255, 255, 255)' && s.backgroundColor !== 'rgba(0, 0, 0, 0)';
        }"));
        var before = page.Url;
        await page.Locator("select[name=projectId]").SelectOptionAsync(fixture.ActiveId.ToString());
        await page.Locator("select[name=status]").SelectOptionAsync("Draft");
        Assert.Equal(before, page.Url);
        await page.Locator("input[type=search]").FillAsync(version.ToString());
        await page.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("status=Draft", StringComparison.Ordinal));
        var row = page.Locator("table.cost-list-table tbody tr").Filter(new() { HasText = projectName })
            .Filter(new() { Has = page.Locator($"a[href*='/Budget/Details/{id}']") });
        Assert.Equal(1, await row.CountAsync());
        Assert.Contains(projectCode, await row.Locator("td").First.InnerTextAsync());
        await Task12CostUiTests.AssertListAction(page, "Chi tiết");
        await Task12CostUiTests.AssertMobileSearch(page, ".quality-search-controls");
        await page.GetByRole(AriaRole.Link, new() { Name = "Đề xuất dự toán" }).ClickAsync();
        var form = page.Locator("form[action*='/Budget/Save']");
        await page.Locator("#add-allocation").ClickAsync();
        Assert.True(await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth <= document.documentElement.clientWidth"));
        Assert.True(await form.Locator("button:has-text('Lưu nháp')").EvaluateAsync<bool>(@"button => {
            const cancel = button.nextElementSibling, a = button.getBoundingClientRect(), b = cancel.getBoundingClientRect();
            return Math.abs(a.top - b.top) < 2 && b.left - a.right < 12 && [button, cancel].every(el => {
                const s = getComputedStyle(el);
                return el.classList.contains('w-auto') && s.color === 'rgb(255, 255, 255)' && s.backgroundColor !== 'rgba(0, 0, 0, 0)';
            });
        }"));
        await form.GetByRole(AriaRole.Link, new() { Name = "Hủy" }).ClickAsync();
        Assert.Contains("status=Draft", page.Url);
        await page.SetViewportSizeAsync(1280, 900);
        await row.GetByRole(AriaRole.Link, new() { Name = "Chi tiết" }).ClickAsync();
        var detailTab = page.GetByRole(AriaRole.Tab, new() { Name = "Chi tiết & Xử lý" });
        var allocationTab = page.GetByRole(AriaRole.Tab, new() { Name = "Phân bổ WBS" });
        var historyTab = page.GetByRole(AriaRole.Tab, new() { Name = "Lịch sử" });
        Assert.True(await page.Locator("#budget-detail").IsVisibleAsync());
        Assert.False(await page.Locator("#budget-history").IsVisibleAsync());
        Assert.True(await page.Locator("h1").EvaluateAsync<bool>(@"heading => {
            const links = [...heading.parentElement.querySelectorAll('a')], a = links[0].getBoundingClientRect(), b = links[1].getBoundingClientRect();
            return links.map(x => x.textContent.trim()).join('|') === 'Sửa|Quay lại' &&
                Math.abs(a.top - b.top) < 2 && b.left - a.right >= 0 && b.left - a.right < 12 &&
                links.every(el => el.classList.contains('w-auto') && getComputedStyle(el).color === 'rgb(255, 255, 255)');
        }"));
        Assert.Equal(1, await page.Locator("#budget-detail-info.card .card-body > dl.row").CountAsync());
        var lines = await page.Locator("#budget-detail-info dd").AllInnerTextsAsync();
        Assert.Contains(lines, line => line.Contains(projectName, StringComparison.Ordinal));
        Assert.All(lines, line => Assert.DoesNotContain("·", line));
        await allocationTab.ClickAsync();
        Assert.EndsWith("#budget-allocations", page.Url);
        Assert.Contains("allocation-note", await page.Locator("#budget-allocations").InnerTextAsync());
        await historyTab.ClickAsync();
        var history = page.Locator("#budget-history");
        var filter = history.Locator("select[name=historyAction]");
        before = page.Url;
        await filter.SelectOptionAsync("BudgetUpdated");
        Assert.Equal(before, page.Url);
        await history.Locator("input[type=search]").FillAsync(marker);
        await history.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("historyAction=BudgetUpdated", StringComparison.Ordinal));
        Assert.EndsWith("#budget-history", page.Url);
        Assert.Contains("23 mục", await history.Locator(".table-pagination").InnerTextAsync());
        await Task12CostUiTests.AssertMobileSearch(page, "#budget-history .quality-search-controls");
        await history.Locator(".table-pagination").GetByRole(AriaRole.Link, new() { Name = "2", Exact = true }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("historyPage=2", StringComparison.OrdinalIgnoreCase));
        await page.ReloadAsync();
        await history.WaitForAsync(new() { State = WaitForSelectorState.Visible });
        await page.GetByRole(AriaRole.Link, new() { Name = "Sửa", Exact = true }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Hủy", Exact = true }).ClickAsync();
        await history.WaitForAsync(new() { State = WaitForSelectorState.Visible });
        Assert.EndsWith("#budget-history", page.Url);
        await page.GetByRole(AriaRole.Link, new() { Name = "Sửa", Exact = true }).ClickAsync();
        await page.Locator("#ChangeReason").FillAsync(marker + " saved");
        await page.GetByRole(AriaRole.Button, new() { Name = "Lưu nháp" }).ClickAsync();
        await history.WaitForAsync(new() { State = WaitForSelectorState.Visible });
        Assert.EndsWith("#budget-history", page.Url);
        Assert.Contains("historyPage=2", page.Url, StringComparison.OrdinalIgnoreCase);
        await history.GetByRole(AriaRole.Link, new() { Name = "Xóa lọc" }).ClickAsync();
        Assert.DoesNotContain("historyAction=", page.Url);
        Assert.Contains("returnUrl=", page.Url);
        Assert.EndsWith("#budget-history", page.Url);
        await allocationTab.ClickAsync();
        await page.Locator("#budget-allocations input[type=search]").FillAsync("allocation-note");
        await page.Locator("#budget-allocations").GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("allocationKeyword=allocation-note", StringComparison.Ordinal));
        Assert.EndsWith("#budget-allocations", page.Url);
        await historyTab.ClickAsync();
        await page.Locator("#budget-history select[name=historyAction]").SelectOptionAsync("BudgetUpdated");
        await page.Locator("#budget-history").GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("historyAction=BudgetUpdated", StringComparison.Ordinal));
        await page.Locator("#budget-history").GetByRole(AriaRole.Link, new() { Name = "Xóa lọc" }).ClickAsync();
        Assert.Contains("allocationKeyword=allocation-note", page.Url);
        await detailTab.ClickAsync();
        Assert.True(await page.Locator("#budget-detail").IsVisibleAsync());
    }

    [Fact]
    public async Task ClientManagerWritesBudgetWithoutReadingAmountsAndDirectorApproves()
    {
        await using (var db = fixture.OpenDb())
        {
            var hybrid = await db.Users.SingleAsync(x => x.Email == fixture.Emails["Mismatch"]);
            hybrid.OrganizationName = "Client A";
            var roleId = await db.Roles.Where(x => x.Name == RoleNames.ProjectManager).Select(x => x.Id).SingleAsync();
            db.UserRoles.Add(new IdentityUserRole<string> { UserId = hybrid.Id, RoleId = roleId });
            await db.SaveChangesAsync();
        }
        var marker = $"Budget-{Guid.NewGuid():N}";
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Mismatch");
        Assert.Equal(200, (await page.GotoAsync($"{fixture.BaseUrl}/Budget/Create"))!.Status);
        await page.Locator("#ProjectId").SelectOptionAsync(fixture.ActiveId.ToString());
        await page.Locator("#TotalBudgetAmount").FillAsync("12345.67");
        await page.Locator("#ChangeReason").FillAsync(marker);
        await page.Locator("#add-allocation").ClickAsync();
        await page.Locator("[name='Allocations[0].WorkItemId']").SelectOptionAsync(fixture.ChildId.ToString());
        await page.Locator("[name='Allocations[0].AllocatedAmount']").FillAsync("2345.67");
        await page.GetByRole(AriaRole.Button, new() { Name = "Lưu nháp" }).ClickAsync();
        Assert.True(page.Url.EndsWith("/Budget", StringComparison.OrdinalIgnoreCase),
            await page.Locator("main").InnerTextAsync());
        int id;
        await using (var db = fixture.OpenDb())
        {
            var budget = await db.ProjectBudgetVersions.Include(x => x.Allocations).SingleAsync(x => x.ChangeReason == marker);
            Assert.Equal(12345.67m, budget.TotalBudgetAmount);
            Assert.Equal(2345.67m, Assert.Single(budget.Allocations).AllocatedAmount);
            id = budget.Id;
        }
        await page.GotoAsync($"{fixture.BaseUrl}/Budget/Edit/{id}");
        Assert.Equal(1, await page.Locator("main .module-tabs").CountAsync());
        Assert.Equal("", await page.Locator("#TotalBudgetAmount").InputValueAsync());
        Assert.Equal("", await page.Locator("[name='Allocations[0].AllocatedAmount']").InputValueAsync());
        await page.Locator("#ChangeReason").FillAsync(marker + " updated");
        await page.GetByRole(AriaRole.Button, new() { Name = "Lưu nháp" }).ClickAsync();
        Assert.True(page.Url.EndsWith("/Budget", StringComparison.OrdinalIgnoreCase),
            await page.Locator("main").InnerTextAsync());
        await page.GotoAsync($"{fixture.BaseUrl}/Budget/Details/{id}");
        Assert.DoesNotContain("12,345", await page.Locator("main").InnerTextAsync());
        Assert.DoesNotContain("2,345", await page.Locator("main").InnerTextAsync());
        await using (var db = fixture.OpenDb())
        {
            var budget = await db.ProjectBudgetVersions.Include(x => x.Allocations).SingleAsync(x => x.Id == id);
            Assert.Equal(marker + " updated", budget.ChangeReason);
            Assert.Equal(12345.67m, budget.TotalBudgetAmount);
            Assert.Equal(2345.67m, Assert.Single(budget.Allocations).AllocatedAmount);
        }
        await using var directorContext = await fixture.Browser.NewContextAsync();
        var director = await fixture.LoginAsync(directorContext, RoleNames.ProjectDirector);
        await director.GotoAsync($"{fixture.BaseUrl}/Budget/Details/{id}?allocationKeyword=keep#budget-detail");
        await director.GetByRole(AriaRole.Button, new() { Name = "Phê duyệt", Exact = true }).ClickAsync();
        await director.Locator(".alert-success").WaitForAsync();
        Assert.Contains("allocationKeyword=keep", director.Url);
        Assert.EndsWith("#budget-detail", director.Url);
        await using var verify = fixture.OpenDb();
        Assert.Equal(BudgetVersionStatus.Approved, (await verify.ProjectBudgetVersions.SingleAsync(x => x.Id == id)).Status);
    }

    [Fact]
    public async Task BudgetDirectUrlsRespectRolesAndProjectScope()
    {
        int id;
        await using (var db = fixture.OpenDb())
        {
            var manager = await db.Users.SingleAsync(x => x.Email == fixture.Emails[RoleNames.ProjectManager]);
            var entry = new ProjectBudgetVersion
            {
                ProjectId = fixture.OutsideId, VersionNo = 1, CreatedById = manager.Id,
                ChangeReason = "Outside", EffectiveDate = DateTime.UtcNow, CreatedAt = DateTime.UtcNow,
                CurrencyCode = "VND", TotalBudgetAmount = 100
            };
            db.ProjectBudgetVersions.Add(entry);
            await db.SaveChangesAsync();
            id = entry.Id;
        }
        foreach (var role in RoleNames.All)
        {
            await using var context = await fixture.Browser.NewContextAsync();
            var page = await fixture.LoginAsync(context, role);
            var list = await context.APIRequest.GetAsync($"{fixture.BaseUrl}/Budget", new() { MaxRedirects = 0 });
            Assert.Equal(role is RoleNames.Admin or RoleNames.ProjectManager or RoleNames.ProjectDirector ? 200 : 302, list.Status);
            var details = await context.APIRequest.GetAsync($"{fixture.BaseUrl}/Budget/Details/{id}", new() { MaxRedirects = 0 });
            Assert.Equal(role == RoleNames.Admin ? 200 : 404, details.Status);
            if (role == RoleNames.Admin)
            {
                await page.GotoAsync($"{fixture.BaseUrl}/Budget?keyword={fixture.OutsideId}");
                await Task12CostUiTests.AssertListAction(page, "Chi tiết");
            }
        }
    }

    [Fact]
    public async Task BudgetRequiresLeafAllocationRejectsStaleEditAndSelfApproval()
    {
        await using (var db = fixture.OpenDb())
        {
            var manager = await db.Users.SingleAsync(x => x.Email == fixture.Emails[RoleNames.ProjectManager]);
            var directorRole = await db.Roles.Where(x => x.Name == RoleNames.ProjectDirector).Select(x => x.Id).SingleAsync();
            db.UserRoles.Add(new IdentityUserRole<string> { UserId = manager.Id, RoleId = directorRole });
            await db.SaveChangesAsync();
        }
        var marker = $"Budget-guard-{Guid.NewGuid():N}";
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, RoleNames.ProjectManager);
        await page.GotoAsync($"{fixture.BaseUrl}/Budget/Create");
        await page.Locator("#ProjectId").SelectOptionAsync(fixture.ActiveId.ToString());
        await page.Locator("#TotalBudgetAmount").FillAsync("100");
        await page.Locator("#ChangeReason").FillAsync(marker);
        await page.Locator("#add-allocation").ClickAsync();
        var leaf = page.Locator("[name='Allocations[0].WorkItemId']");
        Assert.Equal(0, await leaf.Locator($"option[value='{fixture.ItemId}']").CountAsync());
        await leaf.SelectOptionAsync(fixture.ChildId.ToString());
        await page.Locator("[name='Allocations[0].AllocatedAmount']").FillAsync("101");
        await page.GetByRole(AriaRole.Button, new() { Name = "Lưu nháp" }).ClickAsync();
        Assert.Contains("Tổng phân bổ vượt tổng dự toán", await page.Locator("main").InnerTextAsync());
        await page.Locator("[name='Allocations[0].AllocatedAmount']").FillAsync("100");
        await page.GetByRole(AriaRole.Button, new() { Name = "Lưu nháp" }).ClickAsync();
        Assert.True(page.Url.EndsWith("/Budget", StringComparison.OrdinalIgnoreCase),
            await page.Locator("main").InnerTextAsync());
        int id;
        await using (var db = fixture.OpenDb())
            id = (await db.ProjectBudgetVersions.SingleAsync(x => x.ChangeReason == marker)).Id;
        await page.GotoAsync($"{fixture.BaseUrl}/Budget/Edit/{id}");
        await using (var db = fixture.OpenDb())
        {
            var changed = await db.ProjectBudgetVersions.SingleAsync(x => x.Id == id);
            changed.ChangeReason = marker + " concurrent";
            await db.SaveChangesAsync();
        }
        await page.Locator("#ChangeReason").FillAsync(marker + " stale");
        await page.GetByRole(AriaRole.Button, new() { Name = "Lưu nháp" }).ClickAsync();
        Assert.Contains("Dữ liệu vừa được cập nhật ở phiên khác", await page.Locator("main").InnerTextAsync());
        await page.GotoAsync($"{fixture.BaseUrl}/Budget/Details/{id}");
        Assert.Equal(0, await page.GetByRole(AriaRole.Button, new() { Name = "Phê duyệt", Exact = true }).CountAsync());
        var token = await page.Locator("form[action*='/Account/Logout'] input[name='__RequestVerificationToken']").First.GetAttributeAsync("value");
        Guid version;
        await using (var db = fixture.OpenDb())
            version = (await db.ProjectBudgetVersions.SingleAsync(x => x.Id == id)).RowVersion;
        var form = context.APIRequest.CreateFormData();
        form.Append("__RequestVerificationToken", token!);
        form.Append("RowVersion", version.ToString());
        var response = await context.APIRequest.PostAsync($"{fixture.BaseUrl}/Budget/Approve/{id}",
            new() { Form = form, MaxRedirects = 0 });
        Assert.Equal(302, response.Status);
        await using var verify = fixture.OpenDb();
        var saved = await verify.ProjectBudgetVersions.SingleAsync(x => x.Id == id);
        Assert.Equal(BudgetVersionStatus.Draft, saved.Status);
        Assert.Equal(marker + " concurrent", saved.ChangeReason);
    }
}
