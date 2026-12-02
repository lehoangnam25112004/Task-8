using ConstructionProjectManagement.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using Task = System.Threading.Tasks.Task;

namespace WbsUi.Tests;

public sealed class Task12CostUiTests(WbsUiFixture fixture) : IClassFixture<WbsUiFixture>
{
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
            if (role == RoleNames.SiteManager)
            {
                await page.GotoAsync($"{fixture.BaseUrl}/Cost/Details/{expenseId}");
                Assert.DoesNotContain("12,345", await page.Locator("main").InnerTextAsync());
            }
        }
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
        }
        await page.GotoAsync($"{fixture.BaseUrl}/Cost/Edit/{id}");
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
    }
}
