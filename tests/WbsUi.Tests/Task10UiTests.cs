using ConstructionProjectManagement.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using Task = System.Threading.Tasks.Task;

namespace WbsUi.Tests;

public sealed class Task10UiTests(WbsUiFixture fixture) : IClassFixture<WbsUiFixture>
{
    [Theory]
    [InlineData("Admin", true, false, false)]
    [InlineData("Project Director", true, false, false)]
    [InlineData("Project Manager", false, true, true)]
    [InlineData("Site Manager", false, true, true)]
    [InlineData("Supervising Engineer", false, true, true)]
    [InlineData("Materials Staff", false, false, true)]
    [InlineData("Worker", false, true, false)]
    [InlineData("Client Representative", false, false, false)]
    public async Task RoleScope_ControlsListDetailsAndEdit(
        string role, bool global, bool canCreate, bool canEditOthers)
    {
        var (draft, submitted, outside, own) = await SeedLogsAsync();
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, role);
        var response = await page.GotoAsync(fixture.BaseUrl + "/ConstructionLogs");
        Assert.Equal(200, response!.Status);
        var main = await page.Locator("main").InnerTextAsync();
        Assert.Equal(canCreate, await page.GetByRole(AriaRole.Link, new() { Name = "Tạo nhật ký" }).CountAsync() == 1);
        Assert.Equal(role != "Client Representative" && role != "Worker", main.Contains(draft.Code));
        Assert.Equal(role != "Worker", main.Contains(submitted.Code));
        Assert.Equal(global, main.Contains(outside.Code));
        Assert.Equal(role != "Client Representative", main.Contains(own.Code));

        var canViewDraft = role is not ("Client Representative" or "Worker");
        if (canViewDraft)
        {
            response = await page.GotoAsync($"{fixture.BaseUrl}/ConstructionLogs/Details/{draft.Id}");
            Assert.Equal(200, response!.Status);
            Assert.Equal(canEditOthers, await page.GetByRole(AriaRole.Link, new() { Name = "Sửa nhật ký" }).CountAsync() == 1);
        }
        else
            Assert.Equal(404, (await context.APIRequest.GetAsync($"{fixture.BaseUrl}/ConstructionLogs/Details/{draft.Id}")).Status);
        var deniedEdit = await context.APIRequest.GetAsync(
            $"{fixture.BaseUrl}/ConstructionLogs/Edit/{outside.Id}", new() { MaxRedirects = 0 });
        Assert.Equal(global ? 302 : 404, deniedEdit.Status);
        if (global)
            Assert.Contains("/AccessDenied", deniedEdit.Headers["location"], StringComparison.OrdinalIgnoreCase);
        if (role == "Worker")
        {
            response = await page.GotoAsync($"{fixture.BaseUrl}/ConstructionLogs/Details/{own.Id}");
            Assert.Equal(200, response!.Status);
            Assert.Equal(1, await page.GetByRole(AriaRole.Link, new() { Name = "Sửa nhật ký" }).CountAsync());
            Assert.Equal(0, await page.GetByRole(AriaRole.Button, new() { Name = "Gửi kiểm tra" }).CountAsync());
        }
    }

    [Theory]
    [InlineData("Admin", ConstructionLogStatus.Draft, true)]
    [InlineData("Project Director", ConstructionLogStatus.Draft, true)]
    [InlineData("Project Manager", ConstructionLogStatus.Draft, true)]
    [InlineData("Site Manager", ConstructionLogStatus.Draft, true)]
    [InlineData("Supervising Engineer", ConstructionLogStatus.Draft, true)]
    [InlineData("Worker", ConstructionLogStatus.Draft, false)]
    [InlineData("Materials Staff", ConstructionLogStatus.Submitted, false)]
    [InlineData("Client Representative", ConstructionLogStatus.Submitted, false)]
    [InlineData("Client Representative", ConstructionLogStatus.Confirmed, false)]
    [InlineData("Client Representative", ConstructionLogStatus.Locked, true)]
    public async Task PrintButton_RespectsRoleAndApprovalStatus(string role, ConstructionLogStatus status, bool expected)
    {
        var log = await SeedLogAsync(fixture.ActiveId, role == "Worker" ? "Worker" : "Site Manager", status);
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, role);
        var response = await page.GotoAsync($"{fixture.BaseUrl}/ConstructionLogs/Details/{log.Id}");
        Assert.Equal(200, response!.Status);
        Assert.Equal(expected, await page.GetByRole(AriaRole.Button, new() { Name = "In / Xuất PDF" }).CountAsync() == 1);
    }

    [Fact]
    public async Task ClientMultiRole_UsesClientScopeAndHidesDraftAndRevision()
    {
        var (draft, submitted, _, _) = await SeedLogsAsync();
        var revision = await SeedLogAsync(fixture.ActiveId, "Site Manager", ConstructionLogStatus.RevisionRequired);
        var other = await SeedLogAsync(fixture.OutsideId, "Site Manager", ConstructionLogStatus.Submitted);
        string userId;
        await using (var db = fixture.OpenDb())
        {
            var user = await db.Users.SingleAsync(u => u.Email == fixture.Emails["AdminPD"]);
            userId = user.Id;
            var roleId = await db.Roles.Where(r => r.Name == RoleNames.ClientRepresentative).Select(r => r.Id).SingleAsync();
            db.UserRoles.Add(new IdentityUserRole<string> { UserId = userId, RoleId = roleId });
            db.ProjectMembers.AddRange(
                new ProjectMember { UserId = userId, ProjectId = fixture.ActiveId, IsActive = true },
                new ProjectMember { UserId = userId, ProjectId = fixture.OutsideId, IsActive = true });
            var project = await db.Projects.SingleAsync(p => p.Id == fixture.OutsideId);
            project.ClientName = "Other Client";
            await db.SaveChangesAsync();
        }
        try
        {
            await using var context = await fixture.Browser.NewContextAsync();
            var page = await fixture.LoginAsync(context, "AdminPD");
            await page.GotoAsync(fixture.BaseUrl + "/ConstructionLogs");
            var text = await page.Locator("main").InnerTextAsync();
            Assert.Contains(submitted.Code, text);
            Assert.DoesNotContain(draft.Code, text);
            Assert.DoesNotContain(revision.Code, text);
            Assert.DoesNotContain(other.Code, text);
            foreach (var id in new[] { draft.Id, revision.Id, other.Id })
                Assert.Equal(404, (await context.APIRequest.GetAsync($"{fixture.BaseUrl}/ConstructionLogs/Details/{id}")).Status);
            Assert.Equal(200, (await page.GotoAsync($"{fixture.BaseUrl}/ConstructionLogs/Details/{submitted.Id}"))!.Status);
            Assert.Equal(0, await page.GetByRole(AriaRole.Button, new() { Name = "Xác nhận hiện trường" }).CountAsync());
            Assert.Equal(0, await page.GetByRole(AriaRole.Button, new() { Name = "In / Xuất PDF" }).CountAsync());
        }
        finally
        {
            await using var db = fixture.OpenDb();
            var roleId = await db.Roles.Where(r => r.Name == RoleNames.ClientRepresentative).Select(r => r.Id).SingleAsync();
            db.UserRoles.Remove(await db.UserRoles.SingleAsync(r => r.UserId == userId && r.RoleId == roleId));
            db.ProjectMembers.RemoveRange(await db.ProjectMembers.Where(m => m.UserId == userId).ToListAsync());
            (await db.Projects.SingleAsync(p => p.Id == fixture.OutsideId)).ClientName = "Client A";
            await db.SaveChangesAsync();
        }
    }

    [Fact]
    public async Task RevokedMembership_DeniesDirectDetailsWithExistingCookie()
    {
        var log = await SeedLogAsync(fixture.ActiveId, "Site Manager", ConstructionLogStatus.Draft);
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Project Manager");
        Assert.Equal(200, (await page.GotoAsync($"{fixture.BaseUrl}/ConstructionLogs/Details/{log.Id}"))!.Status);
        var token = await page.Locator("input[name='__RequestVerificationToken']").First.GetAttributeAsync("value");
        await using (var db = fixture.OpenDb())
        {
            var user = await db.Users.SingleAsync(u => u.Email == fixture.Emails["Project Manager"]);
            var member = await db.ProjectMembers.SingleAsync(m => m.UserId == user.Id && m.ProjectId == fixture.ActiveId);
            member.IsActive = false;
            await db.SaveChangesAsync();
        }
        try
        {
            Assert.Equal(404, (await context.APIRequest.GetAsync($"{fixture.BaseUrl}/ConstructionLogs/Details/{log.Id}")).Status);
            Assert.Equal(404, (await context.APIRequest.GetAsync($"{fixture.BaseUrl}/ConstructionLogs/Edit/{log.Id}")).Status);
            var form = context.APIRequest.CreateFormData();
            form.Set("__RequestVerificationToken", token!);
            form.Set("id", log.Id.ToString());
            form.Set("action", "Submit");
            Assert.Equal(302, (await context.APIRequest.PostAsync(fixture.BaseUrl + "/ConstructionLogs/Workflow",
                new() { Form = form, MaxRedirects = 0 })).Status);
            await CheckStatusAsync(log.Id, ConstructionLogStatus.Draft);
        }
        finally
        {
            await using var db = fixture.OpenDb();
            var user = await db.Users.SingleAsync(u => u.Email == fixture.Emails["Project Manager"]);
            (await db.ProjectMembers.SingleAsync(m => m.UserId == user.Id && m.ProjectId == fixture.ActiveId)).IsActive = true;
            await db.SaveChangesAsync();
        }
    }

    [Fact]
    public async Task Workflow_RequiresReasonsAndRecordsTransitions()
    {
        var log = await SeedLogAsync(fixture.ActiveId, "Site Manager", ConstructionLogStatus.Draft);
        await using var smContext = await fixture.Browser.NewContextAsync();
        await using var seContext = await fixture.Browser.NewContextAsync();
        await using var pmContext = await fixture.Browser.NewContextAsync();
        var sm = await fixture.LoginAsync(smContext, "Site Manager");
        var se = await fixture.LoginAsync(seContext, "Supervising Engineer");
        var pm = await fixture.LoginAsync(pmContext, "Project Manager");
        foreach (var page in new[] { sm, se, pm })
            page.Dialog += async (_, dialog) => await dialog.AcceptAsync();

        await sm.GotoAsync($"{fixture.BaseUrl}/ConstructionLogs/Details/{log.Id}");
        await sm.GetByRole(AriaRole.Button, new() { Name = "Gửi kiểm tra" }).ClickAsync();
        await CheckStatusAsync(log.Id, ConstructionLogStatus.Submitted);
        await se.GotoAsync($"{fixture.BaseUrl}/ConstructionLogs/Details/{log.Id}");
        await se.Locator("input[placeholder='Lý do yêu cầu chỉnh sửa']").FillAsync("Bổ sung");
        await se.GetByRole(AriaRole.Button, new() { Name = "Yêu cầu chỉnh sửa" }).ClickAsync();
        await CheckStatusAsync(log.Id, ConstructionLogStatus.RevisionRequired);
        await sm.GotoAsync($"{fixture.BaseUrl}/ConstructionLogs/Details/{log.Id}");
        await sm.GetByRole(AriaRole.Button, new() { Name = "Gửi kiểm tra" }).ClickAsync();
        await se.GotoAsync($"{fixture.BaseUrl}/ConstructionLogs/Details/{log.Id}");
        await se.GetByRole(AriaRole.Button, new() { Name = "Xác nhận hiện trường" }).ClickAsync();
        await CheckStatusAsync(log.Id, ConstructionLogStatus.Confirmed);
        await pm.GotoAsync($"{fixture.BaseUrl}/ConstructionLogs/Details/{log.Id}");
        await pm.GetByRole(AriaRole.Button, new() { Name = "Phê duyệt & khóa" }).ClickAsync();
        await CheckStatusAsync(log.Id, ConstructionLogStatus.Locked);
        var token = await pm.Locator("input[name='__RequestVerificationToken']").First.GetAttributeAsync("value");
        var noReason = pmContext.APIRequest.CreateFormData();
        noReason.Set("__RequestVerificationToken", token!);
        noReason.Set("id", log.Id.ToString());
        noReason.Set("action", "Reopen");
        Assert.Equal(302, (await pmContext.APIRequest.PostAsync(fixture.BaseUrl + "/ConstructionLogs/Workflow",
            new() { Form = noReason, MaxRedirects = 0 })).Status);
        await CheckStatusAsync(log.Id, ConstructionLogStatus.Locked);
        await pm.Locator("input[placeholder='Lý do mở lại hồ sơ']").FillAsync("Đính chính");
        await pm.GetByRole(AriaRole.Button, new() { Name = "Mở lại" }).ClickAsync();
        await CheckStatusAsync(log.Id, ConstructionLogStatus.RevisionRequired);
        await using var db = fixture.OpenDb();
        var history = await db.ConstructionLogHistories.Where(h => h.ConstructionLogId == log.Id).OrderBy(h => h.Id).ToListAsync();
        Assert.Equal(new[] { "Submitted", "RevisionRequested", "Submitted", "Confirmed", "ApprovedLocked", "Reopened" },
            history.Select(h => h.Action));
        Assert.Equal("Đính chính", history.Last().Reason);
        Assert.All(history, h => Assert.False(string.IsNullOrWhiteSpace(h.SummaryVietnamese)));
    }

    [Fact]
    public async Task DynamicRows_RemovingFirstKeepsConsecutiveModelIndices()
    {
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Site Manager");
        await page.GotoAsync(fixture.BaseUrl + "/ConstructionLogs/Create");
        var section = page.Locator("[data-repeater='activities']");
        await section.Locator("[data-add-row]").ClickAsync();
        await section.Locator("[data-add-row]").ClickAsync();
        await section.Locator("[data-row]").First.Locator("[data-remove-row]").ClickAsync();
        var names = await section.Locator("[data-rows] input[name$='.ActivityDescription']")
            .EvaluateAllAsync<string[]>("nodes => nodes.map(n => n.name)");
        Assert.Equal(new[] { "Activities[0].ActivityDescription", "Activities[1].ActivityDescription" }, names);
    }

    [Fact]
    public async Task EditLegacyLog_PreservesOutOfScopeEquipmentAndDefaultsDayShift()
    {
        var log = await SeedLogAsync(fixture.ActiveId, "Site Manager", ConstructionLogStatus.Draft);
        int equipmentId;
        await using (var db = fixture.OpenDb())
        {
            var user = await db.Users.SingleAsync(item => item.Email == fixture.Emails["Site Manager"]);
            var equipment = new Equipment { EquipmentCode = "T10LEG-" + Guid.NewGuid().ToString("N")[..8], Name = "Thiết bị cũ" };
            db.Equipment.Add(equipment);
            await db.SaveChangesAsync();
            equipmentId = equipment.Id;
            db.EquipmentAssignments.Add(new EquipmentAssignment
            {
                EquipmentId = equipmentId, ProjectId = fixture.OutsideId, AssignedToId = user.Id
            });
            var entity = await db.ConstructionLogs.SingleAsync(item => item.Id == log.Id);
            entity.ShiftName = "";
            entity.EquipmentId = equipmentId;
            entity.Workforce = "Nhân lực cũ";
            await db.SaveChangesAsync();
        }
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Site Manager");
        Assert.Equal(200, (await page.GotoAsync($"{fixture.BaseUrl}/ConstructionLogs/Edit/{log.Id}"))!.Status);
        Assert.Equal("Ca ngày", await page.Locator("#ShiftName").InputValueAsync());
        Assert.Equal("Nhân lực cũ", await page.Locator("#Workforce").InputValueAsync());
        await page.Locator("#WorkPerformed").FillAsync("Đã sửa bản ghi cũ");
        await page.GetByRole(AriaRole.Button, new() { Name = "Lưu thay đổi" }).ClickAsync();
        Assert.True(page.Url.Contains("/ConstructionLogs/Details/", StringComparison.OrdinalIgnoreCase),
            await page.Locator("main").InnerTextAsync() + "\nInvalid: " +
            await page.EvaluateAsync<string>("JSON.stringify({invalid:[...document.querySelectorAll(':invalid')].map(e => ({name:e.name, message:e.validationMessage})),errors:window.jQuery?.('form').data('validator')?.errorList.map(e => ({name:e.element.name,message:e.message})),bad:[...document.querySelectorAll('.input-validation-error,.field-validation-error')].map(e => ({name:e.name,text:e.textContent}))})"));
        await using var verify = fixture.OpenDb();
        var saved = await verify.ConstructionLogs.SingleAsync(item => item.Id == log.Id);
        Assert.Equal("Ca ngày", saved.ShiftName);
        Assert.Equal(equipmentId, saved.EquipmentId);
        Assert.Equal("Nhân lực cũ", saved.Workforce);
        Assert.Equal("Đã sửa bản ghi cũ", saved.WorkPerformed);
    }

    [Fact]
    public async Task Form_LinksAndUnlinksProjectDocumentWithoutDeletingOriginal()
    {
        var log = await SeedLogAsync(fixture.ActiveId, "Site Manager", ConstructionLogStatus.Draft);
        var name = $"task10-doc-{Guid.NewGuid():N}.pdf";
        var directory = Path.Combine(fixture.Root, "App_Data", "Documents");
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, name);
        var content = "%PDF-task10-linked"u8.ToArray();
        await using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            await stream.WriteAsync(content);
        try
        {
            int documentId;
            await using (var db = fixture.OpenDb())
            {
                var user = await db.Users.SingleAsync(item => item.Email == fixture.Emails["Site Manager"]);
                var document = new ProjectDocument
                {
                    ProjectId = fixture.ActiveId, DocumentCode = "T10DOC-" + Guid.NewGuid().ToString("N")[..8],
                    Title = "Minh chứng dự án", Category = "Other", FileName = name,
                    StoredFileName = name, ContentType = "application/pdf", FileSize = content.Length,
                    UploadedById = user.Id, CreatedByUserId = user.Id,
                    ApprovalStatus = DocumentApprovalStatus.Approved,
                    Versions =
                    [
                        new DocumentVersion
                        {
                            VersionNumber = 1, IsCurrent = true, OriginalFileName = name, StoredFileName = name,
                            RelativeStoragePath = Path.Combine("Documents", name), FileExtension = ".pdf",
                            ContentType = "application/pdf", FileSize = content.Length,
                            UploadedById = user.Id, CreatedByUserId = user.Id,
                            ApprovalStatus = DocumentApprovalStatus.Approved
                        }
                    ]
                };
                db.ProjectDocuments.Add(document);
                await db.SaveChangesAsync();
                documentId = document.Id;
            }
            await using var context = await fixture.Browser.NewContextAsync();
            var page = await fixture.LoginAsync(context, "Site Manager");
            await page.GotoAsync($"{fixture.BaseUrl}/ConstructionLogs/Edit/{log.Id}");
            await page.Locator("#ProjectDocumentIds").SelectOptionAsync(documentId.ToString());
            await page.GetByRole(AriaRole.Button, new() { Name = "Lưu thay đổi" }).ClickAsync();
            Assert.True(page.Url.Contains("/ConstructionLogs/Details/", StringComparison.OrdinalIgnoreCase),
                await page.Locator("main").InnerTextAsync() + "\nInvalid: " +
                await page.EvaluateAsync<string>("JSON.stringify([...document.querySelectorAll(':invalid')].map(e => ({name:e.name, message:e.validationMessage})))"));
            int attachmentId;
            await using (var db = fixture.OpenDb())
                attachmentId = await db.ConstructionLogAttachments.Where(item =>
                    item.ConstructionLogId == log.Id && item.ProjectDocumentId == documentId)
                    .Select(item => item.Id).SingleAsync();
            var download = await context.APIRequest.GetAsync(
                $"{fixture.BaseUrl}/ConstructionLogs/Attachment/{log.Id}?attachmentId={attachmentId}&download=true");
            Assert.Equal(200, download.Status);
            Assert.Equal(content, await download.BodyAsync());
            await page.GotoAsync($"{fixture.BaseUrl}/ConstructionLogs/Edit/{log.Id}");
            await page.Locator($"input[name='RemovedAttachmentIds'][value='{attachmentId}']").CheckAsync();
            await page.GetByRole(AriaRole.Button, new() { Name = "Lưu thay đổi" }).ClickAsync();
            await using var verify = fixture.OpenDb();
            Assert.False(await verify.ConstructionLogAttachments.AnyAsync(item => item.Id == attachmentId));
            Assert.True(await verify.ProjectDocuments.AnyAsync(item => item.Id == documentId));
            Assert.True(await verify.ConstructionLogHistories.AnyAsync(item =>
                item.ConstructionLogId == log.Id && item.Action == "AttachmentUnlinked"));
            Assert.True(File.Exists(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task CreatorCannotConfirmOwnSubmittedLog_ByForgedPost()
    {
        var log = await SeedLogAsync(fixture.ActiveId, "Supervising Engineer", ConstructionLogStatus.Submitted);
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Supervising Engineer");
        await page.GotoAsync($"{fixture.BaseUrl}/ConstructionLogs/Details/{log.Id}");
        Assert.Equal(0, await page.GetByRole(AriaRole.Button, new() { Name = "Xác nhận hiện trường" }).CountAsync());
        var token = await page.Locator("input[name='__RequestVerificationToken']").First.GetAttributeAsync("value");
        var form = context.APIRequest.CreateFormData();
        form.Set("__RequestVerificationToken", token!);
        form.Set("id", log.Id.ToString());
        form.Set("action", "Confirm");
        Assert.Equal(302, (await context.APIRequest.PostAsync(fixture.BaseUrl + "/ConstructionLogs/Workflow",
            new() { Form = form, MaxRedirects = 0 })).Status);
        await CheckStatusAsync(log.Id, ConstructionLogStatus.Submitted);
        await using var db = fixture.OpenDb();
        Assert.False(await db.ConstructionLogHistories.AnyAsync(h => h.ConstructionLogId == log.Id));
    }

    [Fact]
    public async Task Form_LateAndFutureDatesUseVietnamDate()
    {
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Site Manager");
        await page.GotoAsync(fixture.BaseUrl + "/ConstructionLogs/Create");
        var today = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).Date;
        await page.Locator("#LogDate").FillAsync(today.AddDays(-3).ToString("yyyy-MM-dd"));
        Assert.True(await page.Locator("[data-late-reason]").IsVisibleAsync());
        var token = await page.Locator("input[name='__RequestVerificationToken']").First.GetAttributeAsync("value");
        var marker = "T10DATE-" + Guid.NewGuid().ToString("N")[..10];
        async Task<IAPIResponse> PostDateAsync(DateTime date, string? reason = null)
        {
            var form = context.APIRequest.CreateFormData();
            form.Set("__RequestVerificationToken", token!);
            form.Set("ProjectId", fixture.ActiveId.ToString());
            form.Set("LogDate", date.ToString("yyyy-MM-dd"));
            form.Set("ShiftName", "Ca ngày");
            form.Set("Weather", "Nắng");
            form.Set("WorkPerformed", "Kiểm thử ngày");
            form.Set("SiteArea", marker);
            if (reason is not null) form.Set("LateReason", reason);
            return await context.APIRequest.PostAsync(fixture.BaseUrl + "/ConstructionLogs/Create",
                new() { Form = form, MaxRedirects = 0 });
        }
        var lateWithoutReason = await PostDateAsync(today.AddDays(-3));
        Assert.Equal(200, lateWithoutReason.Status);
        Assert.Contains("lý do", System.Net.WebUtility.HtmlDecode(await lateWithoutReason.TextAsync()).ToLowerInvariant());
        var future = await PostDateAsync(today.AddDays(1));
        Assert.Equal(200, future.Status);
        Assert.Contains("tương lai", System.Net.WebUtility.HtmlDecode(await future.TextAsync()).ToLowerInvariant());
        Assert.Equal(302, (await PostDateAsync(today.AddDays(-1))).Status);
        Assert.Equal(302, (await PostDateAsync(today.AddDays(-2), "Mất kết nối")).Status);
        await using var db = fixture.OpenDb();
        var logs = await db.ConstructionLogs.Where(l => l.SiteArea == marker).ToListAsync();
        Assert.Equal(2, logs.Count);
        Assert.False(logs.Single(l => l.LogDate.Date == today.AddDays(-1)).IsLateEntry);
        var late = logs.Single(l => l.LogDate.Date == today.AddDays(-2));
        Assert.True(late.IsLateEntry);
        Assert.Equal("Mất kết nối", late.LateReason);
    }

    [Fact]
    public async Task Attachments_DenyOutOfScopeAndAllowLegacyAndNewFiles()
    {
        var log = await SeedLogAsync(fixture.OutsideId, "Site Manager", ConstructionLogStatus.Submitted);
        var storage = $"task10-ui-{Guid.NewGuid():N}.pdf";
        var directory = Path.Combine(fixture.Root, "App_Data", "ConstructionLogs");
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, storage);
        var content = "%PDF-1.4 TASK10 UI"u8.ToArray();
        await using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            await stream.WriteAsync(content);
        try
        {
            int attachmentId;
            await using (var db = fixture.OpenDb())
            {
                var entity = await db.ConstructionLogs.SingleAsync(l => l.Id == log.Id);
                entity.AttachmentFileName = "legacy.pdf";
                entity.AttachmentStorageName = storage;
                var attachment = new ConstructionLogAttachment
                {
                    ConstructionLogId = log.Id, FileName = "evidence.pdf", StorageName = storage,
                    ContentType = "application/pdf", FileSize = content.Length, UploadedById = entity.CreatedById
                };
                db.ConstructionLogAttachments.Add(attachment);
                await db.SaveChangesAsync();
                attachmentId = attachment.Id;
            }
            await using var allowedContext = await fixture.Browser.NewContextAsync();
            await fixture.LoginAsync(allowedContext, "Admin");
            foreach (var suffix in new[] { "", $"?attachmentId={attachmentId}", $"?attachmentId={attachmentId}&download=true" })
            {
                var response = await allowedContext.APIRequest.GetAsync($"{fixture.BaseUrl}/ConstructionLogs/Attachment/{log.Id}{suffix}");
                Assert.Equal(200, response.Status);
                Assert.Equal(content, await response.BodyAsync());
            }
            await using var deniedContext = await fixture.Browser.NewContextAsync();
            await fixture.LoginAsync(deniedContext, "Project Manager");
            foreach (var suffix in new[] { "", $"?attachmentId={attachmentId}", $"?attachmentId={attachmentId}&download=true" })
                Assert.Equal(404, (await deniedContext.APIRequest.GetAsync(
                    $"{fixture.BaseUrl}/ConstructionLogs/Attachment/{log.Id}{suffix}")).Status);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task Form_SavesMultipleRowsAndUploadsWithoutChangingOtherModules()
    {
        var marker = "T10FORM-" + Guid.NewGuid().ToString("N")[..10];
        int taskId, materialId, equipmentId, assignmentId, transactionCount;
        await using (var db = fixture.OpenDb())
        {
            var user = await db.Users.SingleAsync(u => u.Email == fixture.Emails["Site Manager"]);
            var task = new ConstructionProjectManagement.Models.Task
            {
                ProjectId = fixture.ActiveId, Title = marker, PlannedStartDate = DateTime.UtcNow.Date,
                PlannedEndDate = DateTime.UtcNow.Date, PercentComplete = 20
            };
            var material = new Material { MaterialCode = marker, Name = marker, Unit = "kg", CurrentStock = 100 };
            var equipment = new Equipment { EquipmentCode = marker, Name = marker, Status = EquipmentStatus.Available };
            db.AddRange(task, material, equipment);
            await db.SaveChangesAsync();
            var assignment = new EquipmentAssignment { ProjectId = fixture.ActiveId, EquipmentId = equipment.Id, AssignedToId = user.Id };
            db.Add(assignment);
            db.MaterialTransactions.Add(new MaterialTransaction
            {
                ProjectId = fixture.ActiveId, MaterialId = material.Id, Quantity = 100,
                QuantityBefore = 0, QuantityAfter = 100, Type = MaterialTransactionType.Receipt, PerformedById = user.Id
            });
            await db.SaveChangesAsync();
            taskId = task.Id; materialId = material.Id; equipmentId = equipment.Id; assignmentId = assignment.Id;
            transactionCount = await db.MaterialTransactions.CountAsync();
        }
        try
        {
            await using var context = await fixture.Browser.NewContextAsync();
            var page = await fixture.LoginAsync(context, "Site Manager");
            await page.GotoAsync(fixture.BaseUrl + "/ConstructionLogs/Create");
            await page.Locator("#ProjectId").SelectOptionAsync(fixture.ActiveId.ToString());
            await page.Locator("#SiteArea").FillAsync(marker);
            await page.Locator("#Weather").FillAsync("Nắng");
            await page.Locator("#WorkPerformed").FillAsync(marker);
            var activities = page.Locator("[data-repeater='activities']");
            await activities.Locator("[data-add-row]").ClickAsync();
            await activities.Locator("[data-add-row]").ClickAsync();
            await page.Locator("[name='Activities[1].TaskId']").SelectOptionAsync(taskId.ToString());
            await page.Locator("[name='Activities[1].ActivityDescription']").FillAsync("Việc một");
            await page.Locator("[name='Activities[2].ActivityDescription']").FillAsync("Việc hai");
            await activities.Locator("[data-row]").First.Locator("[data-remove-row]").ClickAsync();
            var workforces = page.Locator("[data-repeater='workforces']");
            await workforces.Locator("[data-add-row]").ClickAsync();
            await workforces.Locator("[data-add-row]").ClickAsync();
            await page.Locator("[name='Workforces[1].RoleOrTrade']").FillAsync("Thợ một");
            await page.Locator("[name='Workforces[2].RoleOrTrade']").FillAsync("Thợ hai");
            await workforces.Locator("[data-row]").First.Locator("[data-remove-row]").ClickAsync();
            var equipments = page.Locator("[data-repeater='equipments']");
            await equipments.Locator("[data-add-row]").ClickAsync();
            await page.Locator("[name='Equipments[1].EquipmentAssignmentId']").SelectOptionAsync(assignmentId.ToString());
            await page.Locator("[name='Equipments[1].DowntimeHours']").FillAsync("2");
            await page.Locator("[name='Equipments[1].ConditionStatus']").SelectOptionAsync(new SelectOptionValue { Label = "Hỏng dừng ca" });
            await page.Locator("[name='Equipments[1].StopReason']").FillAsync("Mất nguồn");
            await equipments.Locator("[data-row]").First.Locator("[data-remove-row]").ClickAsync();
            var materials = page.Locator("[data-repeater='materials']");
            await materials.Locator("[data-add-row]").ClickAsync();
            await page.Locator("[name='Materials[1].MaterialId']").SelectOptionAsync(materialId.ToString());
            await page.Locator("[name='Materials[1].QuantityUsed']").FillAsync("50");
            await materials.Locator("[data-row]").First.Locator("[data-remove-row]").ClickAsync();
            var png = new byte[] { 0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a };
            await page.Locator("[data-evidence-files]").SetInputFilesAsync(new[]
            {
                new FilePayload { Name = "removed.png", MimeType = "image/png", Buffer = png },
                new FilePayload { Name = "one.png", MimeType = "image/png", Buffer = png },
                new FilePayload { Name = "two.png", MimeType = "image/png", Buffer = png }
            });
            await page.Locator("[name='EvidenceCaptions[1]']").FillAsync("Ảnh một");
            await page.Locator("[name='EvidenceCaptions[2]']").FillAsync("Ảnh hai");
            await page.Locator("[data-evidence-captions] button").First.ClickAsync();
            await page.GetByRole(AriaRole.Button, new() { Name = "Lưu bản nháp" }).ClickAsync();
            await using var verify = fixture.OpenDb();
            var log = await verify.ConstructionLogs.Include(l => l.Activities).Include(l => l.Workforces)
                .Include(l => l.Equipments).Include(l => l.Materials).Include(l => l.Attachments)
                .SingleOrDefaultAsync(l => l.SiteArea == marker);
            Assert.True(log is not null, await page.Locator("main").InnerTextAsync());
            Assert.Equal(2, log!.Activities.Count);
            Assert.Equal(2, log.Workforces.Count);
            Assert.Single(log.Equipments);
            Assert.Single(log.Materials);
            Assert.Equal(new[] { "Ảnh một", "Ảnh hai" }, log.Attachments.OrderBy(a => a.Id).Select(a => a.Caption));
            Assert.Equal(100, (await verify.Materials.SingleAsync(m => m.Id == materialId)).CurrentStock);
            Assert.Equal(transactionCount, await verify.MaterialTransactions.CountAsync());
            Assert.Equal(EquipmentStatus.Available, (await verify.Equipment.SingleAsync(e => e.Id == equipmentId)).Status);
            var savedTask = await verify.Tasks.SingleAsync(t => t.Id == taskId);
            Assert.Equal(ConstructionProjectManagement.Models.TaskStatus.Pending, savedTask.Status);
            Assert.Equal(20, savedTask.PercentComplete);
        }
        finally
        {
            await using var db = fixture.OpenDb();
            var files = await db.ConstructionLogAttachments.Where(a => a.ConstructionLog.SiteArea == marker)
                .Select(a => a.StorageName).ToListAsync();
            foreach (var file in files)
                File.Delete(Path.Combine(fixture.Root, "App_Data", "ConstructionLogs", Path.GetFileName(file)));
        }
    }

    private async Task<(LogSeed Draft, LogSeed Submitted, LogSeed Outside, LogSeed Own)> SeedLogsAsync() =>
        (await SeedLogAsync(fixture.ActiveId, "Site Manager", ConstructionLogStatus.Draft),
         await SeedLogAsync(fixture.ActiveId, "Site Manager", ConstructionLogStatus.Submitted),
         await SeedLogAsync(fixture.OutsideId, "Site Manager", ConstructionLogStatus.Submitted),
         await SeedLogAsync(fixture.ActiveId, "Worker", ConstructionLogStatus.Draft));

    private async Task<LogSeed> SeedLogAsync(int projectId, string author, ConstructionLogStatus status)
    {
        await using var db = fixture.OpenDb();
        var user = await db.Users.SingleAsync(u => u.Email == fixture.Emails[author]);
        var code = "T10UI-" + Guid.NewGuid().ToString("N")[..12];
        var log = new ConstructionLog
        {
            ProjectId = projectId, CreatedById = user.Id, LogCode = code, Status = status,
            LogDate = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).Date,
            Weather = "Nắng", WorkPerformed = "Kiểm thử giao diện"
        };
        db.ConstructionLogs.Add(log);
        await db.SaveChangesAsync();
        return new LogSeed(log.Id, code);
    }

    private async Task CheckStatusAsync(int id, ConstructionLogStatus expected)
    {
        await using var db = fixture.OpenDb();
        Assert.Equal(expected, await db.ConstructionLogs.Where(l => l.Id == id).Select(l => l.Status).SingleAsync());
    }

    private sealed record LogSeed(int Id, string Code);
}
