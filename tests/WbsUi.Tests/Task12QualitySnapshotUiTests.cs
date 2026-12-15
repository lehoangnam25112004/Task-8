using ConstructionProjectManagement.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using Task = System.Threading.Tasks.Task;

namespace WbsUi.Tests;

public sealed class Task12QualitySnapshotUiTests(WbsUiFixture fixture) : IClassFixture<WbsUiFixture>
{
    [Fact]
    public async Task DirectorPreviewsAndPublishesFrozenPublicQualityWhileClientScopeIsEnforced()
    {
        var marker = Guid.NewGuid().ToString("N");
        var publicTitle = $"Public-{marker}";
        var privateTitle = $"Private-{marker}";
        await using (var db = fixture.OpenDb())
        {
            var manager = await db.Users.SingleAsync(x => x.Email == fixture.Emails[RoleNames.ProjectManager]);
            db.Incidents.AddRange(
                new Incident { ProjectId = fixture.ActiveId, Title = publicTitle, Description = "A",
                    ReportedById = manager.Id, IsInternal = false, CreatedAt = new DateTime(2031, 3, 2) },
                new Incident { ProjectId = fixture.ActiveId, Title = privateTitle, Description = "B",
                    ReportedById = manager.Id, IsInternal = true, CreatedAt = new DateTime(2031, 3, 2) });
            await db.SaveChangesAsync();
        }
        await using var managerContext = await fixture.Browser.NewContextAsync();
        var managerPage = await fixture.LoginAsync(managerContext, RoleNames.ProjectManager);
        await managerPage.GotoAsync($"{fixture.BaseUrl}/QualitySnapshot");
        await managerPage.Locator("#ProjectIds").SelectOptionAsync([fixture.ActiveId.ToString()]);
        await managerPage.Locator("#StartDate").FillAsync("2031-03-01");
        await managerPage.Locator("#EndDate").FillAsync("2031-03-03");
        await managerPage.GetByRole(AriaRole.Button, new() { Name = "Chốt báo cáo chất lượng" }).ClickAsync();
        Assert.Contains("/QualitySnapshot/Details/", managerPage.Url);
        var id = managerPage.Url.Split('/').Last();
        Assert.Contains(privateTitle, await managerPage.Locator("main").InnerTextAsync());
        var previewUrl = $"{fixture.BaseUrl}/QualitySnapshot/Preview/{id}";
        Assert.Equal(404, (await managerContext.APIRequest.GetAsync(previewUrl)).Status);
        await using var clientContext = await fixture.Browser.NewContextAsync();
        await fixture.LoginAsync(clientContext, RoleNames.ClientRepresentative);
        var detailsUrl = $"{fixture.BaseUrl}/QualitySnapshot/Details/{id}";
        var downloadUrl = $"{fixture.BaseUrl}/QualitySnapshot/Download/{id}?format=xlsx";
        Assert.Equal(404, (await clientContext.APIRequest.GetAsync(detailsUrl)).Status);
        Assert.Equal(404, (await clientContext.APIRequest.GetAsync(downloadUrl)).Status);
        Assert.Equal(200, (await managerContext.APIRequest.GetAsync(downloadUrl)).Status);
        await using var directorContext = await fixture.Browser.NewContextAsync();
        var director = await fixture.LoginAsync(directorContext, RoleNames.ProjectDirector);
        await director.GotoAsync(previewUrl);
        var preview = await director.Locator("main").InnerTextAsync();
        Assert.Contains(publicTitle, preview);
        Assert.DoesNotContain(privateTitle, preview);
        await director.Locator($"#table-search-project{fixture.ActiveId}IncidentsPage").FillAsync(privateTitle);
        await director.Locator($"#table-search-project{fixture.ActiveId}IncidentsPage").PressAsync("Enter");
        Assert.DoesNotContain(privateTitle, await director.Locator("tbody").First.InnerTextAsync());
        Assert.Contains("trên tổng 0 mục", await director.Locator(".table-pagination").First.InnerTextAsync());
        await director.GetByRole(AriaRole.Button, new() { Name = "Công bố cho khách hàng" }).ClickAsync();
        Assert.Contains("Đã công bố báo cáo chất lượng", await director.Locator("main").InnerTextAsync());
        await using (var db = fixture.OpenDb())
        {
            var incident = await db.Incidents.SingleAsync(x => x.Title == publicTitle);
            incident.Title = "Changed";
            await db.SaveChangesAsync();
        }
        var published = await clientContext.APIRequest.GetAsync(detailsUrl);
        Assert.Equal(200, published.Status);
        var html = await published.TextAsync();
        Assert.Contains(publicTitle, html);
        Assert.DoesNotContain(privateTitle, html);
        var download = await clientContext.APIRequest.GetAsync(downloadUrl);
        Assert.Equal(200, download.Status);
        Assert.Contains("spreadsheetml", download.Headers["content-type"]);
        await using (var db = fixture.OpenDb())
        {
            var client = await db.Users.SingleAsync(x => x.Email == fixture.Emails[RoleNames.ClientRepresentative]);
            client.OrganizationName = "Outside client";
            await db.SaveChangesAsync();
        }
        Assert.Equal(404, (await clientContext.APIRequest.GetAsync(detailsUrl)).Status);
        Assert.Equal(404, (await clientContext.APIRequest.GetAsync(downloadUrl)).Status);
    }
}
