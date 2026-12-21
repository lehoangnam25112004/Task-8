using ClosedXML.Excel;
using ConstructionProjectManagement.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using TaskEntity = ConstructionProjectManagement.Models.Task;
using Task = System.Threading.Tasks.Task;

namespace WbsUi.Tests;

public sealed class Task12ProgressReportUiTests(WbsUiFixture fixture) : IClassFixture<WbsUiFixture>
{
    [Fact]
    public async Task CancelledTabKeepsItsFiltersPaginationAndReturnUrl()
    {
        var marker = "CANCELLED-TAB-" + Guid.NewGuid().ToString("N");
        var wbsCode = "RPT-" + Guid.NewGuid().ToString("N");
        await using (var db = fixture.OpenDb())
        {
            var workItem = new WorkItem
            {
                ProjectId = fixture.ActiveId, ProjectPhaseId = fixture.PhaseId,
                WbsCode = wbsCode, Name = "Report WBS " + marker, SequenceOrder = 1, Level = 1
            };
            db.WorkItems.Add(workItem);
            await db.SaveChangesAsync();
            for (var index = 0; index < 25; index++)
            {
                var task = NewTask($"{marker}-{index:D2}");
                task.Status = ConstructionProjectManagement.Models.TaskStatus.Cancelled;
                if (index < 24) task.WorkItemId = workItem.Id;
                if (index == 0) task.ActualStartDate = new DateTime(2026, 3, 2, 7, 8, 9);
                if (index == 24) task.PercentComplete = 100;
                db.Tasks.Add(task);
            }
            await db.SaveChangesAsync();
        }

        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, RoleNames.Admin);
        var returnUrl = $"/ProgressReport?listProjectId={fixture.ActiveId}&keyword=kept";
        await page.GotoAsync($"{fixture.BaseUrl}/ProgressReport/Details?ProjectId={fixture.ActiveId}" +
            $"&StartDate=2026-03-01&EndDate=2026-03-03&activeKeyword=other-tab&returnUrl={Uri.EscapeDataString(returnUrl)}#cancelled-tasks");
        Assert.True(await page.Locator("#cancelled-tasks").IsVisibleAsync());
        Assert.False(await page.Locator("#active-tasks").IsVisibleAsync());
        Assert.Equal(1, await page.Locator("[data-report-panel]:visible").CountAsync());
        Assert.Equal("Công việc đã hủy", (await page.Locator("#cancelled-tasks-tab").InnerTextAsync()).Trim());
        Assert.Equal("2026-03-02 07:08:09", await page.Locator("#cancelled-tasks time").First.GetAttributeAsync("title"));
        Assert.Equal(returnUrl, await page.GetByRole(AriaRole.Link, new() { Name = "Quay lại" }).GetAttributeAsync("href"));
        Assert.True(await page.Locator("main .btn").EvaluateAllAsync<bool>(@"elements => elements.every(element =>
            element.classList.contains('text-white') && element.classList.contains('w-auto') &&
            ![...element.classList].some(name => name.startsWith('btn-outline-')))"));

        await page.EvaluateAsync(@"() => {
            window.reportRequests = 0;
            const original = window.fetch;
            window.fetch = (...args) => { window.reportRequests++; return original(...args); };
        }");
        var date = page.Locator("#EndDate-cancelledPage");
        await date.DispatchEventAsync("input");
        await page.WaitForTimeoutAsync(350);
        Assert.Equal(0, await page.EvaluateAsync<int>("() => window.reportRequests"));
        Assert.False(await page.Locator("#cancelled-tasks .table-responsive").EvaluateAsync<bool>("element => element.inert"));
        await date.FillAsync("2026-03-04");
        await page.Locator("#cancelled-tasks button[type=submit]").ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("EndDate=2026-03-04") && url.EndsWith("#cancelled-tasks"));
        Assert.Contains("endDate=2026-03-04", await page.GetByRole(AriaRole.Link, new() { Name = "Xuất XLSX" }).GetAttributeAsync("href"), StringComparison.OrdinalIgnoreCase);
        var search = page.Locator("#table-search-cancelledPage");
        await search.FillAsync(marker);
        await search.PressAsync("Enter");
        await page.WaitForURLAsync(url => url.Contains("cancelledKeyword=" + marker));
        Assert.Contains("trên tổng 25 mục", await page.Locator("#cancelled-tasks .table-pagination").InnerTextAsync());
        await page.Locator("#cancelled-tasks .table-pagination").GetByRole(AriaRole.Link, new() { Name = "2", Exact = true }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("cancelledPage=2") && url.EndsWith("#cancelled-tasks"));
        Assert.Contains("Hiển thị 21–25", await page.Locator("#cancelled-tasks .table-pagination").InnerTextAsync());
        Assert.Contains("activeKeyword=other-tab", page.Url);
        await search.FillAsync(marker + "-00");
        await search.PressAsync("Enter");
        await page.WaitForURLAsync(url => url.Contains(marker + "-00") && !url.Contains("cancelledPage=2"));
        Assert.Contains("trên tổng 1 mục", await page.Locator("#cancelled-tasks .table-pagination").InnerTextAsync());
        await page.Locator("[data-report-filter-for='cancelled-tasks']").GetByRole(AriaRole.Link, new() { Name = "Xóa lọc" }).ClickAsync();
        await page.WaitForURLAsync(url => !url.Contains("cancelledKeyword=") && url.EndsWith("#cancelled-tasks"));
        Assert.True(await page.Locator("#cancelled-tasks").IsVisibleAsync());
        Assert.Contains("activeKeyword=other-tab", page.Url);
        Assert.Equal(returnUrl, await page.GetByRole(AriaRole.Link, new() { Name = "Quay lại" }).GetAttributeAsync("href"));
        Assert.Contains("EndDate=2026-03-04", page.Url);
        await page.Locator("#live-report-filters-cancelled-cancelledWbs").SelectOptionAsync(wbsCode);
        await page.Locator("#cancelled-tasks button[type=submit]").ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("cancelledWbs=" + wbsCode));
        Assert.Contains(marker + "-00", await page.Locator("#cancelled-tasks tbody").InnerTextAsync());
        Assert.DoesNotContain(marker + "-24", await page.Locator("#cancelled-tasks tbody").InnerTextAsync());
        await page.Locator("#live-report-filters-cancelled-cancelledWbs").SelectOptionAsync("__without_wbs__");
        await page.Locator("#cancelled-tasks button[type=submit]").ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("cancelledWbs=__without_wbs__"));
        Assert.Contains(marker + "-24", await page.Locator("#cancelled-tasks tbody").InnerTextAsync());
        Assert.DoesNotContain(marker + "-00", await page.Locator("#cancelled-tasks tbody").InnerTextAsync());
        await page.Locator("#live-report-filters-cancelled-cancelledCompletion").SelectOptionAsync("complete");
        await page.Locator("#cancelled-tasks button[type=submit]").ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("cancelledCompletion=complete"));
        Assert.Contains(marker + "-24", await page.Locator("#cancelled-tasks tbody").InnerTextAsync());
        Assert.Contains("trên tổng 1 mục", await page.Locator("#cancelled-tasks .table-pagination").InnerTextAsync());
        await page.Locator("#active-tasks-tab").ClickAsync();
        Assert.Equal("other-tab", await page.Locator("#table-search-activePage").InputValueAsync());
        await page.Locator("#cancelled-tasks-tab").ClickAsync();
        Assert.Equal("complete", await page.Locator("#live-report-filters-cancelled-cancelledCompletion").InputValueAsync());
        await page.Locator("#cancelled-tasks .table-search-reset").ClickAsync();
        await page.WaitForURLAsync(url => !url.Contains("cancelledCompletion="));
        Assert.Contains("activeKeyword=other-tab", page.Url);
        Assert.Contains("EndDate=2026-03-04", page.Url);
    }

    [Fact]
    public async Task RapidSearchesInDifferentTabsRetainBothValues()
    {
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, RoleNames.Admin);
        await page.GotoAsync($"{fixture.BaseUrl}/ProgressReport/Details?ProjectId={fixture.ActiveId}&StartDate=2026-03-01&EndDate=2026-03-03");
        await page.Locator("#table-search-activePage").FillAsync("active-fast");
        await page.Locator("#cancelled-tasks-tab").ClickAsync();
        await page.Locator("#table-search-cancelledPage").FillAsync("cancelled-fast");
        await page.Locator("#table-search-cancelledPage").PressAsync("Enter");
        await page.WaitForURLAsync(url => url.Contains("cancelledKeyword=cancelled-fast"));
        Assert.DoesNotContain("activeKeyword=active-fast", page.Url);
        await page.Locator("#active-tasks-tab").ClickAsync();
        Assert.Equal("active-fast", await page.Locator("#table-search-activePage").InputValueAsync());
        await page.Locator("#cancelled-tasks-tab").ClickAsync();
        Assert.Equal("cancelled-fast", await page.Locator("#table-search-cancelledPage").InputValueAsync());
    }

    [Fact]
    public async Task SearchWaitsForSubmitWithoutReloadAndReportsRefreshFailures()
    {
        var marker = "DEBOUNCE-" + Guid.NewGuid().ToString("N");
        await using (var db = fixture.OpenDb())
        {
            db.Tasks.AddRange(NewTask(marker + "-first"), NewTask(marker + "-last"));
            await db.SaveChangesAsync();
        }
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, RoleNames.Admin);
        await page.GotoAsync($"{fixture.BaseUrl}/ProgressReport?ProjectId={fixture.ActiveId}&StartDate=2026-03-01&EndDate=2026-03-03");
        await page.EvaluateAsync(@"() => {
            window.reportRequests = 0;
            window.reportDocumentMarker = 'unchanged';
            window.originalReportFetch = window.fetch;
            window.fetch = (...args) => { window.reportRequests++; return window.originalReportFetch(...args); };
        }");
        var search = page.Locator("#table-search-activePage");
        await search.FillAsync(marker + "-first");
        await page.WaitForTimeoutAsync(400);
        Assert.Equal(0, await page.EvaluateAsync<int>("() => window.reportRequests"));
        await search.FillAsync(marker + "-last");
        await search.PressAsync("Enter");
        await page.WaitForURLAsync(url => url.Contains(marker + "-last"));
        Assert.Equal(1, await page.EvaluateAsync<int>("() => window.reportRequests"));
        Assert.Equal("unchanged", await page.EvaluateAsync<string>("() => window.reportDocumentMarker"));
        Assert.Contains(marker + "-last", await page.Locator("tbody").First.InnerTextAsync());
        Assert.DoesNotContain(marker + "-first", await page.Locator("tbody").First.InnerTextAsync());
        Assert.True(await search.EvaluateAsync<bool>("element => document.activeElement === element"));

        await page.EvaluateAsync("() => { window.fetch = async () => new Response('', { status: 503 }); }");
        await search.FillAsync(marker + "-failure");
        await search.PressAsync("Enter");
        await page.Locator("#report-refresh-error").WaitForAsync(new() { State = WaitForSelectorState.Visible });
        Assert.Contains("HTTP 503", await page.Locator("#report-refresh-error").InnerTextAsync());
        Assert.Contains(marker + "-last", page.Url);
        Assert.True(await page.Locator(".table-responsive").First.EvaluateAsync<bool>("element => element.inert"));
        await page.EvaluateAsync("() => { window.fetch = window.originalReportFetch; }");
        await search.PressAsync("Enter");
        await page.WaitForURLAsync(url => url.Contains(marker + "-failure"));
        Assert.False(await page.Locator("#report-refresh-error").IsVisibleAsync());
    }

    [Fact]
    public async Task ProgressReport_SearchesAndPagesWithinSelectedProjectAndPeriod()
    {
        var marker = "REPORT-PAGING-" + Guid.NewGuid().ToString("N");
        await using (var db = fixture.OpenDb())
        {
            for (var index = 0; index < 25; index++)
                db.Tasks.Add(NewTask($"{marker}-{index:D2}"));
            await db.SaveChangesAsync();
        }

        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, RoleNames.Admin);
        await page.GotoAsync($"{fixture.BaseUrl}/ProgressReport?ProjectId={fixture.ActiveId}&StartDate=2026-03-01&EndDate=2026-03-03&activeKeyword={marker}");
        Assert.Contains("Hiển thị 1–20 trên tổng 25 mục", await page.Locator(".table-pagination").First.InnerTextAsync());
        await page.Locator(".table-pagination").First.GetByRole(Microsoft.Playwright.AriaRole.Link, new() { Name = "2", Exact = true }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("activePage=2"));
        Assert.Contains("Hiển thị 21–25 trên tổng 25 mục", await page.Locator(".table-pagination").First.InnerTextAsync());
        Assert.Contains($"ProjectId={fixture.ActiveId}", page.Url);
        Assert.Contains("activeKeyword=" + marker, page.Url);
        Assert.Contains("StartDate=2026-03-01", page.Url);
        await page.Locator("#table-search-activePage").FillAsync(marker + "-00");
        await page.Locator("#table-search-activePage").PressAsync("Enter");
        await page.WaitForURLAsync(url => url.Contains(marker + "-00") && !url.Contains("activePage=2"));
        Assert.Contains("trên tổng 1 mục", await page.Locator(".table-pagination").First.InnerTextAsync());
        Assert.DoesNotContain("activePage=2", page.Url);
    }

    [Fact]
    public async Task ProgressDirectUrlHonorsRolesClientHybridAndProjectScope()
    {
        var marker = Guid.NewGuid().ToString("N");
        var assignedName = $"Assigned-{marker}";
        var materialName = $"Material-{marker}";
        var generalName = $"General-{marker}";
        await using (var db = fixture.OpenDb())
        {
            var worker = await db.Users.SingleAsync(x => x.Email == fixture.Emails[RoleNames.Worker]);
            var hybrid = await db.Users.SingleAsync(x => x.Email == fixture.Emails["Mismatch"]);
            hybrid.OrganizationName = "Client A";
            var workerRole = await db.Roles.SingleAsync(x => x.Name == RoleNames.Worker);
            db.UserRoles.Add(new IdentityUserRole<string> { UserId = hybrid.Id, RoleId = workerRole.Id });
            var assigned = NewTask(assignedName);
            assigned.Assignments.Add(new TaskAssignment { UserId = worker.Id });
            assigned.Assignments.Add(new TaskAssignment { UserId = hybrid.Id });
            var material = NewTask(materialName);
            db.Tasks.AddRange(assigned, material, NewTask(generalName));
            await db.SaveChangesAsync();
            var ms = await db.Users.SingleAsync(x => x.Email == fixture.Emails[RoleNames.MaterialsStaff]);
            db.MaterialRequests.Add(new MaterialRequest { ProjectId = fixture.ActiveId, TaskId = material.Id, RequestedById = ms.Id });
            await db.SaveChangesAsync();
        }

        var url = $"{fixture.BaseUrl}/ProgressReport?ProjectId={fixture.ActiveId}&StartDate=2026-03-01&EndDate=2026-03-03&activeKeyword={marker}";
        foreach (var role in RoleNames.All)
        {
            await using var context = await fixture.Browser.NewContextAsync();
            await fixture.LoginAsync(context, role);
            var response = await context.APIRequest.GetAsync(url, new() { MaxRedirects = 0 });
            Assert.Equal(role == RoleNames.ClientRepresentative ? 302 : 200, response.Status);
            if (response.Status == 200)
            {
                var html = await response.TextAsync();
                Assert.Equal(role != RoleNames.MaterialsStaff, html.Contains(assignedName));
                Assert.Equal(role != RoleNames.Worker, html.Contains(materialName));
                Assert.Equal(role is not (RoleNames.Worker or RoleNames.MaterialsStaff), html.Contains(generalName));
                Assert.Equal(role != RoleNames.Worker, html.Contains("Xuất XLSX"));
                Assert.Equal(role != RoleNames.Worker, html.Contains("Xuất PDF"));
            }
            foreach (var format in new[] { "xlsx", "pdf" })
            {
                var download = await context.APIRequest.GetAsync(
                    $"{fixture.BaseUrl}/ProgressReport/Download?ProjectId={fixture.ActiveId}&StartDate=2026-03-01&EndDate=2026-03-03&format={format}",
                    new() { MaxRedirects = 0 });
                Assert.Equal(role is RoleNames.ClientRepresentative or RoleNames.Worker ? 404 : 200, download.Status);
                if (download.Status != 200) continue;
                Assert.Contains("tien-do-hien-hanh-", download.Headers["content-disposition"]);
                var body = await download.BodyAsync();
                if (format == "pdf") Assert.Equal("%PDF-", System.Text.Encoding.ASCII.GetString(body, 0, 5));
                else
                {
                    using var workbook = new XLWorkbook(new MemoryStream(body));
                    var titles = workbook.Worksheet("Tien do").Column(3).CellsUsed().Select(cell => cell.GetString()).ToArray();
                    Assert.Equal(role != RoleNames.MaterialsStaff, titles.Contains(assignedName));
                    Assert.Contains(materialName, titles);
                    Assert.Equal(role != RoleNames.MaterialsStaff, titles.Contains(generalName));
                }
            }
            var outside = await context.APIRequest.GetAsync(
                $"{fixture.BaseUrl}/ProgressReport?ProjectId={fixture.OutsideId}&StartDate=2026-03-01&EndDate=2026-03-03",
                new() { MaxRedirects = 0 });
            Assert.Equal(role == RoleNames.Admin ? 200 : role == RoleNames.ClientRepresentative ? 302 : 404, outside.Status);
            var outsideDownload = await context.APIRequest.GetAsync(
                $"{fixture.BaseUrl}/ProgressReport/Download?ProjectId={fixture.OutsideId}&StartDate=2026-03-01&EndDate=2026-03-03&format=xlsx",
                new() { MaxRedirects = 0 });
            Assert.Equal(role == RoleNames.Admin ? 200 : 404, outsideDownload.Status);
            if (role == RoleNames.ProjectManager)
            {
                var invalid = await context.APIRequest.GetAsync(
                    $"{fixture.BaseUrl}/ProgressReport/Download?ProjectId={fixture.ActiveId}&StartDate=2026-03-01&EndDate=2026-03-03&format=csv");
                Assert.Equal(400, invalid.Status);
                var invalidPeriod = await context.APIRequest.GetAsync(
                    $"{fixture.BaseUrl}/ProgressReport/Download?ProjectId={fixture.ActiveId}&StartDate=2026-03-03&EndDate=2026-03-01&format=xlsx");
                Assert.Equal(400, invalidPeriod.Status);
            }
        }
        await using var hybridContext = await fixture.Browser.NewContextAsync();
        await fixture.LoginAsync(hybridContext, "Mismatch");
        var hybridResponse = await hybridContext.APIRequest.GetAsync(url, new() { MaxRedirects = 0 });
        Assert.Equal(200, hybridResponse.Status);
        var hybridHtml = await hybridResponse.TextAsync();
        Assert.Contains(assignedName, hybridHtml);
        Assert.DoesNotContain(materialName, hybridHtml);
        Assert.DoesNotContain(generalName, hybridHtml);
    }

    private TaskEntity NewTask(string title) => new()
    {
        ProjectId = fixture.ActiveId, Title = title,
        PlannedStartDate = new DateTime(2026, 3, 1), PlannedEndDate = new DateTime(2026, 3, 3)
    };
}
