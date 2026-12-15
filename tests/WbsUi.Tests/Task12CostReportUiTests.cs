using ConstructionProjectManagement.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Task = System.Threading.Tasks.Task;

namespace WbsUi.Tests;

public sealed class Task12CostReportUiTests(WbsUiFixture fixture) : IClassFixture<WbsUiFixture>
{
    [Fact]
    public async Task CostReportDirectUrlChecksEightRolesAndProjectScope()
    {
        foreach (var role in RoleNames.All)
        {
            await using var context = await fixture.Browser.NewContextAsync();
            await fixture.LoginAsync(context, role);
            var url = $"{fixture.BaseUrl}/CostReport?ProjectId={fixture.ActiveId}&StartDate=2026-03-01&EndDate=2026-03-03";
            var response = await context.APIRequest.GetAsync(url, new() { MaxRedirects = 0 });
            Assert.Equal(role is RoleNames.Admin or RoleNames.ProjectDirector or RoleNames.ProjectManager ? 200 : 302, response.Status);
            foreach (var format in new[] { "xlsx", "pdf" })
            {
                var download = await context.APIRequest.GetAsync(
                    $"{fixture.BaseUrl}/CostReport/DownloadMaintenance?ProjectId={fixture.ActiveId}&StartDate=2026-03-01&EndDate=2026-03-03&format={format}",
                    new() { MaxRedirects = 0 });
                Assert.Equal(role is RoleNames.Admin or RoleNames.ProjectDirector or RoleNames.ProjectManager ? 200 : 404, download.Status);
            }
            var outside = await context.APIRequest.GetAsync(
                $"{fixture.BaseUrl}/CostReport?ProjectId={fixture.OutsideId}&StartDate=2026-03-01&EndDate=2026-03-03",
                new() { MaxRedirects = 0 });
            Assert.Equal(role == RoleNames.Admin ? 200 : role is RoleNames.ProjectDirector or RoleNames.ProjectManager ? 404 : 302, outside.Status);
        }
        await using (var db = fixture.OpenDb())
        {
            var manager = await db.Users.SingleAsync(x => x.Email == fixture.Emails[RoleNames.ProjectManager]);
            var clientRole = await db.Roles.SingleAsync(x => x.Name == RoleNames.ClientRepresentative);
            db.UserRoles.Add(new IdentityUserRole<string> { UserId = manager.Id, RoleId = clientRole.Id });
            await db.SaveChangesAsync();
        }
        await using var hybrid = await fixture.Browser.NewContextAsync();
        await fixture.LoginAsync(hybrid, RoleNames.ProjectManager);
        var denied = await hybrid.APIRequest.GetAsync(
            $"{fixture.BaseUrl}/CostReport?ProjectId={fixture.ActiveId}&StartDate=2026-03-01&EndDate=2026-03-03",
            new() { MaxRedirects = 0 });
        Assert.Equal(302, denied.Status);
        var hybridDownload = await hybrid.APIRequest.GetAsync(
            $"{fixture.BaseUrl}/CostReport/DownloadMaintenance?ProjectId={fixture.ActiveId}&StartDate=2026-03-01&EndDate=2026-03-03&format=xlsx");
        Assert.Equal(404, hybridDownload.Status);
    }

    [Fact]
    public async Task ReportShowsInclusiveEndDateAndUnknownVarianceWithoutBaseline()
    {
        var marker = $"Report-{Guid.NewGuid():N}";
        await using (var db = fixture.OpenDb())
        {
            var manager = await db.Users.SingleAsync(x => x.Email == fixture.Emails[RoleNames.ProjectManager]);
            db.ProjectExpenses.Add(new ProjectExpense
            {
                ProjectId = fixture.ActiveId, RecordedById = manager.Id, Category = "Legacy",
                Description = marker, ExpenseDate = new DateTime(2026, 3, 3), Amount = 20.25m
            });
            await db.SaveChangesAsync();
        }
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, RoleNames.ProjectDirector);
        var response = await page.GotoAsync(
            $"{fixture.BaseUrl}/CostReport?ProjectId={fixture.ActiveId}&StartDate=2026-03-01&EndDate=2026-03-03&expenseKeyword={marker}");
        Assert.Equal(200, response!.Status);
        var content = await page.Locator("main").InnerTextAsync();
        Assert.Contains(marker, content);
        Assert.Contains("chênh lệch không xác định", content);
        Assert.DoesNotContain("Phân bổ dự toán cả cây", content);
    }

    [Fact]
    public async Task MaintenanceReferenceIsShownSeparatelyOnlyToFinancialRoles()
    {
        var marker = $"Maintenance-{Guid.NewGuid():N}";
        await using (var db = fixture.OpenDb())
        {
            var equipment = new Equipment { EquipmentCode = $"EQ-{Guid.NewGuid():N}", Name = marker };
            db.Equipment.Add(equipment);
            await db.SaveChangesAsync();
            db.EquipmentMaintenanceLogs.Add(new EquipmentMaintenanceLog
            {
                EquipmentId = equipment.Id, ProjectId = fixture.ActiveId, MaintenanceType = "Repair",
                PerformedAt = new DateTime(2026, 3, 3, 23, 59, 59), Cost = 72.25m
            });
            await db.SaveChangesAsync();
        }
        var url = $"{fixture.BaseUrl}/CostReport?ProjectId={fixture.ActiveId}&StartDate=2026-03-01&EndDate=2026-03-03&maintenanceKeyword={marker}";
        await using var directorContext = await fixture.Browser.NewContextAsync();
        var director = await fixture.LoginAsync(directorContext, RoleNames.ProjectDirector);
        Assert.Equal(200, (await director.GotoAsync(url))!.Status);
        var content = await director.Locator("main").InnerTextAsync();
        Assert.Contains(marker, content);
        Assert.Contains("không cộng vào chi phí ghi nhận", content);
        Assert.Contains("tiền tệ dự án", content);
        await using var workerContext = await fixture.Browser.NewContextAsync();
        await fixture.LoginAsync(workerContext, RoleNames.Worker);
        var denied = await workerContext.APIRequest.GetAsync(url, new() { MaxRedirects = 0 });
        Assert.Equal(302, denied.Status);
        Assert.DoesNotContain(marker, await denied.TextAsync());
    }
}
