using ConstructionProjectManagement.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TaskEntity = ConstructionProjectManagement.Models.Task;
using Task = System.Threading.Tasks.Task;

namespace WbsUi.Tests;

public sealed class Task12ProgressReportUiTests(WbsUiFixture fixture) : IClassFixture<WbsUiFixture>
{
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

        var url = $"{fixture.BaseUrl}/ProgressReport?ProjectId={fixture.ActiveId}&StartDate=2026-03-01&EndDate=2026-03-03";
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
                Assert.Contains("nguồn gốc múi giờ không xác định", html);
            }
            var outside = await context.APIRequest.GetAsync(
                $"{fixture.BaseUrl}/ProgressReport?ProjectId={fixture.OutsideId}&StartDate=2026-03-01&EndDate=2026-03-03",
                new() { MaxRedirects = 0 });
            Assert.Equal(role == RoleNames.Admin ? 200 : role == RoleNames.ClientRepresentative ? 302 : 404, outside.Status);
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
