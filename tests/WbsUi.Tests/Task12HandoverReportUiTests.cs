using ConstructionProjectManagement.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using TaskEntity = ConstructionProjectManagement.Models.Task;
using Task = System.Threading.Tasks.Task;

namespace WbsUi.Tests;

public sealed class Task12HandoverReportUiTests(WbsUiFixture fixture) : IClassFixture<WbsUiFixture>
{
    [Fact]
    public async Task ReportListPreservesFiltersAndShowsProjectAndActions()
    {
        var marker = "REPORT-" + Guid.NewGuid().ToString("N");
        string projectLabel;
        await using (var db = fixture.OpenDb())
        {
            var manager = await db.Users.SingleAsync(x => x.Email == fixture.Emails[RoleNames.ProjectManager]);
            var project = await db.Projects.SingleAsync(x => x.Id == fixture.ActiveId);
            projectLabel = $"{project.ProjectCode} - {project.Name}";
            for (var i = 0; i < 22; i++)
                db.ProjectHandovers.Add(new ProjectHandover {
                    ProjectId = fixture.ActiveId, Title = $"{marker}-{i:D2}", HandedOverById = manager.Id,
                    ReceivedByName = "Receiver", HandoverType = HandoverType.InternalHandover,
                    Status = HandoverStatus.Draft, HandoverDate = new DateTime(2037, 4, 2),
                    Items = [new HandoverItem { ItemDescription = $"Scope-{marker}" }]
                });
            db.ProjectHandovers.AddRange(
                new ProjectHandover { ProjectId = fixture.ActiveId, Title = $"DEFAULT-A-{marker}", HandedOverById = manager.Id,
                    ReceivedByName = "Receiver", Status = HandoverStatus.Draft, HandoverDate = DateTime.UtcNow },
                new ProjectHandover { ProjectId = fixture.ReadOnlyProjects.Single(x => x.Name == "UI-ARCHIVED").ProjectId,
                    Title = $"DEFAULT-B-{marker}", HandedOverById = manager.Id, ReceivedByName = "Receiver",
                    Status = HandoverStatus.Draft, HandoverDate = DateTime.UtcNow },
                new ProjectHandover { ProjectId = fixture.ReadOnlyProjects.Single(x => x.Name == "UI-ARCHIVED").ProjectId,
                    Title = $"{marker}-ARCHIVE", HandedOverById = manager.Id, ReceivedByName = "Receiver",
                    Status = HandoverStatus.Draft, HandoverDate = new DateTime(2037, 4, 2) },
                new ProjectHandover { ProjectId = fixture.OutsideId, Title = $"HIDDEN-{marker}", HandedOverById = manager.Id,
                    ReceivedByName = "Receiver", Status = HandoverStatus.Draft, HandoverDate = DateTime.UtcNow });
            await db.SaveChangesAsync();
        }

        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, RoleNames.ProjectManager);
        var url = $"{fixture.BaseUrl}/HandoverReport?ProjectId={fixture.ActiveId}&StartDate=2037-04-01&EndDate=2037-04-03&keyword={marker}";
        await page.GotoAsync($"{fixture.BaseUrl}/HandoverReport");
        var defaultRows = await page.Locator("#report-list-data").InnerTextAsync();
        Assert.Contains($"DEFAULT-A-{marker}", defaultRows);
        Assert.Contains($"DEFAULT-B-{marker}", defaultRows);
        Assert.DoesNotContain($"HIDDEN-{marker}", defaultRows);
        Assert.Equal(1, await page.Locator("#report-list-data table").CountAsync());
        Assert.Equal(0, await page.Locator("#report-export-actions a").CountAsync());
        Assert.Contains("Chọn một dự án để xuất", await page.Locator("#report-state-note").InnerTextAsync());
        await page.Locator(".quality-search-controls input").FillAsync($"DEFAULT-B-{marker}");
        await page.WaitForURLAsync(target => target.Contains($"keyword=DEFAULT-B-{marker}", StringComparison.OrdinalIgnoreCase));
        Assert.Contains($"DEFAULT-B-{marker}", await page.Locator("#report-list-data").InnerTextAsync());
        Assert.DoesNotContain($"DEFAULT-A-{marker}", await page.Locator("#report-list-data").InnerTextAsync());
        await page.Locator(".quality-search-controls input").FillAsync("UI-ARCHIVED");
        await page.WaitForURLAsync(target => target.Contains("keyword=UI-ARCHIVED", StringComparison.OrdinalIgnoreCase));
        Assert.Contains($"DEFAULT-B-{marker}", await page.Locator("#report-list-data").InnerTextAsync());
        Assert.DoesNotContain($"DEFAULT-A-{marker}", await page.Locator("#report-list-data").InnerTextAsync());
        var invalidProject = await context.APIRequest.GetAsync($"{fixture.BaseUrl}/HandoverReport?ProjectId=invalid");
        Assert.Contains("validation-summary-errors", await invalidProject.TextAsync());
        var allUrl = $"{fixture.BaseUrl}/HandoverReport?StartDate=2037-04-01&EndDate=2037-04-03&keyword={marker}";
        await page.GotoAsync(allUrl);
        Assert.Contains("23 mục", await page.Locator(".table-pagination").InnerTextAsync());
        await page.Locator(".table-pagination").GetByRole(AriaRole.Link, new() { Name = "2", Exact = true }).ClickAsync();
        Assert.Equal(3, await page.Locator("#report-list-data tbody tr").CountAsync());
        Assert.Contains($"{marker}-ARCHIVE", await page.Locator("#report-list-data").InnerTextAsync());
        Assert.Contains("UI-ARCHIVED", await page.Locator("#report-list-data").InnerTextAsync());
        Assert.Contains("page=2", page.Url, StringComparison.OrdinalIgnoreCase);
        await page.GotoAsync(url + "#handover-report-summary");
        Assert.Equal("Báo cáo bàn giao", (await page.Locator("h1").InnerTextAsync()).Trim());
        Assert.DoesNotContain("#handover-report", page.Url);
        var moduleTabs = page.Locator("nav.module-tabs");
        foreach (var label in new[] { "Phiếu bàn giao", "Báo cáo bàn giao", "Hoàn thành & Lưu trữ" })
            Assert.Equal(1, await moduleTabs.GetByRole(AriaRole.Link, new() { Name = label, Exact = true }).CountAsync());
        Assert.Equal("page", await moduleTabs.GetByRole(AriaRole.Link, new() { Name = "Báo cáo bàn giao", Exact = true }).GetAttributeAsync("aria-current"));
        var heading = await page.Locator("h1").BoundingBoxAsync();
        var export = await page.GetByRole(AriaRole.Link, new() { Name = "Xuất XLSX" }).BoundingBoxAsync();
        Assert.NotNull(heading);
        Assert.NotNull(export);
        Assert.True(export.X > heading.X + heading.Width);
        Assert.True(Math.Abs((export.Y + export.Height / 2) - (heading.Y + heading.Height / 2)) < 2);
        Assert.Equal(0, await page.GetByRole(AriaRole.Tab).CountAsync());
        Assert.Equal(1, await page.Locator("main table").CountAsync());
        Assert.Equal(new[] { "Phiếu bàn giao", "Dự án", "Ngày bàn giao", "Loại", "Trạng thái", "Thao tác" },
            await page.Locator("#report-list-data thead th").AllInnerTextsAsync());
        Assert.Contains(projectLabel, await page.Locator("#report-list-data").InnerTextAsync());
        Assert.Equal(20, await page.Locator("#report-list-data tbody tr").CountAsync());
        Assert.Contains("22 mục", await page.Locator(".table-pagination").InnerTextAsync());
        Assert.True(await page.Locator("main .btn:not(.module-tabs .btn)").EvaluateAllAsync<bool>(@"buttons => buttons.every(button => {
            const style = getComputedStyle(button);
            return button.classList.contains('text-white') && button.classList.contains('w-auto') &&
                ![...button.classList].some(name => name.startsWith('btn-outline-')) &&
                style.color === 'rgb(255, 255, 255)' && style.backgroundColor !== 'rgba(0, 0, 0, 0)';
        })"));
        Assert.Equal(0, await page.Locator("#report-list-data details").CountAsync());
        Assert.DoesNotContain($"Scope-{marker}", await page.Locator("#report-list-data").InnerTextAsync());
        foreach (var term in new[] { "Bàn giao nội bộ", "InternalHandover", "Nháp", "Draft" })
        {
            await page.GotoAsync($"{fixture.BaseUrl}/HandoverReport?ProjectId={fixture.ActiveId}&StartDate=2037-04-01&EndDate=2037-04-03&keyword={Uri.EscapeDataString(term)}");
            Assert.Contains("22 mục", await page.Locator(".table-pagination").InnerTextAsync());
            Assert.Contains(marker, await page.Locator("#report-list-data").InnerTextAsync());
        }
        await page.GotoAsync(url);
        await page.ReloadAsync();
        Assert.True(await page.Locator("#report-list-data table").IsVisibleAsync());
        await page.EvaluateAsync(@"() => {
            window.reportRequests = [];
            const original = window.fetch;
            window.fetch = (...args) => {
                window.reportRequests.push({ url: String(args[0]), elapsed: performance.now() - window.reportInputAt });
                return original(...args);
            };
        }");
        await page.Locator(".quality-search-controls input").FocusAsync();
        await page.EvaluateAsync(@"value => {
            const input = document.querySelector('.quality-search-controls input');
            window.reportInputAt = performance.now();
            input.value = 'transient';
            input.dispatchEvent(new Event('input', { bubbles: true }));
            input.value = value;
            input.dispatchEvent(new Event('input', { bubbles: true }));
        }", $"{marker}-01");
        await page.WaitForURLAsync(target => target.Contains($"keyword={marker}-01", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(1, await page.EvaluateAsync<int>("() => window.reportRequests.length"));
        Assert.InRange(await page.EvaluateAsync<double>("() => window.reportRequests[0].elapsed"), 200, 600);
        Assert.DoesNotContain("transient", await page.EvaluateAsync<string>("() => window.reportRequests[0].url"));
        Assert.DoesNotContain("#handover-report", page.Url);
        Assert.True(await page.Locator(".quality-search-controls input").EvaluateAsync<bool>("el => document.activeElement === el"));
        Assert.Equal(1, await page.Locator("#report-list-data tbody tr").CountAsync());
        await page.Locator(".quality-search-controls input").FillAsync($"{marker}-02");
        await page.Locator(".quality-search-controls input").PressAsync("Enter");
        await page.WaitForURLAsync(target => target.Contains($"keyword={marker}-02", StringComparison.OrdinalIgnoreCase));
        Assert.Contains($"{marker}-02", await page.Locator("#report-list-data").InnerTextAsync());
        await page.Locator(".quality-search-controls input").FillAsync(marker);
        await page.WaitForURLAsync(target => target.Contains($"keyword={marker}", StringComparison.OrdinalIgnoreCase) && !target.Contains($"{marker}-01", StringComparison.OrdinalIgnoreCase));
        await page.Locator(".table-pagination").GetByRole(AriaRole.Link, new() { Name = "2", Exact = true }).WaitForAsync();
        await Task12CostUiTests.AssertMobileSearch(page, ".quality-search-controls");
        await page.Locator(".table-pagination").GetByRole(AriaRole.Link, new() { Name = "2", Exact = true }).ClickAsync();
        Assert.Contains("page=2", page.Url, StringComparison.OrdinalIgnoreCase);
        Assert.Contains($"keyword={marker}", page.Url);
        Assert.DoesNotContain("#handover-report", page.Url);
        Assert.Equal(2, await page.Locator("#report-list-data tbody tr").CountAsync());
        await page.Locator("#report-list-data").GetByRole(AriaRole.Link, new() { Name = "Chi tiết" }).First.ClickAsync();
        await page.GetByRole(AriaRole.Tab, new() { Name = "Phạm vi" }).ClickAsync();
        Assert.Contains($"Scope-{marker}", await page.Locator("#scope").InnerTextAsync());
        await page.GetByRole(AriaRole.Link, new() { Name = "Quay lại", Exact = true }).ClickAsync();
        Assert.Contains("page=2", page.Url, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("#handover-report", page.Url);
        await page.EvaluateAsync(@"slowKeyword => {
            const original = window.fetch;
            window.fetch = async (url, options) => {
                if (String(url).includes('keyword=' + slowKeyword)) {
                    window.slowReportStarted = true;
                    const response = await original(url);
                    await new Promise(resolve => setTimeout(resolve, 1000));
                    window.slowReportFinished = true;
                    return response;
                }
                return original(url, options);
            };
        }", $"{marker}-00");
        await page.Locator(".quality-search-controls input").FillAsync($"{marker}-00");
        await page.WaitForFunctionAsync("() => window.slowReportStarted === true");
        await page.Locator(".quality-search-controls input").FillAsync($"{marker}-01");
        await page.WaitForURLAsync(target => target.Contains($"keyword={marker}-01", StringComparison.OrdinalIgnoreCase));
        await page.WaitForFunctionAsync("() => window.slowReportFinished === true");
        Assert.Contains($"keyword={marker}-01", page.Url);
        Assert.Contains($"{marker}-01", await page.Locator("#report-list-data").InnerTextAsync());
        Assert.DoesNotContain($"{marker}-00", await page.Locator("#report-list-data").InnerTextAsync());
        var oldUrl = page.Url;
        await page.RouteAsync("**/HandoverReport?**", route => route.FulfillAsync(new() { Status = 503 }));
        await page.Locator(".quality-search-controls input").FillAsync($"error-{marker}");
        await page.Locator("#report-refresh-error").WaitForAsync(new() { State = WaitForSelectorState.Visible });
        Assert.Contains("HTTP 503", await page.Locator("#report-refresh-error").InnerTextAsync());
        Assert.Equal(oldUrl, page.Url);
        Assert.True(await page.Locator("#report-list-data").EvaluateAsync<bool>("el => el.inert"));
        await page.UnrouteAsync("**/HandoverReport?**");
        await page.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm", Exact = true }).ClickAsync();
        await page.WaitForURLAsync(target => target.Contains($"keyword=error-{marker}", StringComparison.OrdinalIgnoreCase));
        Assert.True(await page.Locator("#report-refresh-error").IsHiddenAsync());
        await page.Locator(".quality-search-controls input").FillAsync($"missing-{marker}");
        await page.WaitForURLAsync(target => target.Contains($"keyword=missing-{marker}", StringComparison.OrdinalIgnoreCase));
        Assert.Contains("Không tìm thấy dữ liệu phù hợp.", await page.Locator("#report-list-data").InnerTextAsync());
        Assert.Equal(1, await page.Locator("#report-list-data table").CountAsync());
        await page.GetByRole(AriaRole.Link, new() { Name = "Xóa lọc" }).ClickAsync();
        Assert.DoesNotContain("ProjectId=", page.Url, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("#handover-report", page.Url);
        Assert.Contains($"DEFAULT-A-{marker}", await page.Locator("#report-list-data").InnerTextAsync());
        Assert.Contains($"DEFAULT-B-{marker}", await page.Locator("#report-list-data").InnerTextAsync());
        await page.Locator("#ProjectId").SelectOptionAsync(fixture.ActiveId.ToString());
        await page.Locator("#report-period").SelectOptionAsync("previous-month");
        var presetStart = await page.Locator("#StartDate").InputValueAsync();
        var presetEnd = await page.Locator("#EndDate").InputValueAsync();
        Assert.NotEqual(presetStart, presetEnd);
        await page.WaitForURLAsync(target => target.Contains($"StartDate={presetStart}", StringComparison.OrdinalIgnoreCase) &&
            target.Contains($"EndDate={presetEnd}", StringComparison.OrdinalIgnoreCase));
        Assert.Contains($"StartDate={presetStart}", page.Url, StringComparison.OrdinalIgnoreCase);
        Assert.Contains($"EndDate={presetEnd}", page.Url, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("#handover-report", page.Url);
        Assert.Equal("previous-month", await page.Locator("#report-period").InputValueAsync());
        await page.Locator("#StartDate").FillAsync("9999-12-30");
        Assert.Equal("", await page.Locator("#report-period").InputValueAsync());
        await page.WaitForURLAsync(target => target.Contains("StartDate=9999-12-30", StringComparison.OrdinalIgnoreCase));
        Assert.Contains("Kỳ báo cáo không hợp lệ", await page.Locator("#report-validation").InnerTextAsync());
        Assert.Equal(0, await page.Locator("#report-export-actions a").CountAsync());
        await page.GotoAsync($"{fixture.BaseUrl}/HandoverReport?ProjectId={fixture.ActiveId}&StartDate=2038-04-01&EndDate=2038-04-03");
        Assert.Contains("Không tìm thấy dữ liệu phù hợp.", await page.Locator("#report-list-data").InnerTextAsync());
        var archivedId = fixture.ReadOnlyProjects.Single(x => x.Name == "UI-ARCHIVED").ProjectId;
        await page.Locator("#ProjectId").SelectOptionAsync(archivedId.ToString());
        await page.WaitForURLAsync(target => target.Contains($"ProjectId={archivedId}", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(archivedId.ToString(), await page.Locator("#ProjectId").InputValueAsync());
        Assert.Contains($"projectId={archivedId}", await page.GetByRole(AriaRole.Link, new() { Name = "Xuất XLSX" }).GetAttributeAsync("href"), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Chọn một dự án để xuất", await page.Locator("#report-state-note").InnerTextAsync());
        await page.Locator("#ProjectId").SelectOptionAsync("");
        await page.WaitForFunctionAsync("() => new URL(location.href).searchParams.get('ProjectId') === ''");
        Assert.Contains("Không tìm thấy dữ liệu phù hợp.", await page.Locator("#report-list-data").InnerTextAsync());
        Assert.Equal("2038-04-01", await page.Locator("#StartDate").InputValueAsync());
        Assert.Equal(0, await page.Locator("#report-export-actions a").CountAsync());
        Assert.Contains("Chọn một dự án để xuất", await page.Locator("#report-state-note").InnerTextAsync());

        await using var noScriptContext = await fixture.Browser.NewContextAsync(new() { JavaScriptEnabled = false });
        var noScriptPage = await fixture.LoginAsync(noScriptContext, RoleNames.ProjectManager);
        await noScriptPage.GotoAsync(url);
        await noScriptPage.Locator(".quality-search-controls input").FillAsync($"{marker}-01");
        await noScriptPage.Locator(".quality-search-controls input").PressAsync("Enter");
        await noScriptPage.WaitForURLAsync(target => target.Contains($"keyword={marker}-01", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(1, await noScriptPage.Locator("#report-list-data tbody tr").CountAsync());
        Assert.Contains($"{marker}-01", await noScriptPage.Locator("#report-list-data").InnerTextAsync());
        await noScriptPage.GotoAsync(allUrl);
        await noScriptPage.Locator(".quality-search-controls input").FillAsync($"{marker}-ARCHIVE");
        await noScriptPage.Locator(".quality-search-controls input").PressAsync("Enter");
        await noScriptPage.WaitForURLAsync(target => target.Contains($"keyword={marker}-ARCHIVE", StringComparison.OrdinalIgnoreCase));
        Assert.Contains("UI-ARCHIVED", await noScriptPage.Locator("#report-list-data").InnerTextAsync());
    }

    [Fact]
    public async Task PeriodAndHybridClientUseInternalHandoverRights()
    {
        var marker = Guid.NewGuid().ToString("N");
        var own = $"Assigned-{marker}";
        var other = $"ClientOnly-{marker}";
        var legacy = $"Legacy-{marker}";
        await using (var db = fixture.OpenDb())
        {
            var manager = await db.Users.SingleAsync(x => x.Email == fixture.Emails[RoleNames.ProjectManager]);
            var worker = await db.Users.SingleAsync(x => x.Email == fixture.Emails[RoleNames.Worker]);
            var clientRole = await db.Roles.SingleAsync(x => x.Name == RoleNames.ClientRepresentative);
            db.UserRoles.Add(new IdentityUserRole<string> { UserId = worker.Id, RoleId = clientRole.Id });
            var task = new TaskEntity { ProjectId = fixture.ActiveId, WorkItemId = fixture.ChildId, Title = own,
                PlannedStartDate = new DateTime(2026, 3, 1), PlannedEndDate = new DateTime(2026, 3, 3),
                Assignments = [new TaskAssignment { UserId = worker.Id }] };
            db.Tasks.Add(task);
            await db.SaveChangesAsync();
            db.ProjectHandovers.AddRange(
                new ProjectHandover { ProjectId = fixture.ActiveId, WorkItemId = fixture.ChildId, Title = own,
                    HandedOverById = manager.Id, ReceivedByName = "Receiver", HandoverType = HandoverType.InternalHandover,
                    Status = HandoverStatus.Draft, HandoverDate = new DateTime(2026, 2, 28, 17, 0, 0),
                    Items = [new HandoverItem { TaskId = task.Id, ItemDescription = own }] },
                new ProjectHandover { ProjectId = fixture.ActiveId, WorkItemId = fixture.ArchivedItemId, Title = other,
                    HandedOverById = manager.Id, ReceivedByName = "Receiver", HandoverType = HandoverType.ClientHandover,
                    Status = HandoverStatus.Draft, HandoverDate = new DateTime(2026, 3, 3, 16, 59, 59),
                    Checklist = [new HandoverChecklistItem { ItemTitle = "Materials", Domain = ChecklistDomain.Materials }] },
                new ProjectHandover { ProjectId = fixture.ActiveId, Title = legacy,
                    HandedOverById = manager.Id, ReceivedByName = "Receiver", Status = null,
                    HandoverDate = new DateTime(2026, 3, 3), IsConfirmed = true },
                new ProjectHandover { ProjectId = fixture.ActiveId, Title = $"Outside-{marker}",
                    HandedOverById = manager.Id, ReceivedByName = "Receiver", Status = HandoverStatus.Draft,
                    HandoverDate = new DateTime(2026, 3, 3, 17, 0, 0) });
            await db.SaveChangesAsync();
        }
        var url = $"{fixture.BaseUrl}/HandoverReport?ProjectId={fixture.ActiveId}&StartDate=2026-03-01&EndDate=2026-03-03";
        await using var managerContext = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(managerContext, RoleNames.ProjectManager);
        var managerReport = await managerContext.APIRequest.GetAsync(url);
        Assert.Equal(200, managerReport.Status);
        var html = await managerReport.TextAsync();
        Assert.Contains("Xuất XLSX", html);
        Assert.Contains(own, html);
        Assert.Contains(other, html);
        Assert.Contains(legacy, html);
        Assert.DoesNotContain($"Outside-{marker}", html);
        var download = $"{fixture.BaseUrl}/HandoverReport/Download?ProjectId={fixture.ActiveId}&StartDate=2026-03-01&EndDate=2026-03-03";
        Assert.Equal(200, (await managerContext.APIRequest.GetAsync($"{download}&format=xlsx")).Status);
        Assert.Equal(200, (await managerContext.APIRequest.GetAsync($"{download}&format=pdf")).Status);
        await page.GotoAsync(url);
        var search = page.Locator(".quality-search-controls");
        await page.Locator("#StartDate").FillAsync("2026-03-02");
        await page.WaitForURLAsync(target => target.Contains("StartDate=2026-03-02", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(own, await page.Locator("main").InnerTextAsync());
        await page.Locator("#StartDate").FillAsync("2026-03-01");
        await page.WaitForURLAsync(target => target.Contains("StartDate=2026-03-01", StringComparison.OrdinalIgnoreCase));
        await page.Locator("#EndDate").FillAsync("2026-03-02");
        await page.WaitForURLAsync(target => target.Contains("EndDate=2026-03-02", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(other, await page.Locator("main").InnerTextAsync());
        await page.Locator("#EndDate").FillAsync("2026-03-03");
        await page.WaitForURLAsync(target => target.Contains("EndDate=2026-03-03", StringComparison.OrdinalIgnoreCase));
        await search.Locator("input").FillAsync(own);
        await page.WaitForURLAsync(target => target.Contains($"keyword={own}", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(own, await page.Locator("main").InnerTextAsync());
        Assert.DoesNotContain(other, await page.Locator("main").InnerTextAsync());
        Assert.Equal(1, await page.GetByRole(AriaRole.Link, new() { Name = "Chi tiết" }).CountAsync());
        await Task12CostUiTests.AssertMobileSearch(page, ".quality-search-controls");
        await search.GetByRole(AriaRole.Link, new() { Name = "Xóa lọc" }).ClickAsync();
        Assert.DoesNotContain("ProjectId=", page.Url, StringComparison.OrdinalIgnoreCase);
        await using var workerContext = await fixture.Browser.NewContextAsync();
        var workerPage = await fixture.LoginAsync(workerContext, RoleNames.Worker);
        var workerReport = await workerContext.APIRequest.GetAsync(url);
        Assert.Equal(200, workerReport.Status);
        var workerHtml = await workerReport.TextAsync();
        Assert.Contains(own, workerHtml);
        Assert.DoesNotContain(other, workerHtml);
        Assert.DoesNotContain("Xuất XLSX", workerHtml);
        Assert.Equal(404, (await workerContext.APIRequest.GetAsync($"{download}&format=xlsx")).Status);
        await workerPage.GotoAsync(url);
        await workerPage.Locator("#report-list-data").GetByRole(AriaRole.Link, new() { Name = "Chi tiết" }).First.ClickAsync();
        await workerPage.GetByRole(AriaRole.Tab, new() { Name = "Phạm vi" }).ClickAsync();
        Assert.Contains(own, await workerPage.Locator("#scope").InnerTextAsync());
        await using var msContext = await fixture.Browser.NewContextAsync();
        var msPage = await fixture.LoginAsync(msContext, RoleNames.MaterialsStaff);
        var msReport = await msContext.APIRequest.GetAsync(url);
        Assert.Equal(200, msReport.Status);
        var msHtml = await msReport.TextAsync();
        Assert.Contains(other, msHtml);
        Assert.DoesNotContain(own, msHtml);
        Assert.Contains("Xuất XLSX", msHtml);
        Assert.Equal(200, (await msContext.APIRequest.GetAsync($"{download}&format=xlsx")).Status);
        await msPage.GotoAsync(url);
        await msPage.Locator("#report-list-data").GetByRole(AriaRole.Link, new() { Name = "Chi tiết" }).First.ClickAsync();
        await msPage.GetByRole(AriaRole.Tab, new() { Name = "Danh sách kiểm tra" }).ClickAsync();
        Assert.Contains("Materials", await msPage.Locator("#checklist").InnerTextAsync());
        await using var clientContext = await fixture.Browser.NewContextAsync();
        await fixture.LoginAsync(clientContext, RoleNames.ClientRepresentative);
        var clientReport = await clientContext.APIRequest.GetAsync(url, new() { MaxRedirects = 0 });
        Assert.Equal(302, clientReport.Status);
        Assert.Contains("AccessDenied", clientReport.Headers["location"], StringComparison.OrdinalIgnoreCase);
    }
}
