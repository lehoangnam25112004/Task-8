using ConstructionProjectManagement.Models;
using Microsoft.EntityFrameworkCore;
using TaskEntity = ConstructionProjectManagement.Models.Task;
using Task = System.Threading.Tasks.Task;

namespace WbsUi.Tests;

public sealed class Task12ResourceReportUiTests(WbsUiFixture fixture) : IClassFixture<WbsUiFixture>
{
    [Fact]
    public async Task ResourceReportEnforcesRoleAndTaskScopeAtDirectUrl()
    {
        var marker = Guid.NewGuid().ToString("N");
        var linked = $"Activity-{marker}";
        var workforce = $"Workforce-{marker}";
        var material = $"Material-{marker}";
        await using (var db = fixture.OpenDb())
        {
            var worker = await db.Users.SingleAsync(x => x.Email == fixture.Emails[RoleNames.Worker]);
            var task = new TaskEntity { ProjectId = fixture.ActiveId, Title = linked,
                PlannedStartDate = new DateTime(2026, 3, 1), PlannedEndDate = new DateTime(2026, 3, 3),
                Assignments = [new TaskAssignment { UserId = worker.Id }] };
            db.Tasks.Add(task);
            await db.SaveChangesAsync();
            db.ConstructionLogs.Add(new ConstructionLog { ProjectId = fixture.ActiveId, CreatedById = worker.Id,
                LogDate = new DateTime(2026, 3, 3), Status = ConstructionLogStatus.Confirmed,
                Activities = [new ConstructionLogActivity { TaskId = task.Id, ActivityDescription = linked, Unit = "m", ActualQuantity = 4 }],
                Workforces = [new ConstructionLogWorkforce { RoleOrTrade = workforce, Headcount = 2 }],
                Materials = [new ConstructionLogMaterial { MaterialNameSnapshot = material, Unit = "kg", QuantityUsed = 7 }] });
            await db.SaveChangesAsync();
        }
        var url = $"{fixture.BaseUrl}/ResourceReport?ProjectId={fixture.ActiveId}&StartDate=2026-03-01&EndDate=2026-03-03&totalsKeyword={marker}&rowsKeyword={marker}";
        foreach (var role in RoleNames.All)
        {
            await using var context = await fixture.Browser.NewContextAsync();
            await fixture.LoginAsync(context, role);
            var response = await context.APIRequest.GetAsync(url, new() { MaxRedirects = 0 });
            Assert.Equal(role == RoleNames.ClientRepresentative ? 302 : 200, response.Status);
            foreach (var format in new[] { "xlsx", "pdf" })
            {
                var download = await context.APIRequest.GetAsync(
                    $"{fixture.BaseUrl}/ResourceReport/Download?ProjectId={fixture.ActiveId}&StartDate=2026-03-01&EndDate=2026-03-03&format={format}",
                    new() { MaxRedirects = 0 });
                Assert.Equal(role is RoleNames.ClientRepresentative or RoleNames.Worker ? 404 : 200, download.Status);
            }
            if (response.Status != 200) continue;
            var html = System.Net.WebUtility.HtmlDecode(await response.TextAsync());
            Assert.Equal(role != RoleNames.MaterialsStaff, html.Contains(linked));
            Assert.Equal(role is not (RoleNames.Worker or RoleNames.MaterialsStaff), html.Contains(workforce));
            Assert.Equal(role != RoleNames.Worker, html.Contains(material));
            Assert.Contains("Lượt người theo nhật ký", html);
        }
    }
}
