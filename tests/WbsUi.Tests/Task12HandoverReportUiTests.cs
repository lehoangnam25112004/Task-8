using ConstructionProjectManagement.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TaskEntity = ConstructionProjectManagement.Models.Task;
using Task = System.Threading.Tasks.Task;

namespace WbsUi.Tests;

public sealed class Task12HandoverReportUiTests(WbsUiFixture fixture) : IClassFixture<WbsUiFixture>
{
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
        await fixture.LoginAsync(managerContext, RoleNames.ProjectManager);
        var managerReport = await managerContext.APIRequest.GetAsync(url);
        Assert.Equal(200, managerReport.Status);
        var html = await managerReport.TextAsync();
        Assert.Contains(own, html);
        Assert.Contains(other, html);
        Assert.Contains(legacy, html);
        Assert.DoesNotContain($"Outside-{marker}", html);
        var download = $"{fixture.BaseUrl}/HandoverReport/Download?ProjectId={fixture.ActiveId}&StartDate=2026-03-01&EndDate=2026-03-03";
        Assert.Equal(200, (await managerContext.APIRequest.GetAsync($"{download}&format=xlsx")).Status);
        Assert.Equal(200, (await managerContext.APIRequest.GetAsync($"{download}&format=pdf")).Status);
        await using var workerContext = await fixture.Browser.NewContextAsync();
        await fixture.LoginAsync(workerContext, RoleNames.Worker);
        var workerReport = await workerContext.APIRequest.GetAsync(url);
        Assert.Equal(200, workerReport.Status);
        var workerHtml = await workerReport.TextAsync();
        Assert.Contains(own, workerHtml);
        Assert.DoesNotContain(other, workerHtml);
        Assert.Equal(404, (await workerContext.APIRequest.GetAsync($"{download}&format=xlsx")).Status);
        await using var msContext = await fixture.Browser.NewContextAsync();
        await fixture.LoginAsync(msContext, RoleNames.MaterialsStaff);
        var msReport = await msContext.APIRequest.GetAsync(url);
        Assert.Equal(200, msReport.Status);
        var msHtml = await msReport.TextAsync();
        Assert.Contains(other, msHtml);
        Assert.DoesNotContain(own, msHtml);
        Assert.Equal(200, (await msContext.APIRequest.GetAsync($"{download}&format=xlsx")).Status);
    }
}
