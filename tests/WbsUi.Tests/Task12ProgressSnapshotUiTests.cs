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
        await manager.GetByRole(AriaRole.Button, new() { Name = "Chốt báo cáo kỳ" }).ClickAsync();
        await manager.Locator("#ProjectIds").ClickAsync();
        await manager.Locator($"#report-project-{fixture.ActiveId}").CheckAsync();
        await manager.Locator("#ProjectIds").ClickAsync();
        await manager.Locator("#StartDate").FillAsync("2032-03-01");
        await manager.Locator("#EndDate").FillAsync("2032-03-03");
        await manager.GetByRole(AriaRole.Button, new() { Name = "Chốt báo cáo", Exact = true }).ClickAsync();
        Assert.Contains("/ProgressSnapshot/Details/", manager.Url);
        Assert.Equal(new[] { "Thông tin chung", "Công việc chưa hủy", "Công việc đã hủy" },
            (await manager.Locator("[data-report-tab]").AllInnerTextsAsync()).Select(text => text.Trim()));
        var id = manager.Url.Split('/').Last();
        var details = $"{fixture.BaseUrl}/ProgressSnapshot/Details/{id}";
        var download = $"{fixture.BaseUrl}/ProgressSnapshot/Download/{id}";
        string projectName;
        await using (var db = fixture.OpenDb())
            projectName = (await db.Projects.SingleAsync(x => x.Id == fixture.ActiveId)).Name;
        await manager.GotoAsync($"{fixture.BaseUrl}/ProgressSnapshot?filterProjectId={fixture.ActiveId}&filterStartDate=2032-03-03&filterEndDate=2032-03-03&keyword={Uri.EscapeDataString(projectName)}");
        Assert.Contains(projectName, await manager.Locator("tbody").InnerTextAsync());
        Assert.Equal(1, await manager.GetByRole(AriaRole.Link, new() { Name = "Chi tiết" }).CountAsync());
        await manager.SetViewportSizeAsync(1200, 360);
        await manager.GetByRole(AriaRole.Link, new() { Name = "Chi tiết" }).ScrollIntoViewIfNeededAsync();
        var listScroll = await manager.EvaluateAsync<double>("() => window.scrollY");
        Assert.True(listScroll > 0);
        await manager.GetByRole(AriaRole.Link, new() { Name = "Chi tiết" }).ClickAsync();
        await manager.GetByRole(AriaRole.Link, new() { Name = "Quay lại" }).ClickAsync();
        await manager.WaitForFunctionAsync("y => Math.abs(window.scrollY - y) < 3", listScroll);
        Assert.Contains("filterProjectId=" + fixture.ActiveId, manager.Url);
        Assert.Contains("keyword=", manager.Url);
        await manager.GotoAsync($"{fixture.BaseUrl}/ProgressSnapshot?filterProjectId={fixture.ActiveId}&filterStartDate=2032-03-04");
        Assert.Contains("Không tìm thấy dữ liệu phù hợp", await manager.Locator("tbody").InnerTextAsync());
        Assert.Equal(400, (await managerContext.APIRequest.GetAsync($"{fixture.BaseUrl}/ProgressSnapshot?filterStartDate=2032-03-04&filterEndDate=2032-03-03")).Status);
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
                    Assert.Equal(0, await page.Locator(".module-tabs").CountAsync());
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
        string projectCode;
        string projectName;
        await using (var db = fixture.OpenDb())
        {
            var project = await db.Projects.SingleAsync(x => x.Id == fixture.ActiveId);
            projectCode = project.ProjectCode;
            projectName = project.Name;
            foreach (var role in new[] { RoleNames.ProjectManager, RoleNames.ProjectDirector, RoleNames.ClientRepresentative })
            {
                var user = await db.Users.SingleAsync(x => x.Email == fixture.Emails[role]);
                db.ProjectMembers.Add(new ProjectMember { ProjectId = fixture.OutsideId, UserId = user.Id, IsActive = true });
            }
            var task = new TaskEntity { ProjectId = fixture.ActiveId, Title = title, WorkItemId = fixture.ItemId,
                PlannedStartDate = new DateTime(2026, 3, 1), PlannedEndDate = new DateTime(2026, 3, 3),
                ActualStartDate = new DateTime(2026, 3, 2, 7, 8, 9), ActualEndDate = new DateTime(2026, 3, 3, 10, 11, 12) };
            db.Tasks.Add(task);
            for (var index = 0; index < 21; index++)
                db.Tasks.Add(new TaskEntity { ProjectId = index % 2 == 0 ? fixture.ActiveId : fixture.OutsideId,
                    Title = $"Cancelled-{title}-{index:D2}", Status = ConstructionProjectManagement.Models.TaskStatus.Cancelled,
                    PlannedStartDate = new DateTime(2026, 3, 1), PlannedEndDate = new DateTime(2026, 3, 3),
                    ActualStartDate = new DateTime(2026, 3, 2, 7, 8, 9) });
            await db.SaveChangesAsync();
            taskId = task.Id;
        }
        await using var managerContext = await fixture.Browser.NewContextAsync();
        var manager = await fixture.LoginAsync(managerContext, RoleNames.ProjectManager);
        Assert.Equal(200, (await manager.GotoAsync($"{fixture.BaseUrl}/ProgressSnapshot"))!.Status);
        await manager.GetByRole(AriaRole.Button, new() { Name = "Chốt báo cáo kỳ" }).ClickAsync();
        await manager.Locator("#ProjectIds").ClickAsync();
        await manager.Locator($"#report-project-{fixture.ActiveId}").CheckAsync();
        await manager.Locator($"#report-project-{fixture.OutsideId}").CheckAsync();
        await manager.Locator("#ProjectIds").ClickAsync();
        await manager.Locator("#StartDate").FillAsync("2026-03-01");
        await manager.Locator("#EndDate").FillAsync("2026-03-03");
        await manager.GetByRole(AriaRole.Button, new() { Name = "Chốt báo cáo", Exact = true }).ClickAsync();
        Assert.Contains("/ProgressSnapshot/Details/", manager.Url);
        var detailUrl = manager.Url;
        Assert.Equal(3, await manager.Locator("nav.nav-tabs [data-report-tab]").CountAsync());
        var summary = manager.Locator("#snapshot-summary");
        Assert.Equal(1, await summary.Locator(".card dl").CountAsync());
        Assert.Contains("01/03/2026 – 03/03/2026 (UTC+07)", await summary.InnerTextAsync());
        Assert.Contains($"{projectCode} - {projectName}", await summary.InnerTextAsync());
        Assert.Contains("Người chốt", await summary.InnerTextAsync());
        Assert.Contains("Thời điểm chốt (UTC)", await summary.InnerTextAsync());
        Assert.Equal(2, await summary.GetByText("Thời điểm truy xuất (UTC)", new() { Exact = true }).CountAsync());
        Assert.Contains("Chưa công bố", await summary.Locator(".badge").InnerTextAsync());
        Assert.DoesNotContain("không tái dựng trạng thái cuối kỳ", await summary.InnerTextAsync());
        Assert.DoesNotContain("nguồn gốc múi giờ không xác định", await summary.InnerTextAsync());
        Assert.DoesNotContain("Tên dự án hiển thị theo thông tin hiện tại", await summary.InnerTextAsync());
        await manager.GetByRole(AriaRole.Tab, new() { Name = "Công việc đã hủy" }).ClickAsync();
        Assert.Equal(1, await manager.Locator("#snapshot-cancelled table").CountAsync());
        Assert.Equal(1, await manager.Locator("#snapshot-cancelled .table-pagination").CountAsync());
        Assert.Contains("trên tổng 21 mục", await manager.Locator("#snapshot-cancelled .table-pagination").InnerTextAsync());
        Assert.Equal("2026-03-02 07:08:09", await manager.Locator("#snapshot-cancelled time").First.GetAttributeAsync("title"));
        await manager.Locator("#snapshot-cancelled .table-pagination").GetByRole(AriaRole.Link, new() { Name = "2", Exact = true }).ClickAsync();
        await manager.WaitForURLAsync(url => url.Contains("snapshotCancelledPage=2"));
        Assert.Contains("Hiển thị 21–21", await manager.Locator("#snapshot-cancelled .table-pagination").InnerTextAsync());
        var projectFilter = manager.Locator("select[name=snapshotCancelledProject]");
        await projectFilter.SelectOptionAsync(fixture.ActiveId.ToString());
        await manager.WaitForTimeoutAsync(400);
        Assert.Contains("Hiển thị 21–21", await manager.Locator("#snapshot-cancelled .table-pagination").InnerTextAsync());
        await manager.Locator("#snapshot-cancelled button[type=submit]").ClickAsync();
        await manager.WaitForURLAsync(url => url.Contains("snapshotCancelledProject=" + fixture.ActiveId));
        Assert.Contains("trên tổng 11 mục", await manager.Locator("#snapshot-cancelled .table-pagination").InnerTextAsync());
        await manager.GetByRole(AriaRole.Tab, new() { Name = "Công việc chưa hủy" }).ClickAsync();
        Assert.Equal(1, await manager.Locator("#snapshot-active table").CountAsync());
        Assert.Equal(1, await manager.Locator("#snapshot-active .table-pagination").CountAsync());
        Assert.Contains(title, await manager.Locator("main").InnerTextAsync());
        var taskRow = manager.Locator("#snapshot-active tbody tr").Filter(new() { HasText = title });
        Assert.Equal(projectCode, await taskRow.Locator(".report-project-code").InnerTextAsync());
        Assert.Equal($"{projectCode} - {projectName}", await taskRow.Locator(".report-project-code").GetAttributeAsync("title"));
        Assert.Equal("nowrap", await taskRow.Locator(".report-wbs").EvaluateAsync<string>("el => getComputedStyle(el).whiteSpace"));
        Assert.Equal("02/03/2026\n07:08:09", (await taskRow.Locator("time").First.InnerTextAsync()).Trim());
        Assert.Equal("2026-03-03 10:11:12", await taskRow.Locator("time").Last.GetAttributeAsync("title"));
        var snapshotSearch = manager.Locator("#snapshot-active input[type=search]").First;
        var oldUrl = manager.Url;
        await snapshotSearch.FillAsync("snapshot-no-match");
        await manager.WaitForTimeoutAsync(400);
        Assert.Equal(oldUrl, manager.Url);
        Assert.Contains(title, await manager.Locator("#snapshot-active tbody").InnerTextAsync());
        await snapshotSearch.PressAsync("Enter");
        await manager.WaitForURLAsync(url => url.Contains("snapshotActiveKeyword=snapshot-no-match"));
        Assert.Contains("snapshotCancelledProject=" + fixture.ActiveId, manager.Url);
        await manager.WaitForFunctionAsync(@"() => {
            const panels = [...document.querySelectorAll('[data-report-panel]')];
            return panels.filter(panel => !panel.hidden).length === 1;
        }");
        Assert.Equal(1, await manager.Locator("[data-report-panel]:visible").CountAsync());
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
        Assert.Equal(1, await director.Locator("#snapshot-summary .card form input[name=__RequestVerificationToken]").CountAsync());
        Assert.Equal(1, await director.Locator("#snapshot-summary .card form input[name=rowVersion]").CountAsync());
        await director.GetByRole(AriaRole.Tab, new() { Name = "Công việc chưa hủy" }).ClickAsync();
        Assert.Contains(title, await director.Locator("main").InnerTextAsync());
        await director.GetByRole(AriaRole.Tab, new() { Name = "Thông tin chung" }).ClickAsync();
        await director.GetByRole(AriaRole.Button, new() { Name = "Công bố cho khách hàng" }).ClickAsync();
        Assert.Contains("Đã công bố báo cáo tiến độ", await director.Locator("main").InnerTextAsync());
        Assert.Contains("Đã công bố", await director.Locator("#snapshot-summary .badge").InnerTextAsync());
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
