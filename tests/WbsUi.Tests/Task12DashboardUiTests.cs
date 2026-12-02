using ConstructionProjectManagement.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using Task = System.Threading.Tasks.Task;

namespace WbsUi.Tests;

public sealed class Task12DashboardUiTests(WbsUiFixture fixture) : IClassFixture<WbsUiFixture>
{
    [Fact]
    public async Task Dashboard_RendersMoneyOnlyForAuthorizedRolesAndHidesItFromClientHybrid()
    {
        await using (var db = fixture.OpenDb())
        {
            var manager = await db.Users.SingleAsync(x => x.Email == fixture.Emails[RoleNames.ProjectManager]);
            db.ProjectExpenses.Add(new ProjectExpense
            {
                ProjectId = fixture.ActiveId, Category = "Legacy", Description = "Dashboard fixture",
                Amount = 12345m, RecordedById = manager.Id
            });
            var hybrid = await db.Users.SingleAsync(x => x.Email == fixture.Emails["AdminPM"]);
            var clientRole = await db.Roles.SingleAsync(x => x.Name == RoleNames.ClientRepresentative);
            db.UserRoles.Add(new IdentityUserRole<string> { UserId = hybrid.Id, RoleId = clientRole.Id });
            db.ProjectMembers.Add(new ProjectMember { ProjectId = fixture.ActiveId, UserId = hybrid.Id, IsActive = true });
            await db.SaveChangesAsync();
        }
        foreach (var role in RoleNames.All.Concat(["AdminPM"]))
        {
            await using var context = await fixture.Browser.NewContextAsync();
            var page = await fixture.LoginAsync(context, role);
            var response = await page.GotoAsync($"{fixture.BaseUrl}/Dashboard");
            Assert.Equal(200, response!.Status);
            var card = page.GetByText("Chi phí đã ghi nhận", new() { Exact = true });
            var allowed = role is RoleNames.Admin or RoleNames.ProjectDirector or RoleNames.ProjectManager;
            Assert.Equal(allowed ? 1 : 0, await card.CountAsync());
            if (allowed)
                Assert.Contains("VND", await card.Locator("..").InnerTextAsync());
        }
    }
}
