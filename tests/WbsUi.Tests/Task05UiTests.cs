using ConstructionProjectManagement.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using TaskEntity = ConstructionProjectManagement.Models.Task;
using Task = System.Threading.Tasks.Task;

namespace WbsUi.Tests;

public sealed class Task05UiTests(WbsUiFixture fixture) : IClassFixture<WbsUiFixture>
{
    [Fact]
    public async Task EditAssignees_DropdownPreservesSelectionsThroughValidationAndSave()
    {
        int taskId;
        string managerId;
        string workerId;
        const string managerName = "[DEMO] A Quản lý dự án";
        const string workerName = "[DEMO] Nhân viên thi công có tên rất dài để kiểm tra hiển thị trên màn hình nhỏ";
        await using (var db = fixture.OpenDb())
        {
            var managerUser = await db.Users.SingleAsync(user => user.Email == fixture.Emails["Project Manager"]);
            var workerUser = await db.Users.SingleAsync(user => user.Email == fixture.Emails["Worker"]);
            managerId = managerUser.Id;
            workerId = workerUser.Id;
            managerUser.FullName = managerName;
            workerUser.FullName = workerName;
            var task = new TaskEntity
            {
                ProjectId = fixture.ActiveId,
                Title = $"ASSIGNEES-{Guid.NewGuid():N}",
                PlannedStartDate = DateTime.UtcNow.Date,
                PlannedEndDate = DateTime.UtcNow.Date.AddDays(10),
                Assignments = [new TaskAssignment { UserId = managerId }]
            };
            db.Tasks.Add(task);
            await db.SaveChangesAsync();
            taskId = task.Id;
        }

        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Project Manager");
        await page.SetViewportSizeAsync(375, 900);
        await page.GotoAsync($"{fixture.BaseUrl}/Tasks/Edit/{taskId}");
        var details = page.GetByRole(AriaRole.Link, new() { Name = "Xem phụ thuộc, lịch sử và trao đổi" });
        Assert.EndsWith($"/Tasks/Details/{taskId}", await details.GetAttributeAsync("href"));
        Assert.Contains("btn-secondary", await details.GetAttributeAsync("class"));
        Assert.True(await page.Locator("#AssigneeIds").IsHiddenAsync());
        var dropdown = page.Locator("#assigneeDropdown");
        var toggle = dropdown.GetByRole(AriaRole.Button);
        var summary = page.Locator("#assigneeSummary");
        Assert.Equal(managerName, await summary.InnerTextAsync());
        Assert.Equal(managerName, await toggle.GetAttributeAsync("title"));
        var initialHeight = (await toggle.BoundingBoxAsync())!.Height;
        await toggle.ClickAsync();
        var manager = dropdown.GetByLabel(fixture.Emails["Project Manager"]);
        var worker = dropdown.GetByLabel(fixture.Emails["Worker"]);
        Assert.True(await manager.IsCheckedAsync());
        await worker.CheckAsync();
        Assert.Equal($"{managerName}, {workerName}", await summary.InnerTextAsync());
        Assert.Equal($"{managerName}, {workerName}", await toggle.GetAttributeAsync("title"));
        Assert.Equal(initialHeight, (await toggle.BoundingBoxAsync())!.Height);
        Assert.True(await summary.EvaluateAsync<bool>("element => element.scrollWidth > element.clientWidth && getComputedStyle(element).textOverflow === 'ellipsis'"));
        Assert.True(await worker.IsVisibleAsync());

        await page.Locator("#PercentComplete").FillAsync("0");
        await page.Locator("#ActualStartDate").FillAsync("2026-10-15");
        await page.Locator("#ActualEndDate").FillAsync("2026-10-12");
        await page.GetByRole(AriaRole.Button, new() { Name = "Lưu", Exact = true }).ClickAsync();
        var validationText = await page.Locator("main").InnerTextAsync();
        Assert.True(validationText.Contains("Ngày kết thúc thực tế không được trước"), validationText);
        await dropdown.WaitForAsync(new() { State = WaitForSelectorState.Visible });
        Assert.Equal($"{managerName}, {workerName}", await summary.InnerTextAsync());
        await toggle.ClickAsync();
        Assert.True(await manager.IsCheckedAsync());
        Assert.True(await worker.IsCheckedAsync());
        await toggle.ClickAsync();
        await page.Locator("#PercentComplete").FillAsync("0");
        await page.Locator("#ActualEndDate").FillAsync("2026-10-16");
        await page.GetByRole(AriaRole.Button, new() { Name = "Lưu", Exact = true }).ClickAsync();
        await page.WaitForURLAsync($"**/Tasks/Details/{taskId}");
        await using (var db = fixture.OpenDb())
        {
            var assignees = await db.TaskAssignments.Where(item => item.TaskId == taskId)
                .Select(item => item.UserId).ToArrayAsync();
            Assert.Equal(new[] { managerId, workerId }.OrderBy(id => id), assignees.OrderBy(id => id));
        }

        await page.GotoAsync($"{fixture.BaseUrl}/Tasks/Edit/{taskId}");
        Assert.Equal($"{managerName}, {workerName}", await summary.InnerTextAsync());
        await toggle.ClickAsync();
        await manager.UncheckAsync();
        await toggle.ClickAsync();
        await page.Locator("#PercentComplete").FillAsync("0");
        await page.GetByRole(AriaRole.Button, new() { Name = "Lưu", Exact = true }).ClickAsync();
        await page.WaitForURLAsync($"**/Tasks/Details/{taskId}");
        await using (var db = fixture.OpenDb())
        {
            Assert.Equal(new[] { workerId }, await db.TaskAssignments.Where(item => item.TaskId == taskId)
                .Select(item => item.UserId).ToArrayAsync());
        }

        await page.GotoAsync($"{fixture.BaseUrl}/Tasks/Edit/{taskId}");
        Assert.Equal(workerName, await summary.InnerTextAsync());
        Assert.Equal(workerName, await toggle.GetAttributeAsync("title"));
        await toggle.ClickAsync();
        Assert.True(await worker.IsCheckedAsync());
        await worker.UncheckAsync();
        Assert.Equal("Chọn người phụ trách", await summary.InnerTextAsync());
        Assert.Null(await toggle.GetAttributeAsync("title"));
        Assert.Equal(initialHeight, (await toggle.BoundingBoxAsync())!.Height);
        await toggle.ClickAsync();
        await page.Locator("#PercentComplete").FillAsync("0");
        await page.GetByRole(AriaRole.Button, new() { Name = "Lưu", Exact = true }).ClickAsync();
        await page.WaitForURLAsync($"**/Tasks/Details/{taskId}");
        await using var verify = fixture.OpenDb();
        Assert.False(await verify.TaskAssignments.AnyAsync(item => item.TaskId == taskId));

        await using var noScriptContext = await fixture.Browser.NewContextAsync(new() { JavaScriptEnabled = false });
        var noScriptPage = await fixture.LoginAsync(noScriptContext, "Project Manager");
        await noScriptPage.GotoAsync($"{fixture.BaseUrl}/Tasks/Edit/{taskId}");
        Assert.True(await noScriptPage.Locator("#AssigneeIds").IsVisibleAsync());
        Assert.True(await noScriptPage.Locator("#assigneeDropdown").IsHiddenAsync());
    }

    [Fact]
    public async Task TaskForm_ActualDatePickersPersistOnCreateAndEdit()
    {
        var title = $"ACTUAL-DATES-{Guid.NewGuid():N}";
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Project Manager");
        await page.GotoAsync($"{fixture.BaseUrl}/Tasks/Create?projectId={fixture.ActiveId}");
        foreach (var field in new[] { "ActualStartDate", "ActualEndDate" })
        {
            var input = page.Locator($"#{field}");
            Assert.Equal("date", await input.GetAttributeAsync("type"));
            Assert.True(await input.IsEditableAsync());
            Assert.Equal("", await input.InputValueAsync());
        }
        await page.Locator("#Title").FillAsync(title);
        await page.Locator("#PercentComplete").FillAsync("0");
        var assigneeId = await page.Locator("#AssigneeIds option").Filter(new() { HasText = fixture.Emails["Project Manager"] })
            .GetAttributeAsync("value");
        await page.Locator("#AssigneeIds").SelectOptionAsync(assigneeId!);
        await page.Locator("#ActualStartDate").FillAsync("2026-10-12");
        await page.Locator("#ActualEndDate").FillAsync("2026-10-15");
        await page.GetByRole(AriaRole.Button, new() { Name = "Lưu", Exact = true }).ClickAsync();
        await page.WaitForURLAsync("**/Tasks/Details/*");
        int taskId;
        await using (var db = fixture.OpenDb())
        {
            var saved = await db.Tasks.SingleAsync(task => task.Title == title);
            taskId = saved.Id;
            Assert.Equal(new DateTime(2026, 10, 12), saved.ActualStartDate);
            Assert.Equal(new DateTime(2026, 10, 15), saved.ActualEndDate);
        }
        await page.GotoAsync($"{fixture.BaseUrl}/Tasks/Edit/{taskId}");
        Assert.Equal("date", await page.Locator("#ActualStartDate").GetAttributeAsync("type"));
        Assert.Equal("date", await page.Locator("#ActualEndDate").GetAttributeAsync("type"));
        Assert.Equal("2026-10-12", await page.Locator("#ActualStartDate").InputValueAsync());
        Assert.Equal("2026-10-15", await page.Locator("#ActualEndDate").InputValueAsync());
        await page.Locator("#ActualStartDate").FillAsync("2026-10-13");
        await page.Locator("#ActualEndDate").FillAsync("2026-10-16");
        await page.Locator("#PercentComplete").FillAsync("0");
        await page.GetByRole(AriaRole.Button, new() { Name = "Lưu", Exact = true }).ClickAsync();
        await page.WaitForURLAsync("**/Tasks/Details/*");
        await page.GotoAsync($"{fixture.BaseUrl}/Tasks/Edit/{taskId}");
        Assert.Equal("2026-10-13", await page.Locator("#ActualStartDate").InputValueAsync());
        Assert.Equal("2026-10-16", await page.Locator("#ActualEndDate").InputValueAsync());
        await using var verify = fixture.OpenDb();
        var edited = await verify.Tasks.SingleAsync(task => task.Id == taskId);
        Assert.Equal(new DateTime(2026, 10, 13), edited.ActualStartDate);
        Assert.Equal(new DateTime(2026, 10, 16), edited.ActualEndDate);
        Assert.Equal(ConstructionProjectManagement.Models.TaskStatus.Pending, edited.Status);
        Assert.Equal(0m, edited.PercentComplete);
    }

    [Fact]
    public async Task TaskForm_LoadsScopedOptionsAndReadOnlyControls()
    {
        var (active, outside, readOnly) = await SeedTasksAsync();
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Project Manager");
        var response = await page.GotoAsync($"{fixture.BaseUrl}/Tasks/Create");
        Assert.Equal(200, response!.Status);
        page.Dialog += async (_, dialog) => await dialog.AcceptAsync();
        await page.Locator("#taskProjectSelect").SelectOptionAsync(fixture.ActiveId.ToString());
        await page.WaitForURLAsync(url => url.Contains($"projectId={fixture.ActiveId}"));
        Assert.Contains("TASK05-ACTIVE", await page.Locator("#ParentTaskId").InnerTextAsync());
        Assert.DoesNotContain("TASK05-OUTSIDE", await page.Locator("#ParentTaskId").InnerTextAsync());
        Assert.DoesNotContain("UI-COMPLETED", await page.Locator("#taskProjectSelect").InnerTextAsync());
        await page.Locator("#taskProjectSelect").SelectOptionAsync("");
        await page.WaitForURLAsync(url => !url.Contains("projectId="));
        Assert.DoesNotContain("TASK05-ACTIVE", await page.Locator("#ParentTaskId").InnerTextAsync());

        await page.GotoAsync($"{fixture.BaseUrl}/Tasks/Details/{active}");
        Assert.Equal(1, await page.GetByRole(AriaRole.Link, new() { Name = "Cập nhật" }).CountAsync());
        await page.GotoAsync($"{fixture.BaseUrl}/Tasks/Details/{readOnly}");
        Assert.Equal(0, await page.GetByRole(AriaRole.Link, new() { Name = "Cập nhật" }).CountAsync());
        var denied = await context.APIRequest.GetAsync($"{fixture.BaseUrl}/Tasks/Details/{outside}", new() { MaxRedirects = 0 });
        Assert.Equal(404, denied.Status);
        denied = await context.APIRequest.GetAsync($"{fixture.BaseUrl}/Tasks/Edit/{readOnly}", new() { MaxRedirects = 0 });
        Assert.Equal(302, denied.Status);
        Assert.Contains("/Account/AccessDenied", denied.Headers["location"], StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("Admin", true, true, true)]
    [InlineData("Project Director", true, true, true)]
    [InlineData("Project Manager", true, true, true)]
    [InlineData("Site Manager", false, true, true)]
    [InlineData("Supervising Engineer", false, true, true)]
    [InlineData("Materials Staff", false, false, true)]
    [InlineData("Worker", false, true, true)]
    [InlineData("Client Representative", false, false, true)]
    [InlineData("AdminPM", true, true, true)]
    [InlineData("AdminPD", true, true, true)]
    public async Task RoleMatrix_TaskProgressAndQuality(string role, bool manageTask, bool progress, bool quality)
    {
        var marker = $"MATRIX-{role.Replace(" ", "-")}-{Guid.NewGuid():N}";
        int activeId;
        int outsideId;
        int inspectionId;
        var readOnlyIds = new List<int>();
        await using (var db = fixture.OpenDb())
        {
            var user = await db.Users.SingleAsync(item => item.Email == fixture.Emails[role]);
            var active = new TaskEntity
            {
                ProjectId = fixture.ActiveId, Title = marker, Priority = TaskPriority.High, RequiresInspection = true,
                PlannedStartDate = DateTime.UtcNow.Date, PlannedEndDate = DateTime.UtcNow.Date.AddDays(10),
                Assignments = [new TaskAssignment { UserId = user.Id }]
            };
            db.Tasks.Add(active);
            var outsideTask = new TaskEntity
            {
                ProjectId = fixture.OutsideId, Title = $"{marker}-OUTSIDE",
                PlannedStartDate = DateTime.UtcNow.Date, PlannedEndDate = DateTime.UtcNow.Date.AddDays(10)
            };
            db.Tasks.Add(outsideTask);
            foreach (var project in fixture.ReadOnlyProjects)
                db.Tasks.Add(new TaskEntity
                {
                    ProjectId = project.ProjectId, Title = $"{marker}-{project.Name}",
                    PlannedStartDate = DateTime.UtcNow.Date, PlannedEndDate = DateTime.UtcNow.Date.AddDays(10)
                });
            await db.SaveChangesAsync();
            activeId = active.Id;
            outsideId = outsideTask.Id;
            var requester = await db.Users.SingleAsync(item => item.Email ==
                fixture.Emails[role == "Project Manager" ? "Site Manager" : "Project Manager"]);
            var inspection = new InspectionRequest { ProjectId = fixture.ActiveId, TaskId = activeId,
                RequestedById = requester.Id, IsMaterialsRelated = role == "Materials Staff" };
            db.InspectionRequests.Add(inspection);
            db.RfiRequests.Add(new RfiRequest { ProjectId = fixture.ActiveId, Subject = $"{marker}-RFI",
                Question = "Customer exchange", CreatedById = requester.Id });
            await db.SaveChangesAsync();
            inspectionId = inspection.Id;
            readOnlyIds = await db.Tasks.Where(task => task.Title.StartsWith(marker + "-UI-"))
                .Select(task => task.Id).ToListAsync();
        }

        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, role);
        try
        {
            Assert.Equal(200, (await page.GotoAsync($"{fixture.BaseUrl}/Tasks?keyword={Uri.EscapeDataString(marker)}"))!.Status);
            Assert.Contains(marker, await page.Locator("main").InnerTextAsync());
            Assert.Equal(manageTask ? 1 : 0, await page.GetByRole(AriaRole.Link, new() { Name = "Tạo công việc" }).CountAsync());
            await page.Locator("#ProjectId").SelectOptionAsync(fixture.ActiveId.ToString());
            await page.Locator("#Status").SelectOptionAsync("0");
            await page.Locator("#Priority").SelectOptionAsync("2");
            await page.Locator(".table-search-bar input[type=search]").FillAsync(marker);
            await page.Locator(".table-search-bar button[type=submit]").ClickAsync();
            Assert.Equal(1, await page.Locator("tbody tr").CountAsync());
            Assert.Contains(marker, await page.Locator("tbody").InnerTextAsync());
            Assert.Contains("Chờ xử lý", await page.Locator("tbody").InnerTextAsync());
            Assert.Contains("Cao", await page.Locator("tbody").InnerTextAsync());
            Assert.Equal("2", await page.Locator("#Priority").InputValueAsync());
            Assert.Equal("0", await page.Locator("#Status").InputValueAsync());

            await page.GotoAsync($"{fixture.BaseUrl}/Tasks/Details/{activeId}");
            Assert.Equal(manageTask ? 1 : 0, await page.GetByRole(AriaRole.Link, new() { Name = "Cập nhật" }).CountAsync());
            foreach (var id in readOnlyIds)
            {
                Assert.Equal(200, (await page.GotoAsync($"{fixture.BaseUrl}/Tasks/Details/{id}"))!.Status);
                Assert.Equal(0, await page.GetByRole(AriaRole.Link, new() { Name = "Cập nhật" }).CountAsync());
            }
            Assert.Equal(3, readOnlyIds.Count);
            var outside = await context.APIRequest.GetAsync($"{fixture.BaseUrl}/Tasks?ProjectId={fixture.OutsideId}", new() { MaxRedirects = 0 });
            var outsideHtml = await outside.TextAsync();
            Assert.Equal(200, outside.Status);
            var global = role is "Admin" or "AdminPM" or "AdminPD";
            Assert.Equal(global, outsideHtml.Contains($"{marker}-OUTSIDE", StringComparison.Ordinal));
            var outsideDetails = await context.APIRequest.GetAsync($"{fixture.BaseUrl}/Tasks/Details/{outsideId}", new() { MaxRedirects = 0 });
            Assert.Equal(global ? 200 : 404, outsideDetails.Status);

            await page.GotoAsync($"{fixture.BaseUrl}/Progress?Keyword={Uri.EscapeDataString(marker)}");
            var activeRow = page.Locator("tbody tr").Filter(new() { HasText = marker })
                .Filter(new() { HasNotText = "-UI-" }).Filter(new() { HasNotText = $"{marker}-OUTSIDE" });
            var historyLink = activeRow.GetByRole(AriaRole.Link, new() { Name = "Lịch sử & trao đổi", Exact = true });
            Assert.Contains("btn-info", await historyLink.GetAttributeAsync("class"));
            Assert.Contains($"/Progress/Details/{activeId}", await historyLink.GetAttributeAsync("href"));
            Assert.Equal(progress ? 1 : 0, await activeRow.Locator("form").CountAsync());
            foreach (var project in fixture.ReadOnlyProjects)
                Assert.Equal(0, await page.Locator("tbody tr").Filter(new() { HasText = $"{marker}-{project.Name}" }).Locator("form").CountAsync());
            var token = await page.Locator("form[action*='/Account/Logout'] input[name='__RequestVerificationToken']").First.GetAttributeAsync("value");
            var readOnlyForm = context.APIRequest.CreateFormData();
            readOnlyForm.Append("__RequestVerificationToken", token!);
            readOnlyForm.Append("TaskId", readOnlyIds[0].ToString());
            readOnlyForm.Append("PercentComplete", "25");
            readOnlyForm.Append("Status", "InProgress");
            var blocked = await context.APIRequest.PostAsync($"{fixture.BaseUrl}/Progress/Update", new() { Form = readOnlyForm, MaxRedirects = 0 });
            Assert.Equal(role == "Worker" ? 404 : 302, blocked.Status);
            if (role != "Worker")
                Assert.Contains("/Account/AccessDenied", blocked.Headers["location"], StringComparison.OrdinalIgnoreCase);
            if (progress)
            {
                await activeRow.Locator("input[name=PercentComplete]").FillAsync("25");
                await activeRow.Locator("select[name=Status]").SelectOptionAsync("InProgress");
                await activeRow.GetByRole(AriaRole.Button, new() { Name = "Lưu tiến độ" }).ClickAsync();
                await using var verify = fixture.OpenDb();
                var changed = await verify.Tasks.SingleAsync(task => task.Id == activeId);
                Assert.Equal(25m, changed.PercentComplete);
                Assert.Equal(ConstructionProjectManagement.Models.TaskStatus.InProgress, changed.Status);
            }

            var qualityUrl = $"{fixture.BaseUrl}/Quality?Keyword={Uri.EscapeDataString(marker)}";
            var qualityResponse = await context.APIRequest.GetAsync(qualityUrl, new() { MaxRedirects = 0 });
            Assert.Equal(quality ? 200 : 302, qualityResponse.Status);
            if (quality)
            {
                var html = await qualityResponse.TextAsync();
                Assert.Contains(marker, html);
                await page.GotoAsync(qualityUrl);
                var form = page.Locator($"form[action$='/RecordInspection']:has(input[name=id][value='{inspectionId}'])");
                Assert.Equal(role is "Client Representative" or "Worker" or "Materials Staff" ? 0 : 1, await form.CountAsync());
                if (role == "Client Representative")
                {
                    Assert.DoesNotContain("TASK05-INCIDENT", html);
                    Assert.Contains($"{marker}-RFI", html);
                    await page.Locator("[data-quality-tab=quality-rfi]").ClickAsync();
                    Assert.Equal(1, await page.GetByRole(AriaRole.Link, new() { Name = "Tạo RFI", Exact = true }).CountAsync());
                    Assert.DoesNotContain("/Quality/RecordInspection", html);
                }
            }
        }
        catch
        {
            fixture.SaveLog($"task05-{role.Replace(" ", "-")}");
            await page.ScreenshotAsync(new() { Path = Path.Combine(fixture.Root, "tests", "WbsUi.Tests", "TestResults", $"task05-{role.Replace(" ", "-")}.png") });
            throw;
        }
    }

    [Theory]
    [InlineData("Worker")]
    [InlineData("Supervising Engineer")]
    public async Task Progress_UnassignedUserCannotPost(string role)
    {
        var (active, _, _) = await SeedTasksAsync();
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, role);
        await page.GotoAsync($"{fixture.BaseUrl}/Progress");
        var row = page.Locator("tbody tr").Filter(new() { Has = page.Locator($"input[name=TaskId][value='{active}']") });
        Assert.Equal(0, await row.CountAsync());
        var token = await page.Locator("form[action*='/Account/Logout'] input[name='__RequestVerificationToken']").First.GetAttributeAsync("value");
        var form = context.APIRequest.CreateFormData();
        form.Append("__RequestVerificationToken", token!);
        form.Append("TaskId", active.ToString());
        form.Append("PercentComplete", "25");
        form.Append("Status", "InProgress");
        var response = await context.APIRequest.PostAsync($"{fixture.BaseUrl}/Progress/Update", new() { Form = form, MaxRedirects = 0 });
        Assert.Equal(role == "Worker" ? 404 : 302, response.Status);
        if (role != "Worker")
            Assert.Contains("/Account/AccessDenied", response.Headers["location"], StringComparison.OrdinalIgnoreCase);
        await using var db = fixture.OpenDb();
        Assert.Equal(0m, (await db.Tasks.SingleAsync(task => task.Id == active)).PercentComplete);
    }

    [Theory]
    [InlineData("Admin", true)]
    [InlineData("Project Director", false)]
    [InlineData("Project Manager", false)]
    public async Task Completion_OpenTasksRespectScope(string role, bool global)
    {
        var marker = $"COMPLETION-{Guid.NewGuid():N}";
        await using (var db = fixture.OpenDb())
        {
            db.Tasks.AddRange(
                new TaskEntity { ProjectId = fixture.ActiveId, Title = $"{marker}-ACTIVE", PlannedEndDate = DateTime.UtcNow.AddDays(1) },
                new TaskEntity { ProjectId = fixture.OutsideId, Title = $"{marker}-OUTSIDE", PlannedEndDate = DateTime.UtcNow.AddDays(1) });
            await db.SaveChangesAsync();
        }
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, role);
        Assert.Equal(200, (await page.GotoAsync($"{fixture.BaseUrl}/Completion?taskKeyword={marker}#completion-tasks"))!.Status);
        var text = await page.Locator("#completion-tasks").InnerTextAsync();
        Assert.Contains($"{marker}-ACTIVE", text);
        Assert.Equal(global, text.Contains($"{marker}-OUTSIDE", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("Inactive")]
    [InlineData("Mismatch")]
    [InlineData("InactiveMember")]
    public async Task ScopeEdgeCases_AreEnforced(string role)
    {
        var (active, outside, _) = await SeedTasksAsync();
        int inactiveMemberTask;
        await using (var db = fixture.OpenDb())
        {
            var inactiveTask = new TaskEntity { ProjectId = fixture.InactiveMemberId, Title = "TASK05-INACTIVE-MEMBER" };
            db.Tasks.Add(inactiveTask);
            await db.SaveChangesAsync();
            inactiveMemberTask = inactiveTask.Id;
        }
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, role);
        var response = await context.APIRequest.GetAsync($"{fixture.BaseUrl}/Tasks", new() { MaxRedirects = 0 });
        if (role == "Inactive")
        {
            Assert.Equal(302, response.Status);
            return;
        }
        Assert.Equal(200, response.Status);
        Assert.DoesNotContain("TASK05-OUTSIDE", await response.TextAsync());
        var task = await context.APIRequest.GetAsync($"{fixture.BaseUrl}/Tasks/Details/{outside}", new() { MaxRedirects = 0 });
        Assert.Equal(404, task.Status);
        if (role == "Mismatch")
        {
            var quality = await context.APIRequest.GetAsync($"{fixture.BaseUrl}/Quality", new() { MaxRedirects = 0 });
            Assert.DoesNotContain("TASK05-ACTIVE", await quality.TextAsync());
            Assert.Equal(404, (await context.APIRequest.GetAsync($"{fixture.BaseUrl}/Tasks/Details/{active}", new() { MaxRedirects = 0 })).Status);
        }
        if (role == "InactiveMember")
            Assert.Equal(404, (await context.APIRequest.GetAsync($"{fixture.BaseUrl}/Tasks/Details/{inactiveMemberTask}", new() { MaxRedirects = 0 })).Status);
    }

    [Fact]
    public async Task ProgressAndQuality_ClientCannotInspectButSeesScopedRfisAndInspections()
    {
        var (active, _, _) = await SeedTasksAsync();
        await using (var db = fixture.OpenDb())
        {
            var user = await db.Users.SingleAsync(item => item.Email == fixture.Emails["Project Manager"]);
            db.InspectionRequests.Add(new InspectionRequest
            {
                ProjectId = fixture.ActiveId, TaskId = active, RequestedById = user.Id
            });
            db.Incidents.Add(new Incident
            {
                ProjectId = fixture.ActiveId, Title = "TASK05-INCIDENT", Description = "D",
                ReportedById = user.Id
            });
            db.RfiRequests.Add(new RfiRequest
            {
                ProjectId = fixture.ActiveId, Subject = "TASK05-RFI", Question = "Q",
                CreatedById = user.Id
            });
            await db.SaveChangesAsync();
        }

        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Client Representative");
        var response = await page.GotoAsync($"{fixture.BaseUrl}/Progress");
        Assert.Equal(200, response!.Status);
        Assert.Equal(0, await page.Locator("main form[action$='/Progress/Update']").CountAsync());
        response = await page.GotoAsync($"{fixture.BaseUrl}/Quality?Keyword=TASK05#quality-inspection");
        Assert.Equal(200, response!.Status);
        Assert.Contains("TASK05-ACTIVE", await page.Locator("#quality-inspection").InnerTextAsync());
        await page.GetByRole(AriaRole.Link, new() { Name = "RFI", Exact = true }).ClickAsync();
        var main = await page.Locator("main").InnerTextAsync();
        Assert.DoesNotContain("TASK05-INCIDENT", main);
        Assert.Contains("TASK05-RFI", await page.Locator("#quality-rfi").InnerTextAsync());
        Assert.Equal(1, await page.GetByRole(AriaRole.Link, new() { Name = "Tạo RFI", Exact = true }).CountAsync());
        Assert.Equal(0, await page.Locator("main form[action$='/RecordInspection']").CountAsync());
        var denied = await context.APIRequest.GetAsync($"{fixture.BaseUrl}/Quality/CreateInspection", new() { MaxRedirects = 0 });
        Assert.Equal(302, denied.Status);
        Assert.Contains("/Account/AccessDenied", denied.Headers["location"], StringComparison.OrdinalIgnoreCase);
    }

    private async Task<(int Active, int Outside, int ReadOnly)> SeedTasksAsync()
    {
        await using var db = fixture.OpenDb();
        TaskEntity NewTask(int projectId, string title) => new()
        {
            ProjectId = projectId,
            Title = title,
            RequiresInspection = true,
            PlannedStartDate = DateTime.UtcNow.Date,
            PlannedEndDate = DateTime.UtcNow.Date.AddDays(10)
        };
        var active = NewTask(fixture.ActiveId, "TASK05-ACTIVE");
        var outside = NewTask(fixture.OutsideId, "TASK05-OUTSIDE");
        var readOnly = NewTask(fixture.ReadOnlyProjects.Single(project => project.Name == "UI-COMPLETED").ProjectId, "TASK05-READONLY");
        db.Tasks.AddRange(active, outside, readOnly);
        await db.SaveChangesAsync();
        return (active.Id, outside.Id, readOnly.Id);
    }
}
