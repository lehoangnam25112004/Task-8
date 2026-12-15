using ClosedXML.Excel;
using ConstructionProjectManagement.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using Task = System.Threading.Tasks.Task;

namespace WbsUi.Tests;

public sealed class Task12CostSnapshotUiTests(WbsUiFixture fixture) : IClassFixture<WbsUiFixture>
{
    [Fact]
    public async Task DirectorClientApprovesOnlyFrozenSummaryAndClientDownloadRechecksScope()
    {
        var marker = $"Secret-{Guid.NewGuid():N}";
        await using (var db = fixture.OpenDb())
        {
            var manager = await db.Users.SingleAsync(x => x.Email == fixture.Emails[RoleNames.ProjectManager]);
            var director = await db.Users.SingleAsync(x => x.Email == fixture.Emails[RoleNames.ProjectDirector]);
            var role = await db.Roles.SingleAsync(x => x.Name == RoleNames.ClientRepresentative);
            db.UserRoles.Add(new IdentityUserRole<string> { UserId = director.Id, RoleId = role.Id });
            db.ProjectExpenses.AddRange(
                new ProjectExpense { ProjectId = fixture.ActiveId, RecordedById = manager.Id,
                    Category = "Other", Description = marker, Amount = 123m,
                    ExpenseDate = new DateTime(2031, 3, 2), Status = ExpenseStatus.Confirmed },
                new ProjectExpense { ProjectId = fixture.ActiveId, RecordedById = manager.Id,
                    Category = "Draft", Description = marker + "-draft", Amount = 9999m,
                    ExpenseDate = new DateTime(2031, 3, 2), Status = ExpenseStatus.Draft });
            await db.SaveChangesAsync();
        }
        await using var managerContext = await fixture.Browser.NewContextAsync();
        var managerPage = await fixture.LoginAsync(managerContext, RoleNames.ProjectManager);
        await managerPage.GotoAsync($"{fixture.BaseUrl}/CostSnapshot");
        await managerPage.Locator("#ProjectIds").SelectOptionAsync([fixture.ActiveId.ToString()]);
        await managerPage.Locator("#StartDate").FillAsync("2031-03-01");
        await managerPage.Locator("#EndDate").FillAsync("2031-03-03");
        await managerPage.GetByRole(AriaRole.Button, new() { Name = "Chốt báo cáo chi phí" }).ClickAsync();
        Assert.Contains("/CostSnapshot/Details/", managerPage.Url);
        var id = managerPage.Url.Split('/').Last();
        Assert.Contains(marker, await managerPage.Locator("main").InnerTextAsync());
        var detail = $"{fixture.BaseUrl}/CostSnapshot/Details/{id}";
        var download = $"{fixture.BaseUrl}/CostSnapshot/Download/{id}?format=xlsx";
        await using var clientContext = await fixture.Browser.NewContextAsync();
        await fixture.LoginAsync(clientContext, RoleNames.ClientRepresentative);
        Assert.Equal(404, (await clientContext.APIRequest.GetAsync(detail)).Status);
        Assert.Equal(404, (await clientContext.APIRequest.GetAsync(download)).Status);
        await using var directorContext = await fixture.Browser.NewContextAsync();
        var directorPage = await fixture.LoginAsync(directorContext, RoleNames.ProjectDirector);
        await directorPage.GotoAsync(detail);
        var hidden = await directorPage.Locator("main").InnerTextAsync();
        Assert.DoesNotContain(marker, hidden);
        Assert.DoesNotContain("123.00", hidden);
        Assert.Equal(0, await directorPage.Locator(".table-search-bar").CountAsync());
        var hiddenExport = await directorContext.APIRequest.GetAsync(download);
        Assert.Equal(200, hiddenExport.Status);
        using (var workbook = new XLWorkbook(new MemoryStream(await hiddenExport.BodyAsync())))
        {
            var cells = workbook.Worksheet("Chi phi").CellsUsed().Select(x => x.GetString()).ToArray();
            Assert.DoesNotContain(cells, cell => cell.Contains(marker) || cell.Contains("123") || cell.Contains("Ghi nhận"));
        }
        await directorPage.GotoAsync($"{fixture.BaseUrl}/CostSnapshot/Preview/{id}");
        var preview = await directorPage.Locator("main").InnerTextAsync();
        Assert.DoesNotContain(marker, preview);
        Assert.Contains("123", preview);
        await directorPage.GetByRole(AriaRole.Button, new() { Name = "Công bố cho khách hàng" }).ClickAsync();
        var published = await clientContext.APIRequest.GetAsync(detail);
        Assert.Equal(200, published.Status);
        var text = await published.TextAsync();
        Assert.Contains("123", text);
        Assert.DoesNotContain(marker, text);
        var response = await clientContext.APIRequest.GetAsync(download);
        Assert.Equal(200, response.Status);
        using (var workbook = new XLWorkbook(new MemoryStream(await response.BodyAsync())))
        {
            var sheet = workbook.Worksheet("Chi phi");
            Assert.Equal(123m, sheet.Cell(6, 2).GetValue<decimal>());
            Assert.DoesNotContain(sheet.CellsUsed(), cell => cell.GetString().Contains(marker) || cell.GetString().Contains("Ghi nhận"));
        }
        var pdf = await clientContext.APIRequest.GetAsync($"{fixture.BaseUrl}/CostSnapshot/Download/{id}?format=pdf");
        Assert.Equal(200, pdf.Status);
        Assert.Equal("%PDF-", System.Text.Encoding.ASCII.GetString(await pdf.BodyAsync(), 0, 5));
        await using (var db = fixture.OpenDb())
        {
            var client = await db.Users.SingleAsync(x => x.Email == fixture.Emails[RoleNames.ClientRepresentative]);
            client.OrganizationName = "Outside client";
            await db.SaveChangesAsync();
        }
        Assert.Equal(404, (await clientContext.APIRequest.GetAsync(download)).Status);
    }
}
