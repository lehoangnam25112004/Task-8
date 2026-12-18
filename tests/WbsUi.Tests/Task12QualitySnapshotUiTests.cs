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
        var otherTitle = $"Other-{marker}";
        await using (var db = fixture.OpenDb())
        {
            var manager = await db.Users.SingleAsync(x => x.Email == fixture.Emails[RoleNames.ProjectManager]);
            var directorUser = await db.Users.SingleAsync(x => x.Email == fixture.Emails[RoleNames.ProjectDirector]);
            var client = await db.Users.SingleAsync(x => x.Email == fixture.Emails[RoleNames.ClientRepresentative]);
            db.ProjectMembers.AddRange(new[] { manager, directorUser, client }.Select(user =>
                new ProjectMember { ProjectId = fixture.OutsideId, UserId = user.Id, IsActive = true }));
            db.Incidents.AddRange(
                new Incident { ProjectId = fixture.ActiveId, Title = publicTitle, Description = "A",
                    ReportedById = manager.Id, IsInternal = false, CreatedAt = new DateTime(2031, 3, 2) },
                new Incident { ProjectId = fixture.ActiveId, Title = privateTitle, Description = "B",
                    ReportedById = manager.Id, IsInternal = true, CreatedAt = new DateTime(2031, 3, 2) },
                new Incident { ProjectId = fixture.OutsideId, Title = otherTitle, Description = "C",
                    ReportedById = manager.Id, IsInternal = false, CreatedAt = new DateTime(2031, 3, 2) });
            await db.SaveChangesAsync();
        }
        await using var managerContext = await fixture.Browser.NewContextAsync();
        var managerPage = await fixture.LoginAsync(managerContext, RoleNames.ProjectManager);
        await managerPage.GotoAsync($"{fixture.BaseUrl}/QualitySnapshot");
        await managerPage.GetByRole(AriaRole.Button, new() { Name = "Chốt báo cáo kỳ" }).ClickAsync();
        await managerPage.Locator("#ProjectIds").ClickAsync();
        await managerPage.Locator($"#report-project-{fixture.ActiveId}").CheckAsync();
        await managerPage.Locator($"#report-project-{fixture.OutsideId}").CheckAsync();
        await managerPage.Locator("#ProjectIds").ClickAsync();
        await managerPage.Locator("#StartDate").FillAsync("2031-03-01");
        await managerPage.Locator("#EndDate").FillAsync("2031-03-03");
        await managerPage.GetByRole(AriaRole.Button, new() { Name = "Chốt báo cáo", Exact = true }).ClickAsync();
        Assert.Contains("/QualitySnapshot/Details/", managerPage.Url);
        Assert.Equal(new[] { "Thông tin chung", "Sự cố", "RFI", "Nghiệm thu" },
            (await managerPage.Locator("[data-report-tab]").AllInnerTextsAsync()).Select(text => text.Trim()));
        var id = managerPage.Url.Split('/').Last();
        await managerPage.GetByRole(AriaRole.Tab, new() { Name = "Sự cố" }).ClickAsync();
        Assert.Contains(privateTitle, await managerPage.Locator("main").InnerTextAsync());
        Assert.Contains(otherTitle, await managerPage.Locator("#snapshot-incidents tbody").InnerTextAsync());
        await managerPage.Locator("#snapshot-incidents select[name=snapshotIncidentsProject]").SelectOptionAsync(fixture.ActiveId.ToString());
        await managerPage.WaitForTimeoutAsync(500);
        Assert.Contains(otherTitle, await managerPage.Locator("#snapshot-incidents tbody").InnerTextAsync());
        await managerPage.Locator("#snapshot-incidents").GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await managerPage.WaitForURLAsync(url => url.Contains($"snapshotIncidentsProject={fixture.ActiveId}"));
        Assert.DoesNotContain(otherTitle, await managerPage.Locator("#snapshot-incidents tbody").InnerTextAsync());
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
        await director.GotoAsync($"{fixture.BaseUrl}/QualitySnapshot?filterProjectId={fixture.ActiveId}&filterStartDate=2031-03-01");
        await director.GetByRole(AriaRole.Link, new() { Name = "Chi tiết" }).First.ClickAsync();
        Assert.Equal(0, await director.Locator(".module-tabs").CountAsync());
        await director.GetByRole(AriaRole.Link, new() { Name = "Xem trước bản công bố" }).ClickAsync();
        await director.Locator("#reason").FillAsync("Lý do công bố");
        await director.GetByRole(AriaRole.Tab, new() { Name = "Sự cố" }).ClickAsync();
        var preview = await director.Locator("main").InnerTextAsync();
        Assert.Contains(publicTitle, preview);
        Assert.DoesNotContain(privateTitle, preview);
        Assert.Equal(1, await director.Locator("#snapshot-incidents table").CountAsync());
        Assert.Equal(2, await director.Locator("#snapshot-incidents select").CountAsync());
        await director.Locator("#table-search-snapshotIncidentsPage").FillAsync(privateTitle);
        await director.WaitForTimeoutAsync(500);
        Assert.DoesNotContain("snapshotIncidentsKeyword=", director.Url);
        Assert.Contains(publicTitle, await director.Locator("#snapshot-incidents tbody").InnerTextAsync());
        await director.Locator("#table-search-snapshotIncidentsPage").PressAsync("Enter");
        await director.WaitForURLAsync(url => url.Contains("snapshotIncidentsKeyword="));
        Assert.Equal("true", await director.GetByRole(AriaRole.Tab, new() { Name = "Sự cố" }).GetAttributeAsync("aria-selected"));
        Assert.DoesNotContain(privateTitle, await director.Locator("tbody").First.InnerTextAsync());
        Assert.Contains("trên tổng 0 mục", await director.Locator(".table-pagination").First.InnerTextAsync());
        await director.GetByRole(AriaRole.Tab, new() { Name = "RFI" }).ClickAsync();
        Assert.Equal(1, await director.Locator("#snapshot-rfis table").CountAsync());
        await director.GetByRole(AriaRole.Tab, new() { Name = "Nghiệm thu" }).ClickAsync();
        Assert.Equal(1, await director.Locator("#snapshot-inspections table").CountAsync());
        await director.GetByRole(AriaRole.Tab, new() { Name = "Sự cố" }).ClickAsync();
        Assert.Equal(privateTitle, await director.Locator("#table-search-snapshotIncidentsPage").InputValueAsync());
        await director.GetByRole(AriaRole.Tab, new() { Name = "Thông tin chung" }).ClickAsync();
        Assert.Equal("Lý do công bố", await director.Locator("#reason").InputValueAsync());
        await director.GetByRole(AriaRole.Button, new() { Name = "Công bố cho khách hàng" }).ClickAsync();
        Assert.Contains("Đã công bố báo cáo chất lượng", await director.Locator("main").InnerTextAsync());
        await director.GetByRole(AriaRole.Link, new() { Name = "Quay lại" }).ClickAsync();
        Assert.Contains("filterProjectId=" + fixture.ActiveId, director.Url);
        Assert.Contains("filterStartDate=2031-03-01", director.Url);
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
