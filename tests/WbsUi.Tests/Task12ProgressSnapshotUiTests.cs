using ConstructionProjectManagement.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using TaskEntity = ConstructionProjectManagement.Models.Task;
using Task = System.Threading.Tasks.Task;

namespace WbsUi.Tests;

public sealed class Task12ProgressSnapshotUiTests(WbsUiFixture fixture) : IClassFixture<WbsUiFixture>
{
    [Fact]
    public async Task DownloadsEnforceRolesPublicationHybridScopeAndCurrentAccountState()
    {
        await using var managerContext = await fixture.Browser.NewContextAsync();
        var manager = await fixture.LoginAsync(managerContext, RoleNames.ProjectManager);
        await manager.GotoAsync($"{fixture.BaseUrl}/ProgressSnapshot");
        await manager.Locator("#ProjectIds").SelectOptionAsync([fixture.ActiveId.ToString()]);
        await manager.Locator("#StartDate").FillAsync("2032-03-01");
        await manager.Locator("#EndDate").FillAsync("2032-03-03");
        await manager.GetByRole(AriaRole.Button, new() { Name = "Chốt báo cáo tiến độ" }).ClickAsync();
        Assert.Contains("/ProgressSnapshot/Details/", manager.Url);
        var id = manager.Url.Split('/').Last();
        var details = $"{fixture.BaseUrl}/ProgressSnapshot/Details/{id}";
        var download = $"{fixture.BaseUrl}/ProgressSnapshot/Download/{id}";
        var contexts = new Dictionary<string, IBrowserContext>();
        try
        {
            foreach (var role in RoleNames.All)
            {
                var context = await fixture.Browser.NewContextAsync();
                contexts.Add(role, context);
                var page = await fixture.LoginAsync(context, role);
                var visible = role != RoleNames.ClientRepresentative;
                if (visible)
                {
                    Assert.Equal(200, (await page.GotoAsync(details))!.Status);
                    Assert.Equal(role != RoleNames.Worker, await page.GetByRole(AriaRole.Link, new() { Name = "Xuất XLSX" }).IsVisibleAsync());
                }
                else
                    Assert.Equal(404, (await context.APIRequest.GetAsync(details, new() { MaxRedirects = 0 })).Status);
                foreach (var format in new[] { "xlsx", "pdf" })
                {
                    var result = await context.APIRequest.GetAsync($"{download}?format={format}", new() { MaxRedirects = 0 });
                    var permitted = role != RoleNames.Worker && role != RoleNames.ClientRepresentative;
                    Assert.Equal(permitted ? 200 : 404, result.Status);
                    if (permitted)
                        Assert.Contains(format == "xlsx" ? "spreadsheetml" : "application/pdf", result.Headers["content-type"]);
                }
            }

            var clientContext = contexts[RoleNames.ClientRepresentative];
            await using (var db = fixture.OpenDb())
            {
                var client = await db.Users.SingleAsync(x => x.Email == fixture.Emails[RoleNames.ClientRepresentative]);
                var siteRole = await db.Roles.SingleAsync(x => x.Name == RoleNames.SiteManager);
                db.UserRoles.Add(new IdentityUserRole<string> { UserId = client.Id, RoleId = siteRole.Id });
                await db.SaveChangesAsync();
            }
            Assert.Equal(200, (await clientContext.APIRequest.GetAsync($"{download}?format=xlsx")).Status);
            await using (var db = fixture.OpenDb())
            {
                var client = await db.Users.SingleAsync(x => x.Email == fixture.Emails[RoleNames.ClientRepresentative]);
                client.OrganizationName = "Outside client";
                await db.SaveChangesAsync();
            }
            Assert.Equal(404, (await clientContext.APIRequest.GetAsync($"{download}?format=xlsx")).Status);
            await using (var db = fixture.OpenDb())
            {
                var client = await db.Users.SingleAsync(x => x.Email == fixture.Emails[RoleNames.ClientRepresentative]);
                client.OrganizationName = "Client A";
                var siteRole = await db.Roles.SingleAsync(x => x.Name == RoleNames.SiteManager);
                db.UserRoles.Remove(await db.UserRoles.SingleAsync(x => x.UserId == client.Id && x.RoleId == siteRole.Id));
                await db.SaveChangesAsync();
            }

            var director = await contexts[RoleNames.ProjectDirector].NewPageAsync();
            await director.GotoAsync(details);
            await director.GetByRole(AriaRole.Button, new() { Name = "Công bố cho khách hàng" }).ClickAsync();
            foreach (var format in new[] { "xlsx", "pdf" })
                Assert.Equal(200, (await clientContext.APIRequest.GetAsync($"{download}?format={format}")).Status);
            await using (var db = fixture.OpenDb())
            {
                var client = await db.Users.SingleAsync(x => x.Email == fixture.Emails[RoleNames.ClientRepresentative]);
                client.IsActive = false;
                await db.SaveChangesAsync();
            }
            var inactive = await clientContext.APIRequest.GetAsync($"{download}?format=xlsx", new() { MaxRedirects = 0 });
            Assert.NotEqual(200, inactive.Status);
        }
        finally
        {
            foreach (var context in contexts.Values) await context.DisposeAsync();
            await using var db = fixture.OpenDb();
            var client = await db.Users.SingleAsync(x => x.Email == fixture.Emails[RoleNames.ClientRepresentative]);
            client.IsActive = true;
            client.OrganizationName = "Client A";
            var siteRole = await db.Roles.SingleAsync(x => x.Name == RoleNames.SiteManager);
            var extraRole = await db.UserRoles.SingleOrDefaultAsync(x => x.UserId == client.Id && x.RoleId == siteRole.Id);
            if (extraRole is not null) db.UserRoles.Remove(extraRole);
            await db.SaveChangesAsync();
        }
    }

    [Fact]
    public async Task MultiProjectSnapshotIsFrozenPublishedIndependentlyAndDeniedWhenScopeShrinks()
    {
        var title = $"Frozen-{Guid.NewGuid():N}";
        int taskId;
        await using (var db = fixture.OpenDb())
        {
            foreach (var role in new[] { RoleNames.ProjectManager, RoleNames.ProjectDirector, RoleNames.ClientRepresentative })
            {
                var user = await db.Users.SingleAsync(x => x.Email == fixture.Emails[role]);
                db.ProjectMembers.Add(new ProjectMember { ProjectId = fixture.OutsideId, UserId = user.Id, IsActive = true });
            }
            var task = new TaskEntity { ProjectId = fixture.ActiveId, Title = title,
                PlannedStartDate = new DateTime(2026, 3, 1), PlannedEndDate = new DateTime(2026, 3, 3) };
            db.Tasks.Add(task);
            await db.SaveChangesAsync();
            taskId = task.Id;
        }
        await using var managerContext = await fixture.Browser.NewContextAsync();
        var manager = await fixture.LoginAsync(managerContext, RoleNames.ProjectManager);
        Assert.Equal(200, (await manager.GotoAsync($"{fixture.BaseUrl}/ProgressSnapshot"))!.Status);
        await manager.Locator("#ProjectIds").SelectOptionAsync([fixture.ActiveId.ToString(), fixture.OutsideId.ToString()]);
        await manager.Locator("#StartDate").FillAsync("2026-03-01");
        await manager.Locator("#EndDate").FillAsync("2026-03-03");
        await manager.GetByRole(AriaRole.Button, new() { Name = "Chốt báo cáo tiến độ" }).ClickAsync();
        Assert.Contains("/ProgressSnapshot/Details/", manager.Url);
        var detailUrl = manager.Url;
        Assert.Contains(title, await manager.Locator("main").InnerTextAsync());
        await using var clientContext = await fixture.Browser.NewContextAsync();
        await fixture.LoginAsync(clientContext, RoleNames.ClientRepresentative);
        Assert.Equal(404, (await clientContext.APIRequest.GetAsync(detailUrl, new() { MaxRedirects = 0 })).Status);
        await using (var db = fixture.OpenDb())
        {
            var task = await db.Tasks.SingleAsync(x => x.Id == taskId);
            task.Title = "Changed after snapshot";
            await db.SaveChangesAsync();
        }
        await using var directorContext = await fixture.Browser.NewContextAsync();
        var director = await fixture.LoginAsync(directorContext, RoleNames.ProjectDirector);
        await director.GotoAsync(detailUrl);
        Assert.Contains(title, await director.Locator("main").InnerTextAsync());
        await director.GetByRole(AriaRole.Button, new() { Name = "Công bố cho khách hàng" }).ClickAsync();
        Assert.Contains("Đã công bố báo cáo tiến độ", await director.Locator("main").InnerTextAsync());
        var published = await clientContext.APIRequest.GetAsync(detailUrl, new() { MaxRedirects = 0 });
        Assert.Equal(200, published.Status);
        Assert.Contains(title, await published.TextAsync());
        await using (var db = fixture.OpenDb())
        {
            var client = await db.Users.SingleAsync(x => x.Email == fixture.Emails[RoleNames.ClientRepresentative]);
            var member = await db.ProjectMembers.SingleAsync(x => x.ProjectId == fixture.OutsideId && x.UserId == client.Id);
            member.IsActive = false;
            await db.SaveChangesAsync();
        }
        Assert.Equal(404, (await clientContext.APIRequest.GetAsync(detailUrl, new() { MaxRedirects = 0 })).Status);
    }
}
