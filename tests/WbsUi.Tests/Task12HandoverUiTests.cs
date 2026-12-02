using ConstructionProjectManagement.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using Task = System.Threading.Tasks.Task;

namespace WbsUi.Tests;

public sealed class Task12HandoverUiTests(WbsUiFixture fixture) : IClassFixture<WbsUiFixture>
{
    [Fact]
    public async Task TemplateDraftDynamicRowsSubmitAndAcceptanceGate()
    {
        await using var directorContext = await fixture.Browser.NewContextAsync();
        var director = await fixture.LoginAsync(directorContext, RoleNames.ProjectDirector);
        Assert.Equal(200, (await director.GotoAsync($"{fixture.BaseUrl}/Handover/Template"))!.Status);
        await director.Locator("#ProjectId").SelectOptionAsync(fixture.ActiveId.ToString());
        await director.Locator("#HandoverType").SelectOptionAsync(((int)HandoverType.InternalHandover).ToString());
        await director.Locator("#Reason").FillAsync("Phiên bản mẫu cho dự án");
        await director.GetByRole(AriaRole.Button, new() { Name = "Phát hành" }).ClickAsync();
        await director.WaitForURLAsync("**/Handover");
        string receiverId;
        await using (var db = fixture.OpenDb())
            receiverId = (await db.Users.SingleAsync(x => x.Email == fixture.Emails[RoleNames.SupervisingEngineer])).Id;
        var title = $"T12-HANDOVER-{Guid.NewGuid():N}";
        await using var siteContext = await fixture.Browser.NewContextAsync();
        var site = await fixture.LoginAsync(siteContext, RoleNames.SiteManager);
        Assert.Equal(200, (await site.GotoAsync($"{fixture.BaseUrl}/Handover/Create"))!.Status);
        await site.Locator("#ProjectId").SelectOptionAsync(fixture.ActiveId.ToString());
        await site.Locator("#Title").FillAsync(title);
        await site.Locator("#AssignedReceiverId").SelectOptionAsync(receiverId);
        await site.Locator("#ReceivedByName").FillAsync("Người nhận");
        await site.Locator("#Items_0__ItemDescription").FillAsync("Dòng đầu");
        await site.Locator("#add-handover-row").ClickAsync();
        await site.Locator("#Items_1__ItemDescription").FillAsync("Dòng xóa");
        await site.Locator("#add-handover-row").ClickAsync();
        await site.Locator("#Items_2__ItemDescription").FillAsync("Dòng cuối");
        await site.Locator(".handover-row").Nth(1).Locator(".remove-row").ClickAsync();
        Assert.Equal("Dòng cuối", await site.Locator("#Items_1__ItemDescription").InputValueAsync());
        await site.GetByRole(AriaRole.Button, new() { Name = "Lưu nháp" }).ClickAsync();
        await site.WaitForURLAsync("**/Handover");
        int id;
        await using (var db = fixture.OpenDb())
        {
            var handover = await db.ProjectHandovers.Include(x => x.Items).SingleAsync(x => x.Title == title);
            Assert.Equal(HandoverStatus.Draft, handover.Status);
            Assert.Equal(new[] { "Dòng đầu", "Dòng cuối" }, handover.Items.OrderBy(x => x.Id).Select(x => x.ItemDescription));
            id = handover.Id;
        }
        await site.GotoAsync($"{fixture.BaseUrl}/Handover/Details/{id}");
        Assert.Equal(0, await site.GetByRole(AriaRole.Button, new() { Name = "Accept", Exact = true }).CountAsync());
        await site.GetByRole(AriaRole.Button, new() { Name = "Submit", Exact = true }).ClickAsync();
        await using var engineerContext = await fixture.Browser.NewContextAsync();
        var engineer = await fixture.LoginAsync(engineerContext, RoleNames.SupervisingEngineer);
        await engineer.GotoAsync($"{fixture.BaseUrl}/Handover/Details/{id}");
        await engineer.GetByRole(AriaRole.Button, new() { Name = "Accept", Exact = true }).ClickAsync();
        Assert.True(await engineer.Locator(".alert-danger").IsVisibleAsync());
        await using var verify = fixture.OpenDb();
        var saved = await verify.ProjectHandovers.SingleAsync(x => x.Id == id);
        Assert.Equal(HandoverStatus.Submitted, saved.Status);
        Assert.False(saved.IsConfirmed);
        Assert.Equal(0, await verify.HandoverHistories.CountAsync(x => x.ProjectHandoverId == id && x.ActionType == "Accept"));
    }

    [Fact]
    public async Task CompletionShowsArchiveOnlyForQualifyingHandovers()
    {
        var marker = $"ARCHIVE-{Guid.NewGuid():N}";
        await using (var db = fixture.OpenDb())
        {
            var actor = await db.Users.SingleAsync(x => x.Email == fixture.Emails[RoleNames.ProjectManager]);
            var project = new Project
            {
                ProjectCode = Guid.NewGuid().ToString("N")[..20], Name = marker,
                ClientName = "Client A", Status = ProjectStatus.InProgress
            };
            db.Projects.Add(project);
            await db.SaveChangesAsync();
            db.ProjectMembers.Add(new ProjectMember { ProjectId = project.Id, UserId = actor.Id, IsActive = true });
            var phase = new ProjectPhase { ProjectId = project.Id, Name = "Phase", SequenceOrder = 1 };
            db.ProjectPhases.Add(phase);
            await db.SaveChangesAsync();
            var workItem = new WorkItem
            {
                ProjectId = project.Id, ProjectPhaseId = phase.Id, WbsCode = marker,
                Name = "Scope", SequenceOrder = 1, Level = 1
            };
            db.WorkItems.Add(workItem);
            await db.SaveChangesAsync();
            ProjectHandover Entry(string suffix, HandoverStatus? status, HandoverType type, int? workItemId) => new()
            {
                ProjectId = project.Id, Title = marker + suffix, HandedOverById = actor.Id,
                ReceivedByName = "Receiver", IsConfirmed = true, Status = status,
                HandoverType = type, WorkItemId = workItemId
            };
            db.ProjectHandovers.AddRange(
                Entry("-internal", HandoverStatus.Accepted, HandoverType.InternalHandover, null),
                Entry("-partial", HandoverStatus.Accepted, HandoverType.ClientHandover, workItem.Id),
                Entry("-client", HandoverStatus.Accepted, HandoverType.ClientHandover, null),
                Entry("-legacy", null, HandoverType.InternalHandover, null));
            await db.SaveChangesAsync();
        }
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, RoleNames.ProjectManager);
        await page.GotoAsync($"{fixture.BaseUrl}/Completion");
        foreach (var (suffix, expected) in new[] { ("-internal", 0), ("-partial", 0), ("-client", 1), ("-legacy", 1) })
        {
            var row = page.Locator("tr").Filter(new() { HasText = marker + suffix });
            Assert.Equal(1, await row.CountAsync());
            Assert.Equal(expected, await row.GetByRole(AriaRole.Button, new() { Name = "Lưu trữ dự án" }).CountAsync());
        }
    }
}
