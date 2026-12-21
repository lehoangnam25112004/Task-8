using ClosedXML.Excel;
using ConstructionProjectManagement.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TaskEntity = ConstructionProjectManagement.Models.Task;
using Task = System.Threading.Tasks.Task;

namespace WbsUi.Tests;

public sealed class Task12QualityReportUiTests(WbsUiFixture fixture) : IClassFixture<WbsUiFixture>
{
    [Fact]
    public async Task InspectionTabFiltersAndPaginatesOneHistoryTable()
    {
        var marker = "INSPECTION-TAB-" + Guid.NewGuid().ToString("N");
        int firstTaskId;
        await using (var db = fixture.OpenDb())
        {
            var manager = await db.Users.SingleAsync(x => x.Email == fixture.Emails[RoleNames.ProjectManager]);
            var first = new TaskEntity { ProjectId = fixture.ActiveId, Title = marker + "-first",
                PlannedStartDate = new DateTime(2026, 3, 1), PlannedEndDate = new DateTime(2026, 3, 3) };
            var second = new TaskEntity { ProjectId = fixture.ActiveId, Title = marker + "-second",
                PlannedStartDate = new DateTime(2026, 3, 1), PlannedEndDate = new DateTime(2026, 3, 3) };
            db.Tasks.AddRange(first, second);
            await db.SaveChangesAsync();
            firstTaskId = first.Id;
            db.InspectionRequests.AddRange(
                new InspectionRequest { ProjectId = fixture.ActiveId, TaskId = first.Id, RequestedById = manager.Id,
                    RequestedAt = new DateTime(2026, 3, 2), Result = InspectionResult.Passed },
                new InspectionRequest { ProjectId = fixture.ActiveId, TaskId = second.Id, RequestedById = manager.Id,
                    RequestedAt = new DateTime(2026, 3, 2), Result = InspectionResult.Failed });
            await db.SaveChangesAsync();
        }

        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, RoleNames.ProjectManager);
        await page.GotoAsync($"{fixture.BaseUrl}/QualityReport/Details?ProjectId={fixture.ActiveId}&StartDate=2026-03-01&EndDate=2026-03-03#report-inspections");
        Assert.True(await page.Locator("#report-inspections").IsVisibleAsync());
        var groups = page.Locator("#report-inspections");
        Assert.Equal(1, await groups.Locator("table").CountAsync());
        Assert.Equal(1, await groups.Locator(".table-pagination").CountAsync());
        Assert.Contains(marker + "-first", await groups.InnerTextAsync());
        Assert.Contains(marker + "-second", await groups.InnerTextAsync());
        var search = page.Locator("#table-search-inspectionGroupPage");
        await search.FillAsync(marker + "-first");
        await search.PressAsync("Enter");
        await page.WaitForURLAsync(url => url.Contains("inspectionGroupKeyword=") && url.EndsWith("#report-inspections"));
        Assert.Contains(marker + "-first", await groups.Locator("tbody").InnerTextAsync());
        Assert.DoesNotContain(marker + "-second", await groups.Locator("tbody").InnerTextAsync());
        await page.Locator("#live-report-filters-inspections-inspectionResult").SelectOptionAsync("Passed");
        await groups.GetByRole(Microsoft.Playwright.AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("inspectionResult=Passed") && url.EndsWith("#report-inspections"));
        Assert.Contains("inspectionGroupKeyword=", page.Url);
        Assert.Contains(marker + "-first", await groups.Locator("tbody").InnerTextAsync());
        await page.Locator("#report-incidents-tab").ClickAsync();
        await page.Locator("#table-search-incidentPage").FillAsync("incident-independent");
        await page.Locator("#table-search-incidentPage").PressAsync("Enter");
        await page.WaitForURLAsync(url => url.Contains("incidentKeyword=incident-independent"));
        await page.Locator("#report-inspections-tab").ClickAsync();
        Assert.Equal("Passed", await page.Locator("#live-report-filters-inspections-inspectionResult").InputValueAsync());
        await groups.Locator(".table-search-reset").ClickAsync();
        await page.WaitForURLAsync(url => !url.Contains("inspectionResult=") && !url.Contains("inspectionGroupKeyword="));
        Assert.Contains("incidentKeyword=incident-independent", page.Url);
        await page.GotoAsync($"{fixture.BaseUrl}/QualityReport/Details?ProjectId={fixture.ActiveId}&StartDate=2026-03-01&EndDate=2026-03-03#inspection-{firstTaskId}");
        Assert.True(await page.Locator("#report-inspections").IsVisibleAsync());
        await page.Locator("#EndDate-inspectionGroupPage").FillAsync("2026-03-04");
        await page.Locator("#report-inspections button[type=submit]").ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("EndDate=2026-03-04"));
        Assert.Contains("endDate=2026-03-04", await page.GetByRole(Microsoft.Playwright.AriaRole.Link,
            new() { Name = "Xuất XLSX" }).GetAttributeAsync("href"), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task QualityDirectUrlPreservesSourcePermissionsAndHidesUnauthorizedLatest()
    {
        var marker = Guid.NewGuid().ToString("N");
        var general = $"General-{marker}";
        var material = $"Material-{marker}";
        var rfiGeneral = $"RfiGeneral-{marker}";
        await using (var db = fixture.OpenDb())
        {
            var manager = await db.Users.SingleAsync(x => x.Email == fixture.Emails[RoleNames.ProjectManager]);
            var worker = await db.Users.SingleAsync(x => x.Email == fixture.Emails[RoleNames.Worker]);
            var hybrid = await db.Users.SingleAsync(x => x.Email == fixture.Emails["Mismatch"]);
            hybrid.OrganizationName = "Client A";
            var msRole = await db.Roles.SingleAsync(x => x.Name == RoleNames.MaterialsStaff);
            db.UserRoles.Add(new IdentityUserRole<string> { UserId = hybrid.Id, RoleId = msRole.Id });
            var task = new TaskEntity { ProjectId = fixture.ActiveId, Title = $"Task-{marker}",
                PlannedStartDate = new DateTime(2026, 3, 1), PlannedEndDate = new DateTime(2026, 3, 3),
                Assignments = [new TaskAssignment { UserId = worker.Id }] };
            db.Tasks.Add(task);
            await db.SaveChangesAsync();
            db.Incidents.AddRange(
                new Incident { ProjectId = fixture.ActiveId, TaskId = task.Id, Title = general, Description = "General",
                    ReportedById = manager.Id, Category = IncidentCategory.Other, CreatedAt = new DateTime(2026, 3, 2) },
                new Incident { ProjectId = fixture.ActiveId, Title = material, Description = "Materials",
                    ReportedById = manager.Id, Category = IncidentCategory.Materials, CreatedAt = new DateTime(2026, 3, 2) });
            db.RfiRequests.Add(new RfiRequest { ProjectId = fixture.ActiveId, Subject = rfiGeneral,
                Question = "Q", CreatedById = manager.Id, CreatedAt = new DateTime(2026, 3, 2) });
            db.InspectionRequests.AddRange(
                new InspectionRequest { ProjectId = fixture.ActiveId, TaskId = task.Id, RequestedById = manager.Id,
                    RequestedAt = new DateTime(2026, 3, 2), Result = InspectionResult.Passed, IsMaterialsRelated = true },
                new InspectionRequest { ProjectId = fixture.ActiveId, TaskId = task.Id, RequestedById = manager.Id,
                    RequestedAt = new DateTime(2026, 3, 4), Result = InspectionResult.Failed, IsMaterialsRelated = false });
            await db.SaveChangesAsync();
        }
        var url = $"{fixture.BaseUrl}/QualityReport?ProjectId={fixture.ActiveId}&StartDate=2026-03-01&EndDate=2026-03-03&incidentKeyword={marker}&rfiKeyword={marker}";
        foreach (var role in RoleNames.All)
        {
            await using var context = await fixture.Browser.NewContextAsync();
            await fixture.LoginAsync(context, role);
            var response = await context.APIRequest.GetAsync(url, new() { MaxRedirects = 0 });
            Assert.Equal(role == RoleNames.ClientRepresentative ? 302 : 200, response.Status);
            if (response.Status == 200)
            {
                var html = await response.TextAsync();
                Assert.Equal(role != RoleNames.MaterialsStaff, html.Contains(general));
                Assert.Equal(role != RoleNames.Worker, html.Contains(material));
                Assert.Equal(role is not (RoleNames.Worker or RoleNames.MaterialsStaff), html.Contains(rfiGeneral));
                Assert.Equal(role != RoleNames.Worker, html.Contains("Xuất XLSX"));
                Assert.Equal(role != RoleNames.Worker, html.Contains("Xuất PDF"));
                if (role == RoleNames.MaterialsStaff)
                {
                    Assert.Contains("Không thể hiển thị theo quyền", html);
                    Assert.DoesNotContain("Không đạt", System.Net.WebUtility.HtmlDecode(html));
                }
            }
            foreach (var format in new[] { "xlsx", "pdf" })
            {
                var download = await context.APIRequest.GetAsync(
                    $"{fixture.BaseUrl}/QualityReport/Download?ProjectId={fixture.ActiveId}&StartDate=2026-03-01&EndDate=2026-03-03&format={format}",
                    new() { MaxRedirects = 0 });
                Assert.Equal(role is RoleNames.ClientRepresentative or RoleNames.Worker ? 404 : 200, download.Status);
                if (download.Status != 200) continue;
                Assert.Contains("chat-luong-hien-hanh-", download.Headers["content-disposition"]);
                var body = await download.BodyAsync();
                if (format == "pdf") Assert.Equal("%PDF-", System.Text.Encoding.ASCII.GetString(body, 0, 5));
                else
                {
                    using var workbook = new XLWorkbook(new MemoryStream(body));
                    var sheet = workbook.Worksheet("Chat luong");
                    var values = sheet.CellsUsed().Select(cell => cell.GetString()).ToArray();
                    Assert.Contains(material, values);
                    Assert.Equal(role != RoleNames.MaterialsStaff, values.Contains(general));
                    Assert.Equal(role != RoleNames.MaterialsStaff, values.Contains(rfiGeneral));
                    if (role == RoleNames.MaterialsStaff)
                    {
                        Assert.Contains("Không thể hiển thị theo quyền", values);
                        Assert.DoesNotContain("Không đạt", values);
                    }
                }
            }
            var outside = await context.APIRequest.GetAsync(
                $"{fixture.BaseUrl}/QualityReport/Download?ProjectId={fixture.OutsideId}&StartDate=2026-03-01&EndDate=2026-03-03&format=xlsx",
                new() { MaxRedirects = 0 });
            Assert.Equal(role == RoleNames.Admin ? 200 : 404, outside.Status);
            if (role == RoleNames.ProjectManager)
            {
                var invalid = await context.APIRequest.GetAsync(
                    $"{fixture.BaseUrl}/QualityReport/Download?ProjectId={fixture.ActiveId}&StartDate=2026-03-01&EndDate=2026-03-03&format=csv");
                Assert.Equal(400, invalid.Status);
                var invalidPeriod = await context.APIRequest.GetAsync(
                    $"{fixture.BaseUrl}/QualityReport/Download?ProjectId={fixture.ActiveId}&StartDate=2026-03-03&EndDate=2026-03-01&format=xlsx");
                Assert.Equal(400, invalidPeriod.Status);
            }
        }
        await using var hybridContext = await fixture.Browser.NewContextAsync();
        await fixture.LoginAsync(hybridContext, "Mismatch");
        var hybridResponse = await hybridContext.APIRequest.GetAsync(url, new() { MaxRedirects = 0 });
        Assert.Equal(200, hybridResponse.Status);
        var hybridHtml = await hybridResponse.TextAsync();
        Assert.Contains(material, hybridHtml);
        Assert.DoesNotContain(general, hybridHtml);
        Assert.DoesNotContain(rfiGeneral, hybridHtml);
        Assert.Contains("Không thể hiển thị theo quyền", hybridHtml);
    }
}
