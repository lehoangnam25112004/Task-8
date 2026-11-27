using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.Services;
using ConstructionProjectManagement.ViewModels;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using Task = System.Threading.Tasks.Task;
using WorkTask = ConstructionProjectManagement.Models.Task;

namespace WbsUi.Tests;

public sealed class Task08UiTests(WbsUiFixture fixture) : IClassFixture<WbsUiFixture>
{
    [Theory]
    [InlineData("Admin", true, true, true, true, true)]
    [InlineData("Project Director", true, true, true, true, true)]
    [InlineData("Project Manager", false, true, true, false, true)]
    [InlineData("Site Manager", false, true, false, false, true)]
    [InlineData("Supervising Engineer", false, true, false, false, false)]
    [InlineData("Worker", false, false, false, false, false)]
    [InlineData("Materials Staff", true, true, true, true, true)]
    [InlineData("Client Representative", false, false, false, false, false)]
    public async Task EightRoles_MenuButtonsAndRealEndpointsRespectPermissions(string role, bool catalog,
        bool creates, bool reviews, bool issues, bool history)
    {
        var setup = await Prepare();
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, role);
        Assert.Equal(role == "Client Representative" ? 0 : 1,
            await page.Locator("nav a[href='/Materials']").CountAsync());
        var token = await Token(page);
        foreach (var (path, allowed) in new[]
        {
            ("/Materials", role != "Client Representative"), ("/Materials/Create", catalog),
            ($"/Materials/Edit/{setup.MaterialId}", catalog), ("/Materials/CreateRequest", creates),
            ("/Materials/History", history), ($"/Materials/Details/{setup.PendingId}", creates)
        })
            Assert.Equal(allowed ? 200 : 403,
                (await context.APIRequest.GetAsync(fixture.BaseUrl + path, new() { MaxRedirects = 0 })).Status);
        var save = await Post(context, "/Materials/Create", token, new()
        {
            ["MaterialCode"] = setup.Marker + "-POST", ["Name"] = setup.Marker + "-POST",
            ["Unit"] = "kg", ["CurrentStock"] = "0", ["IsActive"] = "true"
        });
        Assert.Equal(catalog ? 302 : 403, save.Status);
        var create = await Post(context, "/Materials/CreateRequest", token, new()
        {
            ["ProjectId"] = fixture.ActiveId.ToString(), ["Items[0].MaterialId"] = setup.MaterialId.ToString(),
            ["Items[0].QuantityRequested"] = "1"
        });
        Assert.Equal(creates ? 302 : 403, create.Status);
        var approve = await Post(context, "/Materials/Approve", token, new()
        {
            ["id"] = setup.PendingId.ToString(), ["concurrencyStamp"] = setup.PendingStamp
        });
        Assert.Equal(reviews ? 302 : 403, approve.Status);
        var issue = await Post(context, "/Materials/Issue", token, new()
        {
            ["id"] = setup.ApprovedId.ToString(), ["ConcurrencyStamp"] = setup.ApprovedStamp
        });
        Assert.Equal(issues ? 302 : 403, issue.Status);
        if (role != "Client Representative")
        {
            await page.GotoAsync(fixture.BaseUrl + "/Materials");
            Assert.Equal(catalog ? 1 : 0, await page.GetByRole(AriaRole.Link, new() { Name = "Thêm vật tư", Exact = true }).CountAsync());
            Assert.Equal(creates ? 1 : 0, await page.GetByRole(AriaRole.Link, new() { Name = "Tạo yêu cầu", Exact = true }).CountAsync());
            Assert.Equal(role == "Worker" ? 0 : 1, await page.Locator("#material-catalog th").Filter(
                new() { HasText = "Tồn kho chung" }).CountAsync());
            Assert.Equal(role == "Worker" ? 0 : 1, await page.Locator("#material-requests").CountAsync());
        }
        await using var verify = fixture.OpenDb();
        Assert.Equal(reviews ? MaterialRequestStatus.Approved : MaterialRequestStatus.Pending,
            (await verify.MaterialRequests.SingleAsync(item => item.Id == setup.PendingId)).Status);
        Assert.Equal(issues ? MaterialRequestStatus.Issued : MaterialRequestStatus.Approved,
            (await verify.MaterialRequests.SingleAsync(item => item.Id == setup.ApprovedId)).Status);
    }

    [Fact]
    public async Task RequestForm_AddRemoveReindexFilterTasksAndPersistFractionalQuantities()
    {
        var setup = await Prepare();
        int firstTask, secondTask, secondary;
        await using (var db = fixture.OpenDb())
        {
            var user = await db.Users.SingleAsync(item => item.Email == fixture.Emails["Site Manager"]);
            var p = new Project { ProjectCode = setup.Marker[..30], Name = setup.Marker, Status = ProjectStatus.InProgress };
            db.Projects.Add(p);
            await db.SaveChangesAsync();
            secondary = p.Id;
            db.ProjectMembers.Add(new ProjectMember { ProjectId = secondary, UserId = user.Id });
            var a = new WorkTask { ProjectId = fixture.ActiveId, Title = setup.Marker + "-TASK-A", PlannedEndDate = DateTime.Today.AddDays(10) };
            var b = new WorkTask { ProjectId = secondary, Title = setup.Marker + "-TASK-B", PlannedEndDate = DateTime.Today.AddDays(10) };
            db.Tasks.AddRange(a, b);
            await db.SaveChangesAsync();
            firstTask = a.Id; secondTask = b.Id;
        }
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Site Manager");
        await page.GotoAsync(fixture.BaseUrl + "/Materials/CreateRequest");
        await page.Locator("#ProjectId").SelectOptionAsync(fixture.ActiveId.ToString());
        Assert.Equal(1, await page.Locator($"#TaskId option[value='{firstTask}']").CountAsync());
        Assert.Equal(0, await page.Locator($"#TaskId option[value='{secondTask}']").CountAsync());
        await page.Locator("#TaskId").SelectOptionAsync(firstTask.ToString());
        await page.Locator("#ProjectId").SelectOptionAsync(secondary.ToString());
        Assert.Equal("", await page.Locator("#TaskId").InputValueAsync());
        Assert.Equal(0, await page.Locator($"#TaskId option[value='{firstTask}']").CountAsync());
        await page.Locator("#ProjectId").SelectOptionAsync(fixture.ActiveId.ToString());
        await page.Locator("#TaskId").SelectOptionAsync(firstTask.ToString());
        await page.Locator("#add-material-line").ClickAsync();
        await page.Locator("#add-material-line").ClickAsync();
        await page.Locator("#material-lines tr").Nth(1).Locator(".remove-material-line").ClickAsync();
        Assert.Equal(2, await page.Locator("#material-lines tr").CountAsync());
        await page.Locator("select[name='Items[0].MaterialId']").SelectOptionAsync(setup.MaterialId.ToString());
        await page.Locator("input[name='Items[0].QuantityRequested']").FillAsync("1.125");
        await page.Locator("select[name='Items[1].MaterialId']").SelectOptionAsync(setup.SecondMaterialId.ToString());
        await page.Locator("input[name='Items[1].QuantityRequested']").FillAsync("0.125");
        await page.Locator("#Notes").FillAsync(setup.Marker + "-FORM");
        await page.GetByRole(AriaRole.Button, new() { Name = "Lưu phiếu", Exact = true }).ClickAsync();
        await page.WaitForURLAsync("**/Materials");
        Assert.Contains("Đã tạo phiếu", await page.Locator(".alert-success").InnerTextAsync());
        await using var verify = fixture.OpenDb();
        var saved = await verify.MaterialRequests.Include(item => item.Items).SingleAsync(item => item.Notes == setup.Marker + "-FORM");
        Assert.Equal(firstTask, saved.TaskId);
        Assert.Equal(2, saved.Items.Count);
        Assert.Contains(saved.Items, item => item.MaterialId == setup.MaterialId && item.QuantityRequested == 1.125m);
        Assert.Contains(saved.Items, item => item.MaterialId == setup.SecondMaterialId && item.QuantityRequested == 0.125m);
    }

    [Fact]
    public async Task CatalogForm_CreatesOpeningReceipt_RejectsTamperedStock_AndRequestValidationIsVisible()
    {
        var setup = await Prepare();
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Admin");
        await page.GotoAsync(fixture.BaseUrl + "/Materials/Create");
        await page.Locator("#MaterialCode").FillAsync(setup.Marker + "-NEW");
        await page.Locator("#Name").FillAsync(setup.Marker + "-NEW");
        await page.Locator("#Unit").FillAsync("kg");
        await page.Locator("#CurrentStock").FillAsync("3.125");
        await page.Locator("#OpeningProjectId").SelectOptionAsync(fixture.ActiveId.ToString());
        await page.GetByRole(AriaRole.Button, new() { Name = "Lưu", Exact = true }).ClickAsync();
        await page.WaitForURLAsync("**/Materials");
        int id; string stamp;
        await using (var db = fixture.OpenDb())
        {
            var item = await db.Materials.SingleAsync(item => item.MaterialCode == setup.Marker + "-NEW");
            id = item.Id; stamp = item.ConcurrencyStamp;
            Assert.Equal(3.125m, item.CurrentStock);
            Assert.True(await db.MaterialTransactions.AnyAsync(tx => tx.MaterialId == id &&
                tx.Type == MaterialTransactionType.Receipt && tx.QuantityAfter == 3.125m));
        }
        await page.GotoAsync($"{fixture.BaseUrl}/Materials/Edit/{id}");
        Assert.False(await page.Locator("#CurrentStock").IsEditableAsync());
        var response = await Post(context, $"/Materials/Edit/{id}", await Token(page), new()
        {
            ["Id"] = id.ToString(), ["MaterialCode"] = setup.Marker + "-NEW", ["Name"] = setup.Marker + "-NEW",
            ["Unit"] = "kg", ["CurrentStock"] = "999", ["ConcurrencyStamp"] = stamp, ["IsActive"] = "true"
        });
        Assert.Equal(200, response.Status);
        Assert.Contains("Không được sửa tồn kho", System.Net.WebUtility.HtmlDecode(await response.TextAsync()));
        await page.GotoAsync(fixture.BaseUrl + "/Materials/CreateRequest");
        var invalid = await Post(context, "/Materials/CreateRequest", await Token(page), new()
        {
            ["ProjectId"] = fixture.ActiveId.ToString(), ["Items[0].MaterialId"] = setup.MaterialId.ToString(),
            ["Items[0].QuantityRequested"] = "0"
        });
        Assert.Equal(200, invalid.Status);
        Assert.Contains("field-validation-error", await invalid.TextAsync());
        await using var verify = fixture.OpenDb();
        Assert.Equal(3.125m, (await verify.Materials.SingleAsync(item => item.Id == id)).CurrentStock);
    }

    [Fact]
    public async Task ReviewRejectAndIssue_UseRealFormsAndDisplayHistory()
    {
        var setup = await Prepare();
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Admin");
        await page.GotoAsync($"{fixture.BaseUrl}/Materials/Details/{setup.PendingId}");
        await page.GetByRole(AriaRole.Button, new() { Name = "Duyệt", Exact = true }).ClickAsync();
        await page.WaitForURLAsync("**/Materials");
        await page.GotoAsync($"{fixture.BaseUrl}/Materials/Details/{setup.PendingId}");
        await page.Locator("#ReceiverName").FillAsync("Đội nhận mẫu");
        await page.Locator("#HandoverNote").FillAsync("Bàn giao UI");
        await page.Locator("#DocumentReference").FillAsync("PX-UI");
        await page.GetByRole(AriaRole.Button, new() { Name = "Xuất vật tư", Exact = true }).ClickAsync();
        await page.WaitForURLAsync("**/Materials");
        await page.GotoAsync($"{fixture.BaseUrl}/Materials/Details/{setup.RejectId}");
        await page.Locator("#rejectionReason").FillAsync("Không phù hợp");
        await page.GetByRole(AriaRole.Button, new() { Name = "Từ chối", Exact = true }).ClickAsync();
        await page.WaitForURLAsync("**/Materials");
        await page.GotoAsync(fixture.BaseUrl + "/Materials/History");
        Assert.Contains("PX-UI", await (await context.APIRequest.GetAsync(
            $"{fixture.BaseUrl}/Materials/Details/{setup.PendingId}")).TextAsync());
        Assert.True(await page.Locator("#material-transactions tbody tr").CountAsync() > 0);
        Assert.Contains("IssueRequest", await page.Locator("#material-audit").InnerTextAsync());
        await using var verify = fixture.OpenDb();
        var rejected = await verify.MaterialRequests.SingleAsync(item => item.Id == setup.RejectId);
        Assert.Equal(MaterialRequestStatus.Rejected, rejected.Status);
        Assert.Equal("Không phù hợp", rejected.RejectionReason);
        Assert.Equal("Đội nhận mẫu", (await verify.MaterialRequests.SingleAsync(item => item.Id == setup.PendingId)).ReceiverName);
    }

    [Fact]
    public async Task MaterialSearches_AreIndependent_AndAuditShowsFullSafeDetails()
    {
        var setup = await Prepare();
        int auditId, legacyId, rejectionAuditId;
        string actorName;
        var detailText = setup.Marker + "-CHI-TIET-<img src=x onerror=alert(1)>";
        await using (var db = fixture.OpenDb())
        {
            var admin = await db.Users.SingleAsync(item => item.Email == fixture.Emails["Admin"]);
            actorName = MaterialAuditPresentation.ActorName(admin.FullName, admin.UserName, admin.Email, admin.Id);
            var audit = new MaterialAuditLog { EntityType = "MaterialRequest", EntityId = setup.PendingId,
                ProjectId = fixture.ActiveId, Action = "CreateRequest", PerformedByUserId = admin.Id,
                Detail = System.Text.Json.JsonSerializer.Serialize(new { OldValue = "cũ", NewValue = detailText }) };
            var legacy = new MaterialAuditLog { EntityType = "LegacyType", EntityId = setup.PendingId,
                ProjectId = fixture.ActiveId, Action = "LegacyAction", PerformedByUserId = admin.Id,
                Detail = setup.Marker + "-LEGACY <raw>" };
            var rejection = new MaterialAuditLog { EntityType = "MaterialRequest", EntityId = setup.PendingId,
                ProjectId = fixture.ActiveId, Action = "RejectRequest", PerformedByUserId = admin.Id,
                Detail = System.Text.Json.JsonSerializer.Serialize(new
                {
                    OldValue = new { Status = 0 },
                    NewValue = new { Status = 2, RejectionReason = setup.Marker + new string('x', 500) }
                }) };
            db.MaterialAuditLogs.AddRange(audit, legacy, rejection);
            await db.SaveChangesAsync();
            auditId = audit.Id;
            legacyId = legacy.Id;
            rejectionAuditId = rejection.Id;
        }
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Admin");
        await page.GotoAsync(fixture.BaseUrl + "/Materials");
        await page.Locator("#catalog-search").FillAsync(setup.Marker + "-0");
        Assert.True(await page.Locator($"#material-catalog tr[data-material-id='{setup.MaterialId}']").IsVisibleAsync());
        Assert.False(await page.Locator($"#material-catalog tr[data-material-id='{setup.SecondMaterialId}']").IsVisibleAsync());
        Assert.Contains("1 /", await page.Locator("[data-material-search]").Nth(0).Locator("[data-search-count]").InnerTextAsync());
        await page.Locator("#requests-search").FillAsync("#" + setup.PendingId);
        Assert.True(await page.Locator($"#material-requests tr[data-request-id='{setup.PendingId}']").IsVisibleAsync());
        Assert.False(await page.Locator($"#material-requests tr[data-request-id='{setup.ApprovedId}']").IsVisibleAsync());
        Assert.True(await page.Locator($"#material-requests tr[data-request-id='{setup.PendingId}'] a").CountAsync() > 0);
        await page.Locator("#requests-search").FillAsync("Chờ duyệt");
        Assert.True(await page.Locator($"#material-requests tr[data-request-id='{setup.PendingId}']").IsVisibleAsync());
        Assert.False(await page.Locator($"#material-requests tr[data-request-id='{setup.ApprovedId}']").IsVisibleAsync());
        await page.Locator("#requests-search").FillAsync(setup.Marker + "-0");
        Assert.True(await page.Locator($"#material-requests tr[data-request-id='{setup.PendingId}']").IsVisibleAsync());
        await page.GetByRole(AriaRole.Button, new() { Name = "Xóa tìm kiếm phiếu" }).ClickAsync();
        Assert.True(await page.Locator($"#material-requests tr[data-request-id='{setup.ApprovedId}']").IsVisibleAsync());
        Assert.False(await page.Locator($"#material-catalog tr[data-material-id='{setup.SecondMaterialId}']").IsVisibleAsync());
        await page.Locator("#catalog-search").FillAsync("không-có-vật-tư-này");
        Assert.True(await page.Locator("#material-catalog [data-empty-row]").IsVisibleAsync());
        await page.GetByRole(AriaRole.Button, new() { Name = "Xóa tìm kiếm vật tư" }).ClickAsync();
        Assert.True(await page.Locator($"#material-catalog tr[data-material-id='{setup.SecondMaterialId}']").IsVisibleAsync());

        await page.GotoAsync(fixture.BaseUrl + "/Materials/History");
        var auditRow = page.Locator($"#material-audit tr[data-audit-id='{auditId}']");
        Assert.Equal(1, await auditRow.CountAsync());
        Assert.Contains("Phiếu yêu cầu vật tư", await auditRow.InnerTextAsync());
        Assert.Contains("Tạo phiếu", await auditRow.InnerTextAsync());
        Assert.Contains("CreateRequest", await auditRow.InnerTextAsync());
        Assert.Contains(actorName, await auditRow.InnerTextAsync());
        var rejectionRow = page.Locator($"#material-audit tr[data-audit-id='{rejectionAuditId}']");
        var summary = rejectionRow.Locator(".material-audit-summary");
        Assert.Contains("Chờ duyệt → Bị từ chối", await summary.InnerTextAsync());
        Assert.Contains("Lý do:", await summary.InnerTextAsync());
        Assert.True(await summary.EvaluateAsync<bool>("el => el.getBoundingClientRect().height <= parseFloat(getComputedStyle(el).lineHeight) * 2 + 1"));
        Assert.Equal(0, await rejectionRow.Locator("pre").CountAsync());
        await page.Locator("#transactions-search").FillAsync(setup.Marker + "-0");
        Assert.Contains("1 /", await page.Locator("[data-material-search]").Nth(0).Locator("[data-search-count]").InnerTextAsync());
        var transactionRow = page.Locator("#material-transactions tr[data-search-row]").Filter(new() { HasText = setup.Marker + "-0" });
        foreach (var column in new[] { 0, 3, 4, 5, 6, 7, 8 })
        {
            var value = (await transactionRow.Locator("td").Nth(column).InnerTextAsync()).Trim();
            await page.Locator("#transactions-search").FillAsync(value);
            Assert.True(await transactionRow.IsVisibleAsync());
        }
        await page.Locator("#transactions-search").FillAsync(setup.Marker + "-0");
        await page.Locator("#audit-search").FillAsync(actorName);
        Assert.True(await auditRow.IsVisibleAsync());
        await page.Locator("#audit-search").FillAsync(detailText);
        Assert.True(await auditRow.IsVisibleAsync());
        await auditRow.GetByRole(AriaRole.Button, new() { Name = "Xem JSON gốc" }).ClickAsync();
        var modal = page.Locator("#material-audit-modal");
        await modal.WaitForAsync(new() { State = WaitForSelectorState.Visible });
        await using (var db = fixture.OpenDb())
            Assert.Equal((await db.MaterialAuditLogs.SingleAsync(item => item.Id == auditId)).Detail,
                await modal.Locator("pre").InnerTextAsync());
        Assert.Equal(0, await auditRow.Locator("img").CountAsync());
        Assert.Equal(0, await modal.Locator("img").CountAsync());
        await modal.GetByRole(AriaRole.Button, new() { Name = "Đóng" }).ClickAsync();
        await modal.WaitForAsync(new() { State = WaitForSelectorState.Hidden });
        await page.GetByRole(AriaRole.Button, new() { Name = "Xóa tìm kiếm kiểm toán" }).ClickAsync();
        Assert.Equal(setup.Marker + "-0", await page.Locator("#transactions-search").InputValueAsync());
        await page.Locator("#audit-search").FillAsync(setup.Marker + "-LEGACY");
        var legacyRow = page.Locator("#material-audit tr[data-search-row]").Filter(new() { HasText = "LegacyAction" });
        Assert.True(await legacyRow.IsVisibleAsync());
        Assert.Contains("không phải JSON", await legacyRow.Locator(".material-audit-summary").InnerTextAsync());
        await legacyRow.GetByRole(AriaRole.Button, new() { Name = "Xem nội dung gốc (không phải JSON)" }).ClickAsync();
        await modal.WaitForAsync(new() { State = WaitForSelectorState.Visible });
        Assert.Equal(setup.Marker + "-LEGACY <raw>", await modal.Locator("pre").InnerTextAsync());
        await modal.GetByRole(AriaRole.Button, new() { Name = "Đóng" }).ClickAsync();
        await modal.WaitForAsync(new() { State = WaitForSelectorState.Hidden });
        await page.Locator("#audit-search").FillAsync("không-có-audit-này");
        Assert.True(await page.Locator("#material-audit [data-empty-row]").IsVisibleAsync());
        await using var verify = fixture.OpenDb();
        Assert.Contains(detailText, System.Text.Json.JsonDocument.Parse(
            (await verify.MaterialAuditLogs.SingleAsync(item => item.Id == auditId)).Detail)
            .RootElement.GetProperty("NewValue").GetString());
        Assert.Equal(setup.Marker + "-LEGACY <raw>",
            (await verify.MaterialAuditLogs.SingleAsync(item => item.Id == legacyId)).Detail);
    }

    [Fact]
    public async Task ScopeAndReadOnlyProjects_AreEnforcedOnDirectEndpointsAndForms()
    {
        var setup = await Prepare();
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Materials Staff");
        await page.GotoAsync(fixture.BaseUrl + "/Materials/CreateRequest");
        Assert.Equal(0, await page.Locator($"#ProjectId option[value='{fixture.OutsideId}']").CountAsync());
        var token = await Token(page);
        Assert.Equal(403, (await context.APIRequest.GetAsync(
            $"{fixture.BaseUrl}/Materials/Details/{setup.OutsideRequestId}", new() { MaxRedirects = 0 })).Status);
        Assert.Equal(403, (await Post(context, "/Materials/Approve", token, new()
            { ["id"] = setup.OutsideRequestId.ToString(), ["concurrencyStamp"] = setup.OutsideStamp })).Status);
        await using (var db = fixture.OpenDb())
        {
            (await db.Projects.SingleAsync(item => item.Id == fixture.ActiveId)).Status = ProjectStatus.Completed;
            await db.SaveChangesAsync();
        }
        try
        {
            await page.GotoAsync($"{fixture.BaseUrl}/Materials/Details/{setup.PendingId}");
            Assert.Equal(0, await page.GetByRole(AriaRole.Button, new() { Name = "Duyệt", Exact = true }).CountAsync());
            var response = await Post(context, "/Materials/Issue", token, new()
                { ["id"] = setup.ApprovedId.ToString(), ["ConcurrencyStamp"] = setup.ApprovedStamp });
            Assert.Equal(302, response.Status);
            await page.GotoAsync(fixture.BaseUrl + "/Materials");
            Assert.Contains("Dự án đã hoàn thành", await page.Locator(".alert-danger").InnerTextAsync());
            await using var verify = fixture.OpenDb();
            Assert.Equal(MaterialRequestStatus.Approved, (await verify.MaterialRequests.SingleAsync(item => item.Id == setup.ApprovedId)).Status);
        }
        finally
        {
            await using var db = fixture.OpenDb();
            (await db.Projects.SingleAsync(item => item.Id == fixture.ActiveId)).Status = ProjectStatus.InProgress;
            await db.SaveChangesAsync();
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task StaleLoginCookie_CannotBypassInactiveAccountOrRevokedDatabaseRole(bool revokeRole)
    {
        await Prepare();
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Materials Staff");
        var token = await Token(page);
        await using var db = fixture.OpenDb();
        var actor = await db.Users.SingleAsync(item => item.Email == fixture.Emails["Materials Staff"]);
        var role = await db.UserRoles.SingleAsync(item => item.UserId == actor.Id);
        if (revokeRole) db.UserRoles.Remove(role);
        else actor.IsActive = false;
        await db.SaveChangesAsync();
        try
        {
            Assert.Equal(403, (await context.APIRequest.GetAsync(fixture.BaseUrl + "/Materials", new() { MaxRedirects = 0 })).Status);
            Assert.Equal(403, (await Post(context, "/Materials/Create", token, new()
                { ["MaterialCode"] = "STALE", ["Name"] = "Stale", ["Unit"] = "kg" })).Status);
        }
        finally
        {
            if (revokeRole) db.UserRoles.Add(role);
            else actor.IsActive = true;
            await db.SaveChangesAsync();
        }
    }

    [Fact]
    public async Task PendingEdit_UsesSameMultiLineViewAndPreservesProject()
    {
        var setup = await Prepare();
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Site Manager");
        await page.GotoAsync($"{fixture.BaseUrl}/Materials/EditRequest/{setup.PendingId}");
        Assert.True(await page.Locator("select[name='ProjectId']").IsDisabledAsync());
        await page.Locator("#Notes").FillAsync(setup.Marker + "-EDITED");
        await page.Locator("#add-material-line").ClickAsync();
        await page.Locator("select[name='Items[1].MaterialId']").SelectOptionAsync(setup.SecondMaterialId.ToString());
        await page.Locator("input[name='Items[1].QuantityRequested']").FillAsync("0.125");
        await page.GetByRole(AriaRole.Button, new() { Name = "Lưu phiếu", Exact = true }).ClickAsync();
        await page.WaitForURLAsync("**/Materials");
        Assert.Contains("Đã cập nhật phiếu", await page.Locator(".alert-success").InnerTextAsync());
        await using var verify = fixture.OpenDb();
        var saved = await verify.MaterialRequests.Include(item => item.Items).SingleAsync(item => item.Id == setup.PendingId);
        Assert.Equal(fixture.ActiveId, saved.ProjectId);
        Assert.Equal(2, saved.Items.Count);
        Assert.Equal(setup.Marker + "-EDITED", saved.Notes);
    }

    [Fact]
    public async Task AdminSelfApprovalAndMissingAntiforgery_DoNotChangeRequest()
    {
        var setup = await Prepare();
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Admin");
        await page.GotoAsync($"{fixture.BaseUrl}/Materials/Details/{setup.OutsideRequestId}");
        Assert.Equal(0, await page.GetByRole(AriaRole.Button, new() { Name = "Duyệt", Exact = true }).CountAsync());
        Assert.Equal(302, (await Post(context, "/Materials/Approve", await Token(page), new()
            { ["id"] = setup.OutsideRequestId.ToString(), ["concurrencyStamp"] = setup.OutsideStamp })).Status);
        await page.GotoAsync(fixture.BaseUrl + "/Materials");
        Assert.Contains("Không được tự duyệt", await page.Locator(".alert-danger").InnerTextAsync());
        var form = context.APIRequest.CreateFormData();
        form.Append("id", setup.PendingId.ToString());
        form.Append("concurrencyStamp", setup.PendingStamp);
        Assert.Equal(400, (await context.APIRequest.PostAsync(fixture.BaseUrl + "/Materials/Approve",
            new() { Form = form, MaxRedirects = 0 })).Status);
        await using var verify = fixture.OpenDb();
        Assert.Equal(MaterialRequestStatus.Pending,
            (await verify.MaterialRequests.SingleAsync(item => item.Id == setup.PendingId)).Status);
        Assert.Equal(MaterialRequestStatus.Pending,
            (await verify.MaterialRequests.SingleAsync(item => item.Id == setup.OutsideRequestId)).Status);
    }

    [Fact]
    public async Task LinkedSeed_IsIdempotent_AndAllEightNewAccountsCanUseUiWithCorrectRestrictions()
    {
        await using var db = fixture.OpenDb();
        var oldPasswords = await db.Users.AsNoTracking().ToDictionaryAsync(u => u.Id, u => u.PasswordHash);
        var linked = new Project { ProjectCode = "T05F26-A", Name = "Existing linked project", Status = ProjectStatus.InProgress };
        var outside = new Project { ProjectCode = "FAKE-TASK03-P01", Name = "Existing outside project", Status = ProjectStatus.InProgress };
        db.Projects.AddRange(linked, outside);
        await db.SaveChangesAsync();
        var phase = new ProjectPhase { ProjectId = linked.Id, Name = "Existing phase" };
        db.ProjectPhases.Add(phase);
        await db.SaveChangesAsync();
        var item = new WorkItem { ProjectId = linked.Id, ProjectPhaseId = phase.Id,
            WbsCode = "OLD.1", Name = "Existing item", Level = 1 };
        db.WorkItems.Add(item);
        await db.SaveChangesAsync();
        db.Tasks.AddRange(
            new WorkTask { ProjectId = linked.Id, WorkItemId = item.Id, Title = "Existing linked task",
                PlannedStartDate = DateTime.Today, PlannedEndDate = DateTime.Today.AddDays(10) },
            new WorkTask { ProjectId = outside.Id, Title = "Existing outside task",
                PlannedStartDate = DateTime.Today, PlannedEndDate = DateTime.Today.AddDays(10) });
        db.ConstructionTeams.Add(new() { ProjectId = linked.Id, Name = "[TASK07] Đội thi công A" });
        var oldAdmin = await db.Users.SingleAsync(u => u.Email == fixture.Emails["Admin"]);
        db.ConstructionLogs.Add(new() { ProjectId = linked.Id, CreatedById = oldAdmin.Id,
            WorkPerformed = "[TASK07] Nhật ký đội thi công A", LogDate = DateTime.Today });
        await db.SaveChangesAsync();
        var services = new ServiceCollection();
        services.AddLogging().AddSingleton(db);
        services.AddIdentityCore<ApplicationUser>().AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<ApplicationDbContext>();
        await using var provider = services.BuildServiceProvider();
        var seeder = new Task08TestDataSeeder(db, provider.GetRequiredService<UserManager<ApplicationUser>>());
        var password = "Test08-" + Guid.NewGuid().ToString("N") + "!";
        var first = await seeder.SeedAsync(password);
        Assert.False(first.AlreadySeeded);
        var catalogService = new MaterialService(db);
        var edited = await catalogService.GetMaterialAsync(first.Materials.Single(m => m.Code == "TASK08-CEMENT").Id,
            Task08TestDataSeeder.UserId("materials"));
        edited!.Name += " (UI)";
        var savedMetadata = await catalogService.SaveMaterialAsync(edited, Task08TestDataSeeder.UserId("materials"));
        Assert.True(savedMetadata.Succeeded, savedMetadata.Error);
        var counts = new[] { await db.Users.CountAsync(), await db.MaterialRequests.CountAsync(),
            await db.MaterialTransactions.CountAsync(), await db.MaterialAuditLogs.CountAsync(),
            await db.HrAuditLogs.CountAsync(), await db.TaskAuditLogs.CountAsync(), await db.ProjectMembers.CountAsync() };
        var second = await seeder.SeedAsync(password);
        Assert.True(second.AlreadySeeded);
        Assert.Equal(edited.Name, second.Materials.Single(m => m.Code == "TASK08-CEMENT").Name);
        Assert.Equal(counts, new[] { await db.Users.CountAsync(), await db.MaterialRequests.CountAsync(),
            await db.MaterialTransactions.CountAsync(), await db.MaterialAuditLogs.CountAsync(),
            await db.HrAuditLogs.CountAsync(), await db.TaskAuditLogs.CountAsync(), await db.ProjectMembers.CountAsync() });
        foreach (var (id, hash) in oldPasswords)
            Assert.Equal(hash, (await db.Users.AsNoTracking().SingleAsync(u => u.Id == id)).PasswordHash);
        var outsideRequest = first.Requests.Single(r => r.Label == "[TASK08] OUTSIDE");
        var approved = first.Requests.Single(r => r.Label == "[TASK08] APPROVED");
        var shortage = first.Requests.Single(r => r.Label == "[TASK08] SHORTAGE");
        foreach (var account in Task08TestDataSeeder.Accounts)
        {
            await using var context = await fixture.Browser.NewContextAsync();
            var page = await context.NewPageAsync();
            await page.GotoAsync(fixture.BaseUrl + "/Identity/Account/Login");
            await page.Locator("#Input_Email").FillAsync(Task08TestDataSeeder.Email(account.Key));
            await page.Locator("#Input_Password").FillAsync(password);
            await page.Locator("form").Filter(new() { Has = page.Locator("#Input_Password") })
                .Locator("button[type=submit]").ClickAsync();
            await page.WaitForURLAsync(url => !url.Contains("/Account/Login", StringComparison.OrdinalIgnoreCase));
            Assert.Equal(account.Key == "client" ? 403 : 200,
                (await context.APIRequest.GetAsync(fixture.BaseUrl + "/Materials", new() { MaxRedirects = 0 })).Status);
            if (account.Key == "client") continue;
            await page.GotoAsync(fixture.BaseUrl + "/Materials");
            Assert.Equal(account.Key == "worker" ? 0 : 1,
                await page.Locator("#material-catalog th").Filter(new() { HasText = "Tồn kho chung" }).CountAsync());
            Assert.Equal(account.Key is "admin" or "director" ? 200 : 403,
                (await context.APIRequest.GetAsync($"{fixture.BaseUrl}/Materials/Details/{outsideRequest.Id}",
                    new() { MaxRedirects = 0 })).Status);
            var token = await Token(page);
            if (account.Key == "manager")
                Assert.Equal(403, (await Post(context, "/Materials/Issue", token, new()
                    { ["id"] = approved.Id.ToString(), ["ConcurrencyStamp"] =
                        (await db.MaterialRequests.AsNoTracking().SingleAsync(r => r.Id == approved.Id)).ConcurrencyStamp })).Status);
            if (account.Key is "admin" or "director" or "manager" or "materials")
            {
                var self = await db.MaterialRequests.AsNoTracking().SingleAsync(r =>
                    r.Notes == "[TASK08] SELF-" + account.Key.ToUpperInvariant());
                Assert.Equal(302, (await Post(context, "/Materials/Approve", token, new()
                    { ["id"] = self.Id.ToString(), ["concurrencyStamp"] = self.ConcurrencyStamp })).Status);
                Assert.Equal(MaterialRequestStatus.Pending,
                    (await db.MaterialRequests.AsNoTracking().SingleAsync(r => r.Id == self.Id)).Status);
            }
            if (account.Key != "materials") continue;
            var pendingShortage = await db.MaterialRequests.AsNoTracking().SingleAsync(r => r.Id == shortage.Id);
            Assert.Equal(302, (await Post(context, "/Materials/Issue", token, new()
                { ["id"] = shortage.Id.ToString(), ["ConcurrencyStamp"] = pendingShortage.ConcurrencyStamp })).Status);
            await page.GotoAsync(fixture.BaseUrl + "/Materials");
            Assert.Contains("thiếu", await page.Locator(".alert-danger").InnerTextAsync());
            var closed = await db.MaterialRequests.AsNoTracking().Include(r => r.Project)
                .SingleAsync(r => r.Notes == "[TASK08] COMPLETE-APPROVED");
            Assert.Equal(302, (await Post(context, "/Materials/Issue", await Token(page), new()
                { ["id"] = closed.Id.ToString(), ["ConcurrencyStamp"] = closed.ConcurrencyStamp })).Status);
            Assert.Equal(MaterialRequestStatus.Approved,
                (await db.MaterialRequests.AsNoTracking().SingleAsync(r => r.Id == closed.Id)).Status);
        }
        Assert.Equal(counts[2], await db.MaterialTransactions.CountAsync());
        Assert.Equal(counts[3], await db.MaterialAuditLogs.CountAsync());
    }

    private sealed record Setup(string Marker, int MaterialId, int SecondMaterialId,
        int PendingId, string PendingStamp, int ApprovedId, string ApprovedStamp,
        int RejectId, int OutsideRequestId, string OutsideStamp);

    private async Task<Setup> Prepare()
    {
        var marker = "MU-" + Guid.NewGuid().ToString("N").ToUpperInvariant();
        await using var db = fixture.OpenDb();
        var admin = (await db.Users.SingleAsync(item => item.Email == fixture.Emails["Admin"])).Id;
        var manager = (await db.Users.SingleAsync(item => item.Email == fixture.Emails["Project Manager"])).Id;
        var maker = (await db.Users.SingleAsync(item => item.Email == fixture.Emails["Site Manager"])).Id;
        (await db.Projects.SingleAsync(item => item.Id == fixture.ActiveId)).ProjectManagerId = manager;
        await db.SaveChangesAsync();
        var service = new MaterialService(db);
        var ids = new List<int>();
        for (var index = 0; index < 2; index++)
        {
            var code = marker + "-" + index;
            var saved = await service.SaveMaterialAsync(new()
            {
                MaterialCode = code, Name = code, Unit = "kg", CurrentStock = 10, OpeningProjectId = fixture.ActiveId
            }, admin);
            Assert.True(saved.Succeeded, saved.Error);
            ids.Add((await db.Materials.SingleAsync(item => item.MaterialCode == code)).Id);
        }
        async Task<MaterialRequest> New(int projectId, string actor)
        {
            var result = await service.CreateRequestAsync(new()
            {
                ProjectId = projectId, Notes = marker,
                Items = [new() { MaterialId = ids[0], QuantityRequested = 1 }]
            }, actor);
            Assert.True(result.Succeeded, result.Error);
            return await db.MaterialRequests.AsNoTracking().OrderByDescending(item => item.Id).FirstAsync();
        }
        var pending = await New(fixture.ActiveId, maker);
        var approved = await New(fixture.ActiveId, maker);
        Assert.True((await service.SetRequestStatusAsync(approved.Id, MaterialRequestStatus.Approved,
            admin, approved.ConcurrencyStamp)).Succeeded);
        approved = await db.MaterialRequests.AsNoTracking().SingleAsync(item => item.Id == approved.Id);
        var reject = await New(fixture.ActiveId, maker);
        var outside = await New(fixture.OutsideId, admin);
        return new(marker, ids[0], ids[1], pending.Id, pending.ConcurrencyStamp,
            approved.Id, approved.ConcurrencyStamp, reject.Id, outside.Id, outside.ConcurrencyStamp);
    }

    private static Task<string> Token(IPage page) =>
        page.Locator("form[action*='/Account/Logout'] input[name='__RequestVerificationToken']").InputValueAsync();

    private Task<IAPIResponse> Post(IBrowserContext context, string path, string token, Dictionary<string, string> values)
    {
        var form = context.APIRequest.CreateFormData();
        form.Append("__RequestVerificationToken", token);
        foreach (var item in values) form.Append(item.Key, item.Value);
        return context.APIRequest.PostAsync(fixture.BaseUrl + path,
            new() { Form = form, MaxRedirects = 0 });
    }
}
