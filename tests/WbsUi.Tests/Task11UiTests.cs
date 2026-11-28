using ConstructionProjectManagement.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using TaskEntity = ConstructionProjectManagement.Models.Task;
using TaskStatus = ConstructionProjectManagement.Models.TaskStatus;
using Task = System.Threading.Tasks.Task;

namespace WbsUi.Tests;

public sealed class Task11UiTests(WbsUiFixture fixture) : IClassFixture<WbsUiFixture>
{
    [Theory]
    [InlineData("Admin", true, true, true, true, true)]
    [InlineData("Project Director", true, true, true, true, true)]
    [InlineData("Project Manager", true, true, true, true, true)]
    [InlineData("Site Manager", true, true, true, true, false)]
    [InlineData("Supervising Engineer", true, true, true, true, true)]
    [InlineData("Materials Staff", true, false, false, true, false)]
    [InlineData("Worker", true, false, false, false, false)]
    [InlineData("Client Representative", false, true, false, true, true)]
    public async Task EightRoles_ScopedRowsButtonsDirectUrlsPrintAndDocumentAccess(
        string role, bool createIncident, bool createRfi, bool recordInspection, bool viewRfi, bool print)
    {
        var marker = $"T11-{Guid.NewGuid():N}";
        int incidentId, rfiId, pendingId, acceptedId, outsideId, documentId;
        var fileName = $"{marker}.pdf";
        var directory = Path.Combine(fixture.Root, "App_Data", "Documents");
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, fileName);
        await File.WriteAllTextAsync(path, "%PDF-1.4\nTASK11 approved minutes\n%%EOF");
        try
        {
            await using (var db = fixture.OpenDb())
            {
                var actor = await db.Users.SingleAsync(item => item.Email == fixture.Emails[role]);
                var requester = await db.Users.SingleAsync(item => item.Email == fixture.Emails[
                    role == "Project Manager" ? "Site Manager" : "Project Manager"]);
                var worker = await db.Users.SingleAsync(item => item.Email == fixture.Emails["Worker"]);
                var client = await db.Users.SingleAsync(item => item.Email == fixture.Emails["Client Representative"]);
                var verifier = await db.Users.SingleAsync(item => item.Email == fixture.Emails["Supervising Engineer"]);
                var pendingTask = new TaskEntity
                { ProjectId = fixture.ActiveId, Title = $"{marker}-TASK", Status = TaskStatus.PendingInspection,
                    PercentComplete = 100, RequiresInspection = true, PlannedEndDate = DateTime.UtcNow.AddDays(10),
                    Assignments = [new TaskAssignment { UserId = worker.Id }] };
                var acceptedTask = new TaskEntity
                { ProjectId = fixture.ActiveId, Title = $"{marker}-ACCEPTED", Status = TaskStatus.Completed,
                    PercentComplete = 100, RequiresInspection = true, PlannedEndDate = DateTime.UtcNow.AddDays(10),
                    Assignments = [new TaskAssignment { UserId = worker.Id }] };
                db.Tasks.AddRange(pendingTask, acceptedTask);
                await db.SaveChangesAsync();
                var incident = new Incident { ProjectId = fixture.ActiveId, TaskId = pendingTask.Id,
                    Title = $"{marker}-INCIDENT", Description = "Internal material incident", Category = IncidentCategory.Materials,
                    IsInternal = true, ReportedById = requester.Id };
                var rfi = new RfiRequest { ProjectId = fixture.ActiveId, Subject = $"{marker}-RFI", Question = "Technical question",
                    CreatedById = requester.Id, IsMaterialsRelated = true, AssignedToId = actor.Id };
                var pending = new InspectionRequest { ProjectId = fixture.ActiveId, TaskId = pendingTask.Id,
                    RequestedById = requester.Id, IsMaterialsRelated = true };
                var document = new ProjectDocument
                {
                    ProjectId = fixture.ActiveId, DocumentCode = marker, Title = "Approved minutes",
                    Category = "Other", CategoryId = await db.DocumentCategories.Where(item => item.Code == "Other").Select(item => item.Id).SingleAsync(),
                    FileName = fileName, StoredFileName = fileName, ContentType = "application/pdf",
                    UploadedById = requester.Id, CreatedByUserId = requester.Id, ApprovalStatus = DocumentApprovalStatus.Approved,
                    Versions = [new DocumentVersion
                    { OriginalFileName = fileName, StoredFileName = fileName, RelativeStoragePath = $"Documents/{fileName}",
                        ContentType = "application/pdf", FileExtension = ".pdf", UploadedById = requester.Id,
                        CreatedByUserId = requester.Id, ApprovalStatus = DocumentApprovalStatus.Approved, VersionNumber = 1 }]
                };
                db.ProjectDocuments.Add(document);
                db.Incidents.Add(incident);
                db.RfiRequests.Add(rfi);
                db.InspectionRequests.Add(pending);
                var outside = new Incident { ProjectId = fixture.OutsideId, Title = $"{marker}-OUTSIDE",
                    Description = "Outside", ReportedById = requester.Id };
                db.Incidents.Add(outside);
                await db.SaveChangesAsync();
                var accepted = new InspectionRequest { ProjectId = fixture.ActiveId, TaskId = acceptedTask.Id,
                    RequestedById = requester.Id, Result = InspectionResult.Passed, IsMaterialsRelated = true,
                    InspectedById = verifier.Id, InspectedAt = DateTime.UtcNow,
                    AcceptedById = verifier.Id, AcceptedAt = DateTime.UtcNow, AssignedAcceptanceToId = client.Id,
                    AcceptanceDocumentVersionId = document.Versions.Single().Id };
                db.InspectionRequests.Add(accepted);
                await db.SaveChangesAsync();
                db.QualityDocumentLinks.Add(new QualityDocumentLink { InspectionRequestId = accepted.Id,
                    ProjectDocumentId = document.Id, DocumentVersionId = document.Versions.Single().Id, LinkedById = requester.Id });
                await db.SaveChangesAsync();
                incidentId = incident.Id; rfiId = rfi.Id; pendingId = pending.Id;
                acceptedId = accepted.Id; outsideId = outside.Id; documentId = document.Id;
            }
            await using var context = await fixture.Browser.NewContextAsync();
            var page = await fixture.LoginAsync(context, role);
            Assert.Equal(200, (await page.GotoAsync($"{fixture.BaseUrl}/Quality?Keyword={marker}"))!.Status);
            Assert.Equal(createIncident ? 1 : 0, await page.GetByRole(AriaRole.Link, new() { Name = "Tạo sự cố", Exact = true }).CountAsync());
            Assert.Equal(createRfi ? 1 : 0, await page.GetByRole(AriaRole.Link, new() { Name = "Tạo RFI", Exact = true }).CountAsync());
            Assert.Equal(recordInspection ? 1 : 0, await page.GetByRole(AriaRole.Link, new() { Name = "Tạo nghiệm thu", Exact = true }).CountAsync());
            var html = await page.Locator("main").InnerTextAsync();
            Assert.Equal(role != "Client Representative", html.Contains($"{marker}-INCIDENT", StringComparison.Ordinal));
            Assert.Equal(viewRfi, html.Contains($"{marker}-RFI", StringComparison.Ordinal));
            Assert.Contains($"{marker}-TASK", html);
            Assert.Equal(role == "Client Representative" ? 404 : 200,
                (await context.APIRequest.GetAsync($"{fixture.BaseUrl}/Quality/Details/{incidentId}?kind=Incident", new() { MaxRedirects = 0 })).Status);
            Assert.Equal(viewRfi ? 200 : 404,
                (await context.APIRequest.GetAsync($"{fixture.BaseUrl}/Quality/Details/{rfiId}?kind=Rfi", new() { MaxRedirects = 0 })).Status);
            Assert.Equal(role == "Admin" ? 200 : 404,
                (await context.APIRequest.GetAsync($"{fixture.BaseUrl}/Quality/Details/{outsideId}?kind=Incident", new() { MaxRedirects = 0 })).Status);
            await page.GotoAsync($"{fixture.BaseUrl}/Quality/Details/{pendingId}?kind=Inspection");
            Assert.Equal(recordInspection ? 1 : 0, await page.Locator("form[action$='/RecordInspection']").CountAsync());
            Assert.Equal(0, await page.GetByRole(AriaRole.Link, new() { Name = "In / Xuất PDF biên bản A4" }).CountAsync());
            await page.GotoAsync($"{fixture.BaseUrl}/Quality/Details/{acceptedId}?kind=Inspection");
            Assert.Equal(print ? 1 : 0, await page.GetByRole(AriaRole.Link, new() { Name = "In / Xuất PDF biên bản A4" }).CountAsync());
            var printed = await context.APIRequest.GetAsync($"{fixture.BaseUrl}/Quality/Print/{acceptedId}", new() { MaxRedirects = 0 });
            Assert.Equal(print ? 200 : 302, printed.Status);
            if (print)
            {
                Assert.Contains("size: A4", await printed.TextAsync());
                await page.GotoAsync($"{fixture.BaseUrl}/Quality/Print/{acceptedId}");
                var pdf = await page.PdfAsync(new() { PreferCSSPageSize = true });
                Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(pdf, 0, 4));
            }
            Assert.Equal(200, (await context.APIRequest.GetAsync($"{fixture.BaseUrl}/Documents/Download/{documentId}?version=1")).Status);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task IncidentAndRfiForms_ValidateAndPersistWorkflowInVietnameseTimezone()
    {
        var marker = $"T11-FORM-{Guid.NewGuid():N}";
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Project Manager");
        await page.GotoAsync($"{fixture.BaseUrl}/Quality/CreateIncident");
        await page.Locator("#ProjectId").SelectOptionAsync(fixture.ActiveId.ToString());
        await page.Locator("#Title").FillAsync(marker);
        await page.Locator("#Description").FillAsync("Sự cố hiện trường");
        await page.Locator("#Category").SelectOptionAsync(((int)IncidentCategory.Safety).ToString());
        var futureLocal = DateTime.UtcNow.AddHours(7).AddDays(1).ToString("yyyy-MM-ddTHH:mm");
        await page.Locator("#OccurredAt").FillAsync(futureLocal);
        await page.GetByRole(AriaRole.Button, new() { Name = "Lưu", Exact = true }).ClickAsync();
        Assert.Contains("tương lai", await page.Locator(".validation-summary-errors").InnerTextAsync());
        Assert.Equal(futureLocal, await page.Locator("#OccurredAt").InputValueAsync());
        await page.Locator("#OccurredAt").FillAsync(DateTime.UtcNow.AddHours(7).AddMinutes(-10).ToString("yyyy-MM-ddTHH:mm"));
        await page.GetByRole(AriaRole.Button, new() { Name = "Lưu", Exact = true }).ClickAsync();
        await page.WaitForURLAsync("**/Quality");
        int id;
        await using (var db = fixture.OpenDb()) id = (await db.Incidents.SingleAsync(item => item.Title == marker)).Id;
        await page.GotoAsync($"{fixture.BaseUrl}/Quality/Details/{id}?kind=Incident");
        Assert.Contains("UTC+07", await page.Locator("main").InnerTextAsync());
        var assign = page.Locator("form[action$='/UpdateIncident']:has(input[name=Action][value=Assign])");
        string workerId;
        await using (var db = fixture.OpenDb()) workerId = (await db.Users.SingleAsync(item => item.Email == fixture.Emails["Worker"])).Id;
        await assign.Locator("select[name=AssignedToId]").SelectOptionAsync(workerId);
        await assign.Locator("input[name=DueAt]").FillAsync(DateTime.UtcNow.AddHours(7).AddDays(1).ToString("yyyy-MM-ddTHH:mm"));
        await assign.GetByRole(AriaRole.Button, new() { Name = "Phân công xử lý" }).ClickAsync();
        Assert.Equal(1, await page.Locator(".alert-success").CountAsync());
        await using (var db = fixture.OpenDb())
        {
            var incident = await db.Incidents.SingleAsync(item => item.Id == id);
            Assert.Equal(IncidentStatus.InProgress, incident.Status);
            Assert.Equal(workerId, incident.AssignedToId);
            Assert.Equal(2, await db.IncidentHistories.CountAsync(item => item.IncidentId == id));
        }
        await page.GotoAsync($"{fixture.BaseUrl}/Quality/CreateRfi");
        await page.Locator("#ProjectId").SelectOptionAsync(fixture.ActiveId.ToString());
        await page.Locator("#Subject").FillAsync(marker);
        await page.Locator("#Question").FillAsync("Cần làm rõ bản vẽ");
        await page.Locator("#DueAt").FillAsync(DateTime.UtcNow.AddHours(7).AddDays(2).ToString("yyyy-MM-ddTHH:mm"));
        await page.GetByRole(AriaRole.Button, new() { Name = "Lưu RFI" }).ClickAsync();
        await page.WaitForURLAsync("**/Quality");
        await using (var db = fixture.OpenDb()) id = (await db.RfiRequests.SingleAsync(item => item.Subject == marker)).Id;
        await page.GotoAsync($"{fixture.BaseUrl}/Quality/RespondRfi/{id}");
        Assert.Contains("Cần làm rõ bản vẽ", await page.Locator("main").InnerTextAsync());
        await page.Locator("#Response").FillAsync("Đã làm rõ thông số");
        await page.GetByRole(AriaRole.Button, new() { Name = "Lưu phản hồi" }).ClickAsync();
        await page.GotoAsync($"{fixture.BaseUrl}/Quality/Details/{id}?kind=Rfi");
        Assert.Contains("Đã làm rõ thông số", await page.Locator("main").InnerTextAsync());
        await page.GetByRole(AriaRole.Button, new() { Name = "Chấp nhận phản hồi mới nhất và đóng" }).ClickAsync();
        Assert.Equal(1, await page.Locator(".alert-success").CountAsync());
        await using var verify = fixture.OpenDb();
        Assert.Equal(RfiStatus.Closed, (await verify.RfiRequests.SingleAsync(item => item.Id == id)).Status);
        Assert.True((await verify.RfiResponses.SingleAsync(item => item.RfiRequestId == id)).IsAccepted);
    }

    [Fact]
    public async Task IndependentInspectionPunchVerificationAndFormalAcceptance_WorkThroughActualUi()
    {
        var marker = $"T11-ACCEPT-{Guid.NewGuid():N}";
        int taskId;
        string workerId, requesterId, verifierId;
        await using (var db = fixture.OpenDb())
        {
            requesterId = (await db.Users.SingleAsync(item => item.Email == fixture.Emails["Site Manager"])).Id;
            verifierId = (await db.Users.SingleAsync(item => item.Email == fixture.Emails["Supervising Engineer"])).Id;
            workerId = (await db.Users.SingleAsync(item => item.Email == fixture.Emails["Worker"])).Id;
            var task = new TaskEntity { ProjectId = fixture.ActiveId, Title = marker,
                RequiresInspection = true, Status = TaskStatus.InProgress, PercentComplete = 80,
                PlannedEndDate = DateTime.UtcNow.AddDays(10), Assignments = [new TaskAssignment { UserId = workerId }] };
            db.Tasks.Add(task);
            await db.SaveChangesAsync();
            taskId = task.Id;
        }
        await using var requesterContext = await fixture.Browser.NewContextAsync();
        var requesterPage = await fixture.LoginAsync(requesterContext, "Site Manager");
        await requesterPage.GotoAsync($"{fixture.BaseUrl}/Quality/CreateInspection");
        await requesterPage.Locator("#TaskId").SelectOptionAsync(taskId.ToString());
        await requesterPage.Locator("#ChecklistSummary").FillAsync("Kiểm tra chất lượng công việc");
        await requesterPage.GetByRole(AriaRole.Button, new() { Name = "Tạo yêu cầu", Exact = true }).ClickAsync();
        await requesterPage.WaitForURLAsync("**/Quality");
        int id;
        Guid stamp;
        await using (var db = fixture.OpenDb())
        {
            var request = await db.InspectionRequests.SingleAsync(item => item.TaskId == taskId);
            id = request.Id; stamp = request.RowVersion;
        }
        var url = $"{fixture.BaseUrl}/Quality/Details/{id}?kind=Inspection";
        await requesterPage.GotoAsync(url);
        Assert.Equal(0, await requesterPage.Locator("form[action$='/RecordInspection']").CountAsync());
        var self = requesterContext.APIRequest.CreateFormData();
        self.Append("__RequestVerificationToken", (await requesterPage.Locator("form[action*='/Account/Logout'] input[name=__RequestVerificationToken]").First.GetAttributeAsync("value"))!);
        self.Append("id", id.ToString()); self.Append("RowVersion", stamp.ToString()); self.Append("Result", "Passed");
        var denied = await requesterContext.APIRequest.PostAsync($"{fixture.BaseUrl}/Quality/RecordInspection", new() { Form = self, MaxRedirects = 0 });
        Assert.Equal(302, denied.Status);
        Assert.Contains("AccessDenied", denied.Headers["location"]);
        await using var verifierContext = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(verifierContext, "Supervising Engineer");
        await page.GotoAsync(url);
        var record = page.Locator("form[action$='/RecordInspection']");
        await record.Locator("select[name=Result]").SelectOptionAsync("Passed");
        await record.Locator("input[name=Notes]").FillAsync("Đạt yêu cầu kỹ thuật");
        await record.GetByRole(AriaRole.Button, new() { Name = "Lưu kết quả kiểm tra" }).ClickAsync();
        await page.GotoAsync(url);
        int versionId;
        var fileName = $"{marker}.pdf";
        var directory = Path.Combine(fixture.Root, "App_Data", "Documents");
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, fileName);
        await File.WriteAllTextAsync(path, "%PDF-1.4\nTASK11 minutes\n%%EOF");
        try
        {
            await using (var db = fixture.OpenDb())
            {
                Assert.Equal(TaskStatus.Completed, (await db.Tasks.SingleAsync(item => item.Id == taskId)).Status);
                var document = new ProjectDocument { ProjectId = fixture.ActiveId, DocumentCode = marker, Title = "Biên bản",
                    Category = "Minutes", FileName = fileName, StoredFileName = fileName, ContentType = "application/pdf",
                    UploadedById = requesterId, CreatedByUserId = requesterId, ApprovedById = verifierId,
                    ApprovalStatus = DocumentApprovalStatus.Approved,
                    Versions = [new DocumentVersion { OriginalFileName = fileName, StoredFileName = fileName,
                        RelativeStoragePath = $"Documents/{fileName}", ContentType = "application/pdf", FileExtension = ".pdf",
                        UploadedById = requesterId, CreatedByUserId = requesterId, VersionNumber = 1,
                        ApprovalStatus = DocumentApprovalStatus.Approved }] };
                db.ProjectDocuments.Add(document);
                await db.SaveChangesAsync();
                versionId = document.Versions.Single().Id;
            }
            await page.ReloadAsync();
            var evidence = page.Locator("form[action$='/LinkDocument']");
            await evidence.Locator("select[name=DocumentVersionId]").SelectOptionAsync(versionId.ToString());
            await evidence.GetByRole(AriaRole.Button, new() { Name = "Liên kết minh chứng" }).ClickAsync();
            var add = page.Locator("form[action$='/SavePunchItem']").Filter(new() { Has = page.Locator("textarea[name=Description]") });
            await add.Locator("textarea[name=Description]").FillAsync("Hoàn thiện tồn tại");
            await add.GetByRole(AriaRole.Button, new() { Name = "Thêm đầu việc" }).ClickAsync();
            var assign = page.Locator("form[action$='/SavePunchItem']:has(input[name=Status][value=InProgress])");
            await assign.Locator("select[name=AssignedToId]").SelectOptionAsync(workerId);
            await assign.Locator("input[name=DueDate]").FillAsync(DateTime.UtcNow.AddHours(7).AddDays(1).ToString("yyyy-MM-ddTHH:mm"));
            await assign.GetByRole(AriaRole.Button, new() { Name = "Phân công / chuyển giao" }).ClickAsync();
            var acceptance = page.Locator("form[action$='/AcceptInspection']");
            await acceptance.Locator("select[name=DocumentVersionId]").SelectOptionAsync(versionId.ToString());
            await acceptance.GetByRole(AriaRole.Button, new() { Name = "Xác nhận nghiệm thu chính thức" }).ClickAsync();
            Assert.Contains("chưa được xác minh", await page.Locator(".alert-danger").InnerTextAsync());
            await using var workerContext = await fixture.Browser.NewContextAsync();
            var workerPage = await fixture.LoginAsync(workerContext, "Worker");
            await workerPage.GotoAsync(url);
            var resolve = workerPage.Locator("form[action$='/SavePunchItem']:has(input[name=Status][value=Resolved])");
            await resolve.Locator("input[name=Note]").FillAsync("Đã hoàn thiện");
            await resolve.GetByRole(AriaRole.Button, new() { Name = "Báo khắc phục" }).ClickAsync();
            Assert.Equal(0, await workerPage.Locator("form[action$='/SavePunchItem']:has(input[name=Status][value=Verified])").CountAsync());
            await page.ReloadAsync();
            var verify = page.Locator("form[action$='/SavePunchItem']:has(input[name=Status][value=Verified])");
            await verify.Locator("input[name=Note]").FillAsync("Đã kiểm tra độc lập");
            await verify.GetByRole(AriaRole.Button, new() { Name = "Xác minh", Exact = true }).ClickAsync();
            acceptance = page.Locator("form[action$='/AcceptInspection']");
            await acceptance.Locator("select[name=DocumentVersionId]").SelectOptionAsync(versionId.ToString());
            await acceptance.GetByRole(AriaRole.Button, new() { Name = "Xác nhận nghiệm thu chính thức" }).ClickAsync();
            Assert.Equal(1, await page.Locator(".alert-success").CountAsync());
            Assert.Equal(1, await page.GetByRole(AriaRole.Link, new() { Name = "In / Xuất PDF biên bản A4" }).CountAsync());
            await using var check = fixture.OpenDb();
            var accepted = await check.InspectionRequests.SingleAsync(item => item.Id == id);
            Assert.Equal(verifierId, accepted.AcceptedById);
            Assert.NotEqual(accepted.RequestedById, accepted.AcceptedById);
            Assert.Equal(8, await check.InspectionHistories.CountAsync(item => item.InspectionRequestId == id));
            Assert.Equal(4, await check.PunchListHistories.CountAsync(item => item.PunchListItem.InspectionRequestId == id));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task ClientAdminUnion_StaysCustomerScopedAndRechecksDatabaseRolesAndMembership()
    {
        int internalId, outsideId, visibleId;
        string userId, roleId;
        await using (var db = fixture.OpenDb())
        {
            var client = await db.Users.SingleAsync(item => item.Email == fixture.Emails["Client Representative"]);
            userId = client.Id;
            roleId = await db.Roles.Where(item => item.Name == "Admin").Select(item => item.Id).SingleAsync();
            db.UserRoles.Add(new Microsoft.AspNetCore.Identity.IdentityUserRole<string> { UserId = userId, RoleId = roleId });
            var outside = new Project { ProjectCode = $"T11-OTHER-{Guid.NewGuid():N}", Name = "Other client",
                ClientName = "Client B", Status = ProjectStatus.InProgress };
            db.Projects.Add(outside);
            await db.SaveChangesAsync();
            db.ProjectMembers.Add(new ProjectMember { ProjectId = outside.Id, UserId = userId, IsActive = true });
            var insideIncident = new Incident { ProjectId = fixture.ActiveId, Title = "Internal union record",
                Description = "Internal", IsInternal = true, ReportedById = userId };
            var outsideIncident = new Incident { ProjectId = outside.Id, Title = "Other customer",
                Description = "Outside", IsInternal = false, ReportedById = userId };
            var visible = new Incident { ProjectId = fixture.ActiveId, Title = "Visible customer record",
                Description = "Visible", IsInternal = false, ReportedById = userId };
            db.Incidents.AddRange(insideIncident, outsideIncident, visible);
            await db.SaveChangesAsync();
            internalId = insideIncident.Id; outsideId = outsideIncident.Id; visibleId = visible.Id;
        }
        try
        {
            await using var context = await fixture.Browser.NewContextAsync();
            var page = await fixture.LoginAsync(context, "Client Representative");
            Assert.Equal(200, (await context.APIRequest.GetAsync($"{fixture.BaseUrl}/Quality/Details/{internalId}?kind=Incident")).Status);
            Assert.Equal(404, (await context.APIRequest.GetAsync($"{fixture.BaseUrl}/Quality/Details/{outsideId}?kind=Incident")).Status);
            await using (var db = fixture.OpenDb())
            {
                db.UserRoles.Remove(await db.UserRoles.SingleAsync(item => item.UserId == userId && item.RoleId == roleId));
                await db.SaveChangesAsync();
            }
            Assert.Equal(404, (await context.APIRequest.GetAsync($"{fixture.BaseUrl}/Quality/Details/{internalId}?kind=Incident")).Status);
            var denied = await context.APIRequest.GetAsync($"{fixture.BaseUrl}/Quality/CreateInspection", new() { MaxRedirects = 0 });
            Assert.Equal(302, denied.Status);
            Assert.Contains("AccessDenied", denied.Headers["location"]);
            Assert.Equal(200, (await context.APIRequest.GetAsync($"{fixture.BaseUrl}/Quality/Details/{visibleId}?kind=Incident")).Status);
            await using (var db = fixture.OpenDb())
            {
                (await db.ProjectMembers.SingleAsync(item => item.UserId == userId && item.ProjectId == fixture.ActiveId)).IsActive = false;
                await db.SaveChangesAsync();
            }
            Assert.Equal(404, (await context.APIRequest.GetAsync($"{fixture.BaseUrl}/Quality/Details/{visibleId}?kind=Incident")).Status);
            await using (var db = fixture.OpenDb())
            {
                (await db.ProjectMembers.SingleAsync(item => item.UserId == userId && item.ProjectId == fixture.ActiveId)).IsActive = true;
                await db.SaveChangesAsync();
            }
            Assert.Equal(200, (await context.APIRequest.GetAsync($"{fixture.BaseUrl}/Quality/Details/{visibleId}?kind=Incident")).Status);
            await using (var db = fixture.OpenDb())
            {
                (await db.Users.SingleAsync(item => item.Id == userId)).IsActive = false;
                await db.SaveChangesAsync();
            }
            denied = await context.APIRequest.GetAsync($"{fixture.BaseUrl}/Quality/Details/{visibleId}?kind=Incident", new() { MaxRedirects = 0 });
            Assert.Equal(404, denied.Status);
            Assert.DoesNotContain("Visible customer record", await denied.TextAsync());
            denied = await context.APIRequest.GetAsync($"{fixture.BaseUrl}/Quality", new() { MaxRedirects = 0 });
            Assert.Equal(302, denied.Status);
            Assert.Contains("AccessDenied", denied.Headers["location"]);
        }
        finally
        {
            await using var db = fixture.OpenDb();
            var admin = await db.UserRoles.SingleOrDefaultAsync(item => item.UserId == userId && item.RoleId == roleId);
            if (admin is not null) db.UserRoles.Remove(admin);
            (await db.ProjectMembers.SingleAsync(item => item.UserId == userId && item.ProjectId == fixture.ActiveId)).IsActive = true;
            (await db.Users.SingleAsync(item => item.Id == userId)).IsActive = true;
            await db.SaveChangesAsync();
        }
    }

    [Fact]
    public async Task TwoBrowserSessions_StaleResponseGetsConflictAndPreservesWinningRevision()
    {
        int id;
        await using (var db = fixture.OpenDb())
        {
            var user = await db.Users.SingleAsync(item => item.Email == fixture.Emails["Project Manager"]);
            var rfi = new RfiRequest { ProjectId = fixture.ActiveId, Subject = "UI concurrent RFI",
                Question = "Concurrent question", CreatedById = user.Id };
            db.RfiRequests.Add(rfi);
            await db.SaveChangesAsync();
            id = rfi.Id;
        }
        await using var contextA = await fixture.Browser.NewContextAsync();
        await using var contextB = await fixture.Browser.NewContextAsync();
        var pageA = await fixture.LoginAsync(contextA, "Project Manager");
        var pageB = await fixture.LoginAsync(contextB, "Supervising Engineer");
        await pageA.GotoAsync($"{fixture.BaseUrl}/Quality/RespondRfi/{id}");
        await pageB.GotoAsync($"{fixture.BaseUrl}/Quality/RespondRfi/{id}");
        await pageA.Locator("#Response").FillAsync("Winning answer");
        await pageB.Locator("#Response").FillAsync("Stale answer");
        await pageA.GetByRole(AriaRole.Button, new() { Name = "Lưu phản hồi" }).ClickAsync();
        await pageB.GetByRole(AriaRole.Button, new() { Name = "Lưu phản hồi" }).ClickAsync();
        Assert.Contains("cập nhật", await pageB.Locator(".alert-danger").InnerTextAsync());
        await using var verify = fixture.OpenDb();
        Assert.Equal("Winning answer", (await verify.RfiRequests.SingleAsync(item => item.Id == id)).Response);
        Assert.Single(await verify.RfiResponses.Where(item => item.RfiRequestId == id).ToListAsync());
        Assert.Single(await verify.RfiHistories.Where(item => item.RfiRequestId == id).ToListAsync());
    }
}
