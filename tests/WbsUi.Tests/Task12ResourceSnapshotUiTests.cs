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
        await manager.GetByRole(AriaRole.Button, new() { Name = "Chốt báo cáo kỳ" }).ClickAsync();
        await manager.Locator("#ProjectIds").ClickAsync();
        await manager.Locator($"#report-project-{fixture.ActiveId}").CheckAsync();
        await manager.Locator("#ProjectIds").ClickAsync();
        await manager.Locator("#StartDate").FillAsync("2031-03-01");
        await manager.Locator("#EndDate").FillAsync("2031-03-03");
        await manager.GetByRole(AriaRole.Button, new() { Name = "Chốt báo cáo", Exact = true }).ClickAsync();
        Assert.Contains("/ResourceSnapshot/Details/", manager.Url);
        Assert.Equal(new[] { "Thông tin chung", "Tổng nguồn lực", "Dòng dữ liệu", "Thiết bị" },
            (await manager.Locator("[data-report-tab]").AllInnerTextsAsync()).Select(text => text.Trim()));
        Assert.DoesNotContain("Lượt người theo nhật ký", await manager.Locator("main").InnerTextAsync());
        var id = manager.Url.Split('/').Last();
        var detail = $"{fixture.BaseUrl}/ResourceSnapshot/Details/{id}";
        var download = $"{fixture.BaseUrl}/ResourceSnapshot/Download/{id}?format=xlsx";
        await manager.GetByRole(AriaRole.Tab, new() { Name = "Dòng dữ liệu" }).ClickAsync();
        Assert.Contains(stock, await manager.Locator("main").InnerTextAsync());
        Assert.Equal(1, await manager.Locator("#snapshot-rows table").CountAsync());
        Assert.Equal(2, await manager.Locator("#snapshot-rows select").CountAsync());
        var rowsSearch = manager.Locator("#table-search-snapshotRowsPage");
        await rowsSearch.FillAsync(stock);
        await manager.WaitForTimeoutAsync(500);
        Assert.DoesNotContain("snapshotRowsKeyword=", manager.Url);
        Assert.Contains(workforce, await manager.Locator("#snapshot-rows tbody").InnerTextAsync());
        await rowsSearch.PressAsync("Enter");
        await manager.WaitForURLAsync(url => url.Contains("snapshotRowsKeyword="));
        Assert.Contains(stock, await manager.Locator("main").InnerTextAsync());
        Assert.Contains("snapshotRowsKeyword=", manager.Url);
        Assert.Contains("trên tổng 1 mục", await manager.Locator(".table-pagination").Nth(1).InnerTextAsync());
        await manager.GetByRole(AriaRole.Tab, new() { Name = "Tổng nguồn lực" }).ClickAsync();
        Assert.Equal(1, await manager.Locator("#snapshot-totals table").CountAsync());
        await manager.GetByRole(AriaRole.Tab, new() { Name = "Thiết bị" }).ClickAsync();
        Assert.Equal(1, await manager.Locator("#snapshot-equipment table").CountAsync());
        await manager.GetByRole(AriaRole.Tab, new() { Name = "Dòng dữ liệu" }).ClickAsync();
        Assert.Equal(stock, await manager.Locator("#table-search-snapshotRowsPage").InputValueAsync());
        await using var clientContext = await fixture.Browser.NewContextAsync();
        await fixture.LoginAsync(clientContext, RoleNames.ClientRepresentative);
        Assert.Equal(404, (await clientContext.APIRequest.GetAsync(detail)).Status);
        Assert.Equal(404, (await clientContext.APIRequest.GetAsync(download)).Status);
        await using var directorContext = await fixture.Browser.NewContextAsync();
        var director = await fixture.LoginAsync(directorContext, RoleNames.ProjectDirector);
        await director.GotoAsync($"{fixture.BaseUrl}/ResourceSnapshot/Preview/{id}");
        await director.GetByRole(AriaRole.Tab, new() { Name = "Dòng dữ liệu" }).ClickAsync();
        var preview = await director.Locator("main").InnerTextAsync();
        Assert.Contains(workforce, preview);
        Assert.DoesNotContain(stock, preview);
        await director.GetByRole(AriaRole.Tab, new() { Name = "Thông tin chung" }).ClickAsync();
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
