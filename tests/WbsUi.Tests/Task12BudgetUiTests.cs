using ConstructionProjectManagement.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using Task = System.Threading.Tasks.Task;

namespace WbsUi.Tests;

public sealed class Task12BudgetUiTests(WbsUiFixture fixture) : IClassFixture<WbsUiFixture>
{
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
        await director.GotoAsync($"{fixture.BaseUrl}/Budget/Details/{id}");
        await director.GetByRole(AriaRole.Button, new() { Name = "Phê duyệt", Exact = true }).ClickAsync();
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
            await fixture.LoginAsync(context, role);
            var list = await context.APIRequest.GetAsync($"{fixture.BaseUrl}/Budget", new() { MaxRedirects = 0 });
            Assert.Equal(role is RoleNames.Admin or RoleNames.ProjectManager or RoleNames.ProjectDirector ? 200 : 302, list.Status);
            var details = await context.APIRequest.GetAsync($"{fixture.BaseUrl}/Budget/Details/{id}", new() { MaxRedirects = 0 });
            Assert.Equal(role == RoleNames.Admin ? 200 : 404, details.Status);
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
