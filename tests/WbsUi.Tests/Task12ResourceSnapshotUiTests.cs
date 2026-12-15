using ClosedXML.Excel;
using ConstructionProjectManagement.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using Task = System.Threading.Tasks.Task;

namespace WbsUi.Tests;

public sealed class Task12ResourceSnapshotUiTests(WbsUiFixture fixture) : IClassFixture<WbsUiFixture>
{
    [Fact]
    public async Task PublishedSnapshotExcludesStockAndRechecksClientScopeForDownload()
    {
        var marker = Guid.NewGuid().ToString("N");
        var workforce = $"Builder-{marker}";
        var stock = $"Stock-{marker}";
        await using (var db = fixture.OpenDb())
        {
            var managerUser = await db.Users.SingleAsync(x => x.Email == fixture.Emails[RoleNames.ProjectManager]);
            var material = new Material { MaterialCode = $"M-{marker}", Name = stock, Unit = "kg" };
            db.Materials.Add(material);
            await db.SaveChangesAsync();
            db.ConstructionLogs.Add(new ConstructionLog { ProjectId = fixture.ActiveId, CreatedById = managerUser.Id,
                LogDate = new DateTime(2031, 3, 2), Status = ConstructionLogStatus.Confirmed,
                Workforces = [new ConstructionLogWorkforce { RoleOrTrade = workforce, Headcount = 3 }] });
            db.MaterialTransactions.Add(new MaterialTransaction { ProjectId = fixture.ActiveId, MaterialId = material.Id,
                PerformedById = managerUser.Id, Type = MaterialTransactionType.Issue,
                Quantity = -2, QuantityBefore = 4, QuantityAfter = 2, CreatedAt = new DateTime(2031, 3, 2) });
            await db.SaveChangesAsync();
        }
        await using var managerContext = await fixture.Browser.NewContextAsync();
        var manager = await fixture.LoginAsync(managerContext, RoleNames.ProjectManager);
        await manager.GotoAsync($"{fixture.BaseUrl}/ResourceSnapshot");
        await manager.Locator("#ProjectIds").SelectOptionAsync([fixture.ActiveId.ToString()]);
        await manager.Locator("#StartDate").FillAsync("2031-03-01");
        await manager.Locator("#EndDate").FillAsync("2031-03-03");
        await manager.GetByRole(AriaRole.Button, new() { Name = "Chốt báo cáo nguồn lực" }).ClickAsync();
        Assert.Contains("/ResourceSnapshot/Details/", manager.Url);
        var id = manager.Url.Split('/').Last();
        var detail = $"{fixture.BaseUrl}/ResourceSnapshot/Details/{id}";
        var download = $"{fixture.BaseUrl}/ResourceSnapshot/Download/{id}?format=xlsx";
        Assert.Contains(stock, await manager.Locator("main").InnerTextAsync());
        var rowsSearch = manager.Locator($"#table-search-project{fixture.ActiveId}RowsPage");
        await rowsSearch.FillAsync(stock);
        await rowsSearch.PressAsync("Enter");
        Assert.Contains(stock, await manager.Locator("main").InnerTextAsync());
        Assert.Contains($"project{fixture.ActiveId}RowsKeyword=", manager.Url);
        Assert.Contains("trên tổng 1 mục", await manager.Locator(".table-pagination").Nth(1).InnerTextAsync());
        await using var clientContext = await fixture.Browser.NewContextAsync();
        await fixture.LoginAsync(clientContext, RoleNames.ClientRepresentative);
        Assert.Equal(404, (await clientContext.APIRequest.GetAsync(detail)).Status);
        Assert.Equal(404, (await clientContext.APIRequest.GetAsync(download)).Status);
        await using var directorContext = await fixture.Browser.NewContextAsync();
        var director = await fixture.LoginAsync(directorContext, RoleNames.ProjectDirector);
        await director.GotoAsync($"{fixture.BaseUrl}/ResourceSnapshot/Preview/{id}");
        var preview = await director.Locator("main").InnerTextAsync();
        Assert.Contains(workforce, preview);
        Assert.DoesNotContain(stock, preview);
        await director.GetByRole(AriaRole.Button, new() { Name = "Công bố cho khách hàng" }).ClickAsync();
        var published = await clientContext.APIRequest.GetAsync(detail);
        Assert.Equal(200, published.Status);
        var text = await published.TextAsync();
        Assert.Contains(workforce, text);
        Assert.DoesNotContain(stock, text);
        var response = await clientContext.APIRequest.GetAsync(download);
        Assert.Equal(200, response.Status);
        using (var workbook = new XLWorkbook(new MemoryStream(await response.BodyAsync())))
        {
            var cells = workbook.Worksheet("Nguon luc").CellsUsed().Select(x => x.GetString()).ToArray();
            Assert.Contains(workforce, cells);
            Assert.DoesNotContain(stock, cells);
        }
        await using (var db = fixture.OpenDb())
        {
            var client = await db.Users.SingleAsync(x => x.Email == fixture.Emails[RoleNames.ClientRepresentative]);
            client.OrganizationName = "Outside client";
            await db.SaveChangesAsync();
        }
        Assert.Equal(404, (await clientContext.APIRequest.GetAsync(download)).Status);
    }
}
