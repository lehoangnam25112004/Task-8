using ConstructionProjectManagement.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TaskEntity = ConstructionProjectManagement.Models.Task;
using Task = System.Threading.Tasks.Task;

namespace WbsUi.Tests;

public sealed class Task12QualityReportUiTests(WbsUiFixture fixture) : IClassFixture<WbsUiFixture>
{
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
                if (role == RoleNames.MaterialsStaff)
                {
                    Assert.Contains("Không thể hiển thị theo quyền", html);
                    Assert.DoesNotContain("Không đạt", System.Net.WebUtility.HtmlDecode(html));
                }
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
