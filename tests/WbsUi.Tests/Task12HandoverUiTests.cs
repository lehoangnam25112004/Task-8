using ConstructionProjectManagement.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using Task = System.Threading.Tasks.Task;

namespace WbsUi.Tests;

public sealed class Task12HandoverOptionsUiTests(WbsUiFixture fixture) : IClassFixture<WbsUiFixture>
{
    [Fact]
    public async Task LinkSelectorsShowOnlyVisibleEligibleItemsAndSubmitExistingForms()
    {
        int handoverId, versionId, linkedVersionId, draftVersionId, otherVersionId, archivedVersionId;
        int inspectionId, linkedInspectionId, pendingInspectionId, outsideScopeInspectionId;
        var marker = Guid.NewGuid().ToString("N");
        await using (var db = fixture.OpenDb())
        {
            var manager = await db.Users.SingleAsync(user => user.Email == fixture.Emails[RoleNames.ProjectManager]);
            ProjectDocument MakeDocument(int projectId, string code, DocumentApprovalStatus status, bool archived = false) => new()
            {
                ProjectId = projectId, DocumentCode = code, Title = "Tài liệu chọn", Category = "Other",
                FileName = "demo.pdf", StoredFileName = "demo.pdf", ContentType = "application/pdf",
                UploadedById = manager.Id, CreatedByUserId = manager.Id, ApprovalStatus = status, IsArchived = archived,
                Versions = [new DocumentVersion
                {
                    VersionNumber = 2, OriginalFileName = "demo.pdf", StoredFileName = "demo.pdf",
                    RelativeStoragePath = "Documents/demo.pdf", ContentType = "application/pdf",
                    UploadedById = manager.Id, CreatedByUserId = manager.Id, ApprovalStatus = status
                }]
            };
            var document = MakeDocument(fixture.ActiveId, "VALID-" + marker, DocumentApprovalStatus.Approved);
            var linkedDocument = MakeDocument(fixture.ActiveId, "LINKED-" + marker, DocumentApprovalStatus.Approved);
            var draftDocument = MakeDocument(fixture.ActiveId, "DRAFT-" + marker, DocumentApprovalStatus.Draft);
            var otherDocument = MakeDocument(fixture.OutsideId, "OTHER-" + marker, DocumentApprovalStatus.Approved);
            var archivedDocument = MakeDocument(fixture.ActiveId, "ARCHIVED-" + marker, DocumentApprovalStatus.Approved, true);
            var task = new ConstructionProjectManagement.Models.Task
            {
                ProjectId = fixture.ActiveId, WorkItemId = fixture.ChildId, Title = "Công việc được chọn"
            };
            var outsideTask = new ConstructionProjectManagement.Models.Task
            {
                ProjectId = fixture.ActiveId, WorkItemId = fixture.ItemId, Title = "Công việc ngoài phạm vi"
            };
            db.AddRange(document, linkedDocument, draftDocument, otherDocument, archivedDocument, task, outsideTask);
            await db.SaveChangesAsync();
            InspectionRequest MakeInspection(string code, ConstructionProjectManagement.Models.Task item, bool accepted) => new()
            {
                ProjectId = fixture.ActiveId, TaskId = item.Id, RequestedById = manager.Id,
                InspectionCode = code, Result = accepted ? InspectionResult.Passed : InspectionResult.Pending,
                AcceptedAt = accepted ? DateTime.UtcNow : null
            };
            var inspection = MakeInspection("NT-VALID-" + marker, task, true);
            var linkedInspection = MakeInspection("NT-LINKED-" + marker, task, true);
            var pendingInspection = MakeInspection("NT-PENDING-" + marker, task, false);
            var outsideInspection = MakeInspection("NT-OUTSIDE-" + marker, outsideTask, true);
            db.AddRange(inspection, linkedInspection, pendingInspection, outsideInspection);
            await db.SaveChangesAsync();
            var handover = new ProjectHandover
            {
                ProjectId = fixture.ActiveId, WorkItemId = fixture.ChildId, Title = "Chọn hồ sơ",
                HandedOverById = manager.Id, ReceivedByName = "Người nhận", Status = HandoverStatus.Draft,
                Documents = [new HandoverDocumentLink
                {
                    ProjectDocumentId = linkedDocument.Id, DocumentVersionId = linkedDocument.Versions.Single().Id,
                    DocumentRole = "TransferMinute", LinkedById = manager.Id
                }],
                Inspections = [new HandoverInspectionLink { InspectionRequestId = linkedInspection.Id, LinkedById = manager.Id }]
            };
            db.ProjectHandovers.Add(handover);
            await db.SaveChangesAsync();
            handoverId = handover.Id;
            versionId = document.Versions.Single().Id;
            linkedVersionId = linkedDocument.Versions.Single().Id;
            draftVersionId = draftDocument.Versions.Single().Id;
            otherVersionId = otherDocument.Versions.Single().Id;
            archivedVersionId = archivedDocument.Versions.Single().Id;
            inspectionId = inspection.Id;
            linkedInspectionId = linkedInspection.Id;
            pendingInspectionId = pendingInspection.Id;
            outsideScopeInspectionId = outsideInspection.Id;
        }

        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, RoleNames.SupervisingEngineer);
        await page.GotoAsync($"{fixture.BaseUrl}/Handover/Details/{handoverId}#documents");
        var versions = page.Locator("select[name=versionId]");
        var inspections = page.Locator("select[name=inspectionId]");
        Assert.Contains($"VALID-{marker} — Tài liệu chọn (v2 - demo.pdf)", await versions.InnerTextAsync());
        Assert.Equal(1, await versions.Locator($"option[value='{versionId}']").CountAsync());
        foreach (var excluded in new[] { linkedVersionId, draftVersionId, otherVersionId, archivedVersionId })
            Assert.Equal(0, await versions.Locator($"option[value='{excluded}']").CountAsync());
        Assert.Contains($"NT-VALID-{marker} — Công việc được chọn", await inspections.InnerTextAsync());
        Assert.Equal(1, await inspections.Locator($"option[value='{inspectionId}']").CountAsync());
        foreach (var excluded in new[] { linkedInspectionId, pendingInspectionId, outsideScopeInspectionId })
            Assert.Equal(0, await inspections.Locator($"option[value='{excluded}']").CountAsync());

        await versions.SelectOptionAsync(versionId.ToString());
        await page.RunAndWaitForResponseAsync(
            () => page.Locator("form[action*='/Handover/LinkDocument/']").GetByRole(AriaRole.Button, new() { Name = "Liên kết", Exact = true }).ClickAsync(),
            response => response.Request.Method == "GET" && response.Url.Contains($"/Handover/Details/{handoverId}", StringComparison.Ordinal));
        Assert.Contains("Đã liên kết hồ sơ", await page.Locator("main").InnerTextAsync());
        await page.GotoAsync($"{fixture.BaseUrl}/Handover/Details/{handoverId}#documents");
        Assert.True(await versions.IsDisabledAsync());
        Assert.Contains("-- Không có mục khả dụng --", await versions.InnerTextAsync());
        await inspections.SelectOptionAsync(inspectionId.ToString());
        await page.RunAndWaitForResponseAsync(
            () => page.Locator("form[action*='/Handover/LinkInspection/']").GetByRole(AriaRole.Button, new() { Name = "Liên kết nghiệm thu" }).ClickAsync(),
            response => response.Request.Method == "GET" && response.Url.Contains($"/Handover/Details/{handoverId}", StringComparison.Ordinal));
        Assert.Contains("Đã liên kết nghiệm thu", await page.Locator("main").InnerTextAsync());
        await page.GotoAsync($"{fixture.BaseUrl}/Handover/Details/{handoverId}#documents");
        Assert.True(await inspections.IsDisabledAsync());
        Assert.Contains("-- Không có mục khả dụng --", await inspections.InnerTextAsync());
    }
}

public sealed class Task12HandoverUiTests(WbsUiFixture fixture) : IClassFixture<WbsUiFixture>
{
    [Fact]
    public async Task EightRolesKeepHandoverNavigationAndActionPermissions()
    {
        foreach (var role in RoleNames.All)
        {
            await using var context = await fixture.Browser.NewContextAsync();
            var page = await fixture.LoginAsync(context, role);
            Assert.Equal(200, (await page.GotoAsync(fixture.BaseUrl + "/Handover"))!.Status);
            var manager = role is RoleNames.Admin or RoleNames.ProjectDirector or RoleNames.ProjectManager;
            var canCreate = manager || role is RoleNames.SiteManager or RoleNames.SupervisingEngineer;
            Assert.Equal(canCreate ? 1 : 0, await page.GetByRole(AriaRole.Link, new() { Name = "Lập bàn giao", Exact = true }).CountAsync());
            Assert.Equal(role is RoleNames.Admin or RoleNames.ProjectDirector ? 1 : 0,
                await page.GetByRole(AriaRole.Link, new() { Name = "Phát hành checklist chuẩn", Exact = true }).CountAsync());
            Assert.Equal(manager ? 1 : 0,
                await page.GetByRole(AriaRole.Link, new() { Name = "Hoàn thành & Lưu trữ", Exact = true }).CountAsync());
            Assert.Equal(role == RoleNames.ClientRepresentative ? 0 : 1,
                await page.GetByRole(AriaRole.Link, new() { Name = "Báo cáo bàn giao", Exact = true }).CountAsync());
            Assert.True(await page.Locator(".module-tabs a").EvaluateAllAsync<bool>(@"links => links.every(el =>
                el.classList.contains(el.getAttribute('aria-current') === 'page' ? 'btn-primary' : 'btn-outline-primary'))"));
            foreach (var link in await page.Locator(".handover-header-actions a").AllAsync())
                Assert.True(await link.EvaluateAsync<bool>(@"el => el.classList.contains('w-auto') &&
                    ![...el.classList].some(c => c.startsWith('btn-outline-')) &&
                    getComputedStyle(el).color === 'rgb(255, 255, 255)' &&
                    getComputedStyle(el).backgroundColor !== 'rgba(0, 0, 0, 0)'"));
        }
    }

    [Fact]
    public async Task HandoverFiltersProjectNamesPaginationAndDetailsKeepState()
    {
        var marker = "HANDO-UI-" + Guid.NewGuid().ToString("N");
        string projectName;
        await using (var db = fixture.OpenDb())
        {
            var manager = await db.Users.SingleAsync(x => x.Email == fixture.Emails[RoleNames.ProjectManager]);
            projectName = (await db.Projects.SingleAsync(x => x.Id == fixture.ActiveId)).Name;
            for (var index = 0; index < 23; index++)
                db.ProjectHandovers.Add(new ProjectHandover
                {
                    ProjectId = fixture.ActiveId, HandedOverById = manager.Id, ReceivedByName = "Receiver",
                    Title = marker + index, HandoverDate = new DateTime(2032, 1, 1),
                    HandoverType = HandoverType.InternalHandover, Status = HandoverStatus.Draft
                });
            await db.SaveChangesAsync();
        }
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, RoleNames.ProjectManager);
        await page.GotoAsync(fixture.BaseUrl + "/Handover");
        var original = page.Url;
        await page.Locator("select[name=projectId]").SelectOptionAsync(fixture.ActiveId.ToString());
        await page.Locator("select[name=handoverType]").SelectOptionAsync("InternalHandover");
        await page.Locator("select[name=handoverStatus]").SelectOptionAsync("Draft");
        Assert.Equal(original, page.Url);
        await page.Locator(".quality-search-controls input").FillAsync(marker);
        await page.Locator(".quality-search-controls button").ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("handoverStatus=Draft", StringComparison.Ordinal));
        await page.Locator("table tbody tr").First.WaitForAsync();
        Assert.Contains(projectName, await page.Locator("table tbody tr").First.InnerTextAsync());
        Assert.Contains("23 mục", await page.Locator(".table-pagination").InnerTextAsync());
        await Task12CostUiTests.AssertListAction(page, "Chi tiết");
        await Task12CostUiTests.AssertMobileSearch(page, ".quality-search-controls");
        await page.Locator(".table-pagination").GetByRole(AriaRole.Link, new() { Name = "2", Exact = true }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("page=2", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(3, await page.Locator("table tbody tr").CountAsync());
        await page.Locator("table tbody tr").First.GetByRole(AriaRole.Link, new() { Name = "Chi tiết" }).ClickAsync();
        Assert.True(await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth <= document.documentElement.clientWidth"));
        await page.GetByRole(AriaRole.Link, new() { Name = "Quay lại" }).ClickAsync();
        Assert.Contains("page=2", page.Url);
        foreach (var term in new[] { "Bàn giao nội bộ", "InternalHandover", "Nháp", "Draft" })
        {
            await page.Locator(".quality-search-controls input").FillAsync(term);
            await page.Locator(".quality-search-controls button").ClickAsync();
            await page.WaitForURLAsync(url => Uri.UnescapeDataString(new Uri(url).Query.Replace("+", " "))
                .Contains("keyword=" + term, StringComparison.Ordinal));
            Assert.Contains("Bàn giao nội bộ", await page.Locator("table tbody").InnerTextAsync());
        }
        await page.GetByRole(AriaRole.Link, new() { Name = "Xóa lọc" }).ClickAsync();
        Assert.DoesNotContain("handoverStatus=", page.Url);
        Assert.DoesNotContain("keyword=", page.Url);
        Assert.Equal(400, (await context.APIRequest.GetAsync(fixture.BaseUrl + "/Handover?handoverStatus=unknown")).Status);
    }

    [Fact]
    public async Task TemplateDraftDynamicRowsSubmitAndAcceptanceGate()
    {
        await using var directorContext = await fixture.Browser.NewContextAsync();
        var director = await fixture.LoginAsync(directorContext, RoleNames.ProjectDirector);
        await director.GotoAsync($"{fixture.BaseUrl}/Handover");
        await director.SetViewportSizeAsync(1366, 900);
        Assert.True(await director.Locator(".handover-header-actions").EvaluateAsync<bool>(@"actions => {
            const title = actions.parentElement.querySelector('h1').getBoundingClientRect();
            const parent = actions.parentElement.getBoundingClientRect();
            const group = actions.getBoundingClientRect();
            const buttons = [...actions.querySelectorAll('a')], a = buttons[0].getBoundingClientRect(), b = buttons[1].getBoundingClientRect();
            return buttons.length === 2 && Math.abs(title.top - group.top) < 20 &&
                Math.abs(parent.right - group.right) < 2 && Math.abs(a.top - b.top) < 2 && b.left >= a.right &&
                buttons.every(el => el.classList.contains('text-white') && el.classList.contains('w-auto') &&
                    ![...el.classList].some(c => c.startsWith('btn-outline-')) &&
                    getComputedStyle(el).color === 'rgb(255, 255, 255)');
        }"));
        await director.SetViewportSizeAsync(320, 900);
        Assert.True(await director.EvaluateAsync<bool>("() => document.documentElement.scrollWidth <= document.documentElement.clientWidth"));
        Assert.True(await director.Locator(".handover-header-actions").EvaluateAsync<bool>(@"el => {
            const [a, b] = [...el.querySelectorAll('a')].map(x => x.getBoundingClientRect());
            return Math.abs(a.top - b.top) < 2 && b.right <= document.documentElement.clientWidth;
        }"));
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
        int versionId;
        string projectDisplay;
        await using (var db = fixture.OpenDb())
        {
            var handover = await db.ProjectHandovers.Include(x => x.Items).SingleAsync(x => x.Title == title);
            var project = await db.Projects.SingleAsync(x => x.Id == fixture.ActiveId);
            projectDisplay = $"{project.ProjectCode} - {project.Name}";
            Assert.Equal(HandoverStatus.Draft, handover.Status);
            Assert.Equal(new[] { "Dòng đầu", "Dòng cuối" }, handover.Items.OrderBy(x => x.Id).Select(x => x.ItemDescription));
            id = handover.Id;
            var author = await db.Users.SingleAsync(x => x.Email == fixture.Emails[RoleNames.ProjectDirector]);
            var document = new ProjectDocument
            {
                ProjectId = fixture.ActiveId, DocumentCode = "H-UI-" + Guid.NewGuid().ToString("N"),
                Title = "Hồ sơ bàn giao dễ đọc", Category = "Other", FileName = "record.pdf",
                StoredFileName = "record.pdf", ContentType = "application/pdf", UploadedById = author.Id,
                CreatedByUserId = author.Id, ApprovalStatus = DocumentApprovalStatus.Approved,
                Versions = [new DocumentVersion
                {
                    VersionNumber = 7, OriginalFileName = "record.pdf", StoredFileName = "record.pdf",
                    RelativeStoragePath = "Documents/record.pdf", ContentType = "application/pdf",
                    UploadedById = author.Id, CreatedByUserId = author.Id, ApprovalStatus = DocumentApprovalStatus.Approved
                }]
            };
            db.ProjectDocuments.Add(document);
            await db.SaveChangesAsync();
            versionId = document.Versions.Single().Id;
            db.Set<HandoverDocumentLink>().Add(new HandoverDocumentLink
            {
                ProjectHandoverId = id, ProjectDocumentId = document.Id, DocumentVersionId = document.Versions.Single().Id,
                DocumentRole = "TransferMinute", LinkedById = author.Id
            });
            await db.SaveChangesAsync();
        }
        await director.GotoAsync($"{fixture.BaseUrl}/Handover/Details/{id}");
        Assert.Equal(0, await director.Locator(".module-tabs a").CountAsync());
        await director.GetByRole(AriaRole.Tab, new() { Name = "Hồ sơ & Nghiệm thu" }).ClickAsync();
        var documentText = await director.Locator("#documents").InnerTextAsync();
        Assert.Contains("Biên bản bàn giao", documentText);
        Assert.Contains("Hồ sơ bàn giao dễ đọc", documentText);
        Assert.Contains("7", documentText);
        var returnUrl = "/Handover?keyword=test&page=2";
        await site.GotoAsync($"{fixture.BaseUrl}/Handover/Details/{id}?returnUrl={Uri.EscapeDataString(returnUrl)}");
        await site.GetByRole(AriaRole.Link, new() { Name = "Sửa", Exact = true }).ClickAsync();
        var editModal = site.Locator("#handover-edit-modal");
        await editModal.Locator("#Notes").FillAsync("Lưu từ hộp thoại");
        await site.RunAndWaitForResponseAsync(
            () => editModal.GetByRole(AriaRole.Button, new() { Name = "Lưu nháp" }).ClickAsync(),
            response => response.Request.Method == "GET" && response.Url.Contains($"/Handover/Details/{id}", StringComparison.Ordinal));
        Assert.True(await site.Locator(".alert-success").IsVisibleAsync());
        Assert.Equal(returnUrl, await site.GetByRole(AriaRole.Link, new() { Name = "Quay lại" }).GetAttributeAsync("href"));
        Assert.Equal(5, await site.Locator("[role=tablist][aria-label='Chi tiết phiếu bàn giao'] [role=tab]").CountAsync());
        Assert.True(await site.Locator("#general").IsVisibleAsync());
        Assert.Contains(projectDisplay, await site.Locator("#general").InnerTextAsync());
        Assert.DoesNotContain($"Dự án #{fixture.ActiveId}", await site.Locator("#general").InnerTextAsync());
        Assert.Equal(0, await site.Locator(".handover-detail-actions input, .handover-detail-actions textarea").CountAsync());
        foreach (var (name, fragment) in new[] { ("Phạm vi", "scope"), ("Danh sách kiểm tra", "checklist"), ("Hồ sơ & Nghiệm thu", "documents"), ("Lịch sử", "history"), ("Thông tin chung", "general") })
        {
            await site.GetByRole(AriaRole.Tab, new() { Name = name, Exact = true }).ClickAsync();
            Assert.EndsWith("#" + fragment, site.Url);
            await site.ReloadAsync();
            Assert.True(await site.Locator("#" + fragment).IsVisibleAsync());
        }
        Assert.True(await site.Locator("form[action*='/Handover/Check/']").CountAsync() > 0);
        Assert.Equal(1, await site.Locator("form[action*='/Handover/LinkDocument/']").CountAsync());
        Assert.Equal(1, await site.Locator("form[action*='/Handover/LinkInspection/']").CountAsync());
        foreach (var width in new[] { 320, 768, 1366 })
        {
            await site.SetViewportSizeAsync(width, 900);
            foreach (var name in new[] { "Thông tin chung", "Phạm vi", "Danh sách kiểm tra", "Hồ sơ & Nghiệm thu", "Lịch sử" })
            {
                await site.GetByRole(AriaRole.Tab, new() { Name = name, Exact = true }).ClickAsync();
                Assert.True(await site.EvaluateAsync<bool>("() => document.documentElement.scrollWidth <= document.documentElement.clientWidth"));
                foreach (var form in await site.Locator("[data-detail-panel]:not([hidden]) form[data-handover-form]").AllAsync())
                    Assert.True(await form.EvaluateAsync<bool>(@"form => [...form.querySelectorAll('input:not([type=hidden]), select')].every(el => {
                        const r = el.getBoundingClientRect(), f = form.getBoundingClientRect();
                        return r.width >= Math.min(120, f.width - 16) && r.left >= 0 && r.right <= document.documentElement.clientWidth;
                    })"));
            }
        }
        Assert.True(await site.Locator("main").EvaluateAsync<bool>(@"main =>
            [...main.querySelectorAll('button.btn, a.btn')].every(el => el.classList.contains('w-auto') &&
                el.classList.contains('text-white') && ![...el.classList].some(c => c.startsWith('btn-outline-')) &&
                getComputedStyle(el).color === 'rgb(255, 255, 255)' &&
                getComputedStyle(el).backgroundColor !== 'rgba(0, 0, 0, 0)')"));
        await site.GetByRole(AriaRole.Tab, new() { Name = "Hồ sơ & Nghiệm thu" }).ClickAsync();
        Assert.True(await site.Locator("form[action*='/Handover/LinkDocument/']").EvaluateAsync<bool>(@"form => {
            const fields = [...form.querySelectorAll('input:not([type=hidden]), select')].map(el => el.getBoundingClientRect());
            const button = form.querySelector('button').getBoundingClientRect();
            return fields.length === 3 && fields.every(r => Math.abs(r.bottom - button.bottom) < 2);
        }"));
        await site.GetByRole(AriaRole.Tab, new() { Name = "Danh sách kiểm tra", Exact = true }).ClickAsync();
        var checkForm = site.Locator("#checklist form[data-handover-form]").First;
        await checkForm.Locator("input[name='items[0].EvidenceNote']").FillAsync("Chưa lưu");
        await checkForm.GetByRole(AriaRole.Button, new() { Name = "Hủy" }).ClickAsync();
        Assert.Equal("", await checkForm.Locator("input[name='items[0].EvidenceNote']").InputValueAsync());
        await checkForm.Locator("select[name='items[0].CheckStatus']").SelectOptionAsync("1");
        await checkForm.Locator("input[name='items[0].EvidenceNote']").FillAsync("Đã kiểm tra");
        await site.RunAndWaitForResponseAsync(
            () => checkForm.GetByRole(AriaRole.Button, new() { Name = "Kiểm tra" }).ClickAsync(),
            response => response.Request.Method == "GET" && response.Url.Contains($"/Handover/Details/{id}", StringComparison.Ordinal));
        await site.Locator("#checklist").WaitForAsync();
        Assert.EndsWith("#checklist", site.Url);
        Assert.True(await site.Locator("#checklist").IsVisibleAsync());
        Assert.True(await site.Locator(".alert-success").IsVisibleAsync());
        Assert.Equal(returnUrl, await site.GetByRole(AriaRole.Link, new() { Name = "Quay lại" }).GetAttributeAsync("href"));
        await site.GetByRole(AriaRole.Tab, new() { Name = "Hồ sơ & Nghiệm thu" }).ClickAsync();
        Assert.Equal(0, await site.Locator($"#versionId option[value='{versionId}']").CountAsync());
        await site.Locator("#versionId").EvaluateAsync(@"(select, value) => {
            select.disabled = false;
            select.add(new Option('Đã liên kết', value, true, true));
            select.form.querySelector('button[type=submit], button:not([type])').disabled = false;
        }", versionId.ToString());
        await site.RunAndWaitForResponseAsync(
            () => site.Locator("form[action*='/Handover/LinkDocument/']").GetByRole(AriaRole.Button, new() { Name = "Liên kết", Exact = true }).ClickAsync(),
            response => response.Request.Method == "GET" && response.Url.Contains($"/Handover/Details/{id}", StringComparison.Ordinal));
        await site.Locator("#documents").WaitForAsync();
        Assert.EndsWith("#documents", site.Url);
        Assert.True(await site.Locator(".alert-danger").IsVisibleAsync());
        Assert.Equal(returnUrl, await site.GetByRole(AriaRole.Link, new() { Name = "Quay lại" }).GetAttributeAsync("href"));
        Assert.Equal(0, await site.GetByRole(AriaRole.Button, new() { Name = "Nghiệm thu", Exact = true }).CountAsync());
        await using (var adminContext = await fixture.Browser.NewContextAsync())
        {
            var admin = await fixture.LoginAsync(adminContext, RoleNames.Admin);
            await admin.GotoAsync($"{fixture.BaseUrl}/Handover/Details/{id}");
            var beforeModal = await admin.Locator("h1").EvaluateAsync<double>("el => el.getBoundingClientRect().left");
            await admin.GetByRole(AriaRole.Button, new() { Name = "Gửi nghiệm thu", Exact = true }).ClickAsync();
            var modal = admin.Locator("#transition-Submit");
            await modal.WaitForAsync();
            Assert.InRange(Math.Abs(beforeModal - await admin.Locator("h1").EvaluateAsync<double>("el => el.getBoundingClientRect().left")), 0, 1);
            var reason = modal.Locator("textarea[name=Reason]");
            Assert.NotNull(await reason.GetAttributeAsync("required"));
            await modal.GetByRole(AriaRole.Button, new() { Name = "Xác nhận", Exact = true }).ClickAsync();
            Assert.False(await reason.EvaluateAsync<bool>("el => el.validity.valid"));
            await reason.FillAsync("Chưa gửi");
            await modal.GetByRole(AriaRole.Button, new() { Name = "Hủy" }).ClickAsync();
            await admin.GetByRole(AriaRole.Button, new() { Name = "Gửi nghiệm thu", Exact = true }).ClickAsync();
            Assert.Equal("", await reason.InputValueAsync());
            await modal.GetByRole(AriaRole.Button, new() { Name = "Hủy" }).ClickAsync();
        }
        await site.GetByRole(AriaRole.Button, new() { Name = "Gửi nghiệm thu", Exact = true }).ClickAsync();
        var submitModal = site.Locator("#transition-Submit");
        await submitModal.WaitForAsync();
        Assert.Null(await submitModal.Locator("textarea[name=Reason]").GetAttributeAsync("required"));
        Assert.True(await submitModal.Locator(".modal-footer").EvaluateAsync<bool>(@"footer => {
            const buttons = [...footer.querySelectorAll('button')], boxes = buttons.map(button => button.getBoundingClientRect());
            return buttons.length === 2 && Math.abs(boxes[0].top - boxes[1].top) < 2 &&
                buttons.every(button => button.classList.contains('text-white') && button.classList.contains('w-auto') &&
                    ![...button.classList].some(c => c.startsWith('btn-outline-')) &&
                    getComputedStyle(button).color === 'rgb(255, 255, 255)' &&
                    getComputedStyle(button).backgroundColor !== 'rgba(0, 0, 0, 0)');
        }"));
        await site.RunAndWaitForResponseAsync(
            () => submitModal.GetByRole(AriaRole.Button, new() { Name = "Xác nhận", Exact = true }).ClickAsync(),
            response => response.Request.Method == "GET" && response.Url.Contains($"/Handover/Details/{id}", StringComparison.Ordinal));
        await site.Locator(".alert-success").WaitForAsync();
        await site.Locator("#documents").WaitForAsync();
        Assert.EndsWith("#documents", site.Url);
        Assert.Equal(returnUrl, await site.GetByRole(AriaRole.Link, new() { Name = "Quay lại" }).GetAttributeAsync("href"));
        await using var engineerContext = await fixture.Browser.NewContextAsync();
        var engineer = await fixture.LoginAsync(engineerContext, RoleNames.SupervisingEngineer);
        await engineer.GotoAsync($"{fixture.BaseUrl}/Handover/Details/{id}");
        await engineer.GetByRole(AriaRole.Button, new() { Name = "Nghiệm thu", Exact = true }).ClickAsync();
        var acceptModal = engineer.Locator("#transition-Accept");
        await acceptModal.WaitForAsync();
        Assert.Null(await acceptModal.Locator("textarea[name=Reason]").GetAttributeAsync("required"));
        await engineer.RunAndWaitForResponseAsync(
            () => acceptModal.GetByRole(AriaRole.Button, new() { Name = "Xác nhận", Exact = true }).ClickAsync(),
            response => response.Request.Method == "GET" && response.Url.Contains($"/Handover/Details/{id}", StringComparison.Ordinal));
        await engineer.Locator(".alert-danger").WaitForAsync();
        await using var verify = fixture.OpenDb();
        var saved = await verify.ProjectHandovers.SingleAsync(x => x.Id == id);
        Assert.Equal(HandoverStatus.Submitted, saved.Status);
        Assert.False(saved.IsConfirmed);
        Assert.Equal(0, await verify.HandoverHistories.CountAsync(x => x.ProjectHandoverId == id && x.ActionType == "Accept"));
        await engineer.GetByRole(AriaRole.Button, new() { Name = "Từ chối", Exact = true }).ClickAsync();
        var rejectModal = engineer.Locator("#transition-Reject");
        await rejectModal.WaitForAsync();
        var rejectReason = rejectModal.Locator("textarea[name=Reason]");
        Assert.NotNull(await rejectReason.GetAttributeAsync("required"));
        await rejectModal.GetByRole(AriaRole.Button, new() { Name = "Xác nhận", Exact = true }).ClickAsync();
        Assert.False(await rejectReason.EvaluateAsync<bool>("el => el.validity.valid"));
        await rejectReason.FillAsync("Cần bổ sung hồ sơ");
        await engineer.RunAndWaitForResponseAsync(
            () => rejectModal.GetByRole(AriaRole.Button, new() { Name = "Xác nhận", Exact = true }).ClickAsync(),
            response => response.Request.Method == "GET" && response.Url.Contains($"/Handover/Details/{id}", StringComparison.Ordinal));
        await engineer.Locator(".alert-success").WaitForAsync();
        await using var rejectVerify = fixture.OpenDb();
        var rejected = await rejectVerify.ProjectHandovers.SingleAsync(x => x.Id == id);
        Assert.Equal(HandoverStatus.Rejected, rejected.Status);
        Assert.Equal("Cần bổ sung hồ sơ", rejected.RejectionReason);
    }

    [Fact]
    public async Task DetailFiltersCombineWithoutReloadAndKeepChecklistFormsAndPermissions()
    {
        int id;
        var fileName = $"handover-{Guid.NewGuid():N}.pdf";
        var documentDirectory = Path.Combine(fixture.StorageRoot, "App_Data", "Documents");
        Directory.CreateDirectory(documentDirectory);
        await File.WriteAllTextAsync(Path.Combine(documentDirectory, fileName), "%PDF-handover-test");
        await using (var db = fixture.OpenDb())
        {
            var manager = await db.Users.SingleAsync(x => x.Email == fixture.Emails[RoleNames.ProjectManager]);
            var worker = await db.Users.SingleAsync(x => x.Email == fixture.Emails[RoleNames.Worker]);
            var task = new ConstructionProjectManagement.Models.Task
            {
                ProjectId = fixture.ActiveId, WorkItemId = fixture.ChildId, Title = "Công việc Móng",
                Assignments = [new TaskAssignment { UserId = worker.Id }]
            };
            var document = new ProjectDocument
            {
                ProjectId = fixture.ActiveId, DocumentCode = "FILTER-" + Guid.NewGuid().ToString("N"),
                Title = "Hồ sơ Móng", Category = "Other", FileName = fileName,
                StoredFileName = fileName, ContentType = "application/pdf", UploadedById = manager.Id,
                CreatedByUserId = manager.Id, ApprovalStatus = DocumentApprovalStatus.Approved,
                Versions = [new DocumentVersion
                {
                    VersionNumber = 7, OriginalFileName = fileName, StoredFileName = fileName,
                    RelativeStoragePath = $"Documents/{fileName}", ContentType = "application/pdf",
                    UploadedById = manager.Id, CreatedByUserId = manager.Id, ApprovalStatus = DocumentApprovalStatus.Approved
                }]
            };
            db.AddRange(task, document);
            await db.SaveChangesAsync();
            var inspection = new InspectionRequest
            {
                ProjectId = fixture.ActiveId, TaskId = task.Id, RequestedById = manager.Id,
                InspectionCode = "NT-UI", Result = InspectionResult.Passed, AcceptedAt = DateTime.UtcNow
            };
            db.InspectionRequests.Add(inspection);
            await db.SaveChangesAsync();
            var handover = new ProjectHandover
            {
                ProjectId = fixture.ActiveId, WorkItemId = fixture.ChildId, Title = "Lọc chi tiết bàn giao",
                HandedOverById = manager.Id, ReceivedByName = "Người nhận", Status = HandoverStatus.Draft, Notes = "Ghi chú chung thử",
                Items = [
                    new HandoverItem { TaskId = task.Id, WorkItemId = fixture.ChildId, ItemDescription = "Móng bê tông", DeliveredQuantity = 12.5m, Unit = "m3", Notes = "Ghi chú móng" },
                    new HandoverItem { ItemDescription = "Hồ sơ phụ", Notes = "Ghi chú riêng tư" }
                ],
                Checklist = [
                    new HandoverChecklistItem { ItemTitle = "Kiểm tra thép", Domain = ChecklistDomain.Site, IsMandatory = true, CheckStatus = ChecklistCheckStatus.Passed, EvidenceNote = "Minh chứng Móng" },
                    new HandoverChecklistItem { ItemTitle = "Kiểm tra vật tư", Domain = ChecklistDomain.Materials, IsMandatory = false, CheckStatus = ChecklistCheckStatus.Pending }
                ],
                Documents = [new HandoverDocumentLink
                {
                    ProjectDocumentId = document.Id, DocumentVersionId = document.Versions.Single().Id,
                    DocumentRole = "TransferMinute", LinkedById = manager.Id
                }],
                Inspections = [new HandoverInspectionLink { InspectionRequestId = inspection.Id, LinkedById = manager.Id }],
                History = [
                    new HandoverHistory { ActionType = "Submit", ActorId = manager.Id, ActorNameSnapshot = "Nguyễn An", Reason = "Báo cáo Móng" },
                    new HandoverHistory { ActionType = "Reject", ActorId = manager.Id, ActorNameSnapshot = "Trần Bình", Reason = "Thiếu tài liệu" }
                ]
            };
            db.ProjectHandovers.Add(handover);
            await db.SaveChangesAsync();
            id = handover.Id;
        }
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, RoleNames.ProjectManager);
        await page.GotoAsync($"{fixture.BaseUrl}/Handover/Details/{id}");
        Assert.Equal(0, await page.Locator("#general [data-table-filter]").CountAsync());
        Assert.Contains("Ghi chú chung thử", await page.Locator("#general").InnerTextAsync());
        await page.EvaluateAsync("() => window.filterTestMarker = 123");

        await page.GetByRole(AriaRole.Tab, new() { Name = "Phạm vi" }).ClickAsync();
        var scope = page.Locator("#scope");
        await scope.Locator("[data-filter-key=wbs]").SelectOptionAsync("yes");
        await scope.Locator("[data-filter-key=quantity]").SelectOptionAsync("yes");
        Assert.Equal(2, await scope.Locator("[data-filter-entry]:visible").CountAsync());
        await scope.Locator("[data-filter-query]").FillAsync("MÓNG");
        await scope.Locator("[data-filter-query]").PressAsync("Enter");
        Assert.Equal(1, await scope.Locator("[data-filter-entry]:visible").CountAsync());
        Assert.Contains("Móng bê tông", await scope.Locator("[data-filter-entry]:visible").InnerTextAsync());
        Assert.Contains("Ghi chú móng", await scope.Locator("[data-filter-entry]:visible").InnerTextAsync());
        await Task12CostUiTests.AssertMobileSearch(page, "#scope .quality-search-controls");

        await page.GetByRole(AriaRole.Tab, new() { Name = "Danh sách kiểm tra" }).ClickAsync();
        var checklist = page.Locator("#checklist");
        await checklist.Locator("[data-filter-key=status]").SelectOptionAsync("Passed");
        await checklist.Locator("[data-filter-key=domain]").SelectOptionAsync("Site");
        Assert.Equal("Công trường", await checklist.Locator("[data-filter-key=domain] option:checked").InnerTextAsync());
        await checklist.Locator("[data-filter-key=mandatory]").SelectOptionAsync("yes");
        await checklist.Locator("[data-filter-query]").FillAsync("MINH CHỨNG MÓNG");
        await checklist.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        Assert.Equal(1, await checklist.Locator("[data-filter-entry]:visible").CountAsync());
        Assert.Equal(1, await checklist.Locator("[data-filter-entry]:visible form[action*='/Handover/Check/']").CountAsync());
        Assert.Equal(0, await checklist.Locator("[data-filter-entry][hidden] form:visible").CountAsync());
        await Task12CostUiTests.AssertMobileSearch(page, "#checklist .quality-search-controls");
        await checklist.Locator("[data-filter-query]").FillAsync("không tồn tại");
        await checklist.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        Assert.True(await checklist.Locator("[data-filter-empty]").IsVisibleAsync());
        Assert.Contains("Không tìm thấy dữ liệu phù hợp với bộ lọc.", await checklist.Locator("[data-filter-empty]").InnerTextAsync());
        await checklist.GetByRole(AriaRole.Button, new() { Name = "Xóa lọc" }).ClickAsync();
        Assert.Equal(2, await checklist.Locator("[data-filter-entry]:visible").CountAsync());

        await page.GetByRole(AriaRole.Tab, new() { Name = "Hồ sơ & Nghiệm thu" }).ClickAsync();
        var documents = page.Locator("#documents");
        await documents.Locator("[data-filter-key=kind]").SelectOptionAsync("document");
        await documents.Locator("[data-filter-key=role]").SelectOptionAsync("TransferMinute");
        await documents.Locator("[data-filter-query]").FillAsync("HỒ SƠ MÓNG");
        await documents.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        Assert.Equal(1, await documents.Locator("[data-filter-entry]:visible").CountAsync());
        var download = await documents.GetByRole(AriaRole.Link, new() { Name = "Tải", Exact = true }).GetAttributeAsync("href");
        Assert.Contains("version=7", download);
        var downloaded = await context.APIRequest.GetAsync(fixture.BaseUrl + download);
        Assert.Equal(200, downloaded.Status);
        Assert.Equal("%PDF-handover-test", await downloaded.TextAsync());
        await Task12CostUiTests.AssertMobileSearch(page, "#documents .quality-search-controls");
        await documents.Locator("[data-filter-key=kind]").SelectOptionAsync("inspection");
        await documents.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        Assert.True(await documents.Locator("[data-filter-empty]").IsVisibleAsync());
        Assert.Equal(1, await documents.Locator("form[action*='/Handover/LinkInspection/']:visible").CountAsync());
        await documents.GetByRole(AriaRole.Button, new() { Name = "Xóa lọc" }).ClickAsync();
        await documents.Locator("[data-filter-key=kind]").SelectOptionAsync("inspection");
        await documents.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        Assert.Contains("NT-UI", await documents.Locator("[data-filter-entry]:visible").InnerTextAsync());
        var inspectionLink = await documents.GetByRole(AriaRole.Link, new() { Name = "Chi tiết", Exact = true }).GetAttributeAsync("href");
        Assert.Contains("kind=Inspection", inspectionLink);
        Assert.Equal(200, (await context.APIRequest.GetAsync(fixture.BaseUrl + inspectionLink)).Status);

        await page.GetByRole(AriaRole.Tab, new() { Name = "Lịch sử" }).ClickAsync();
        var history = page.Locator("#history");
        await history.Locator("[data-filter-key=action]").SelectOptionAsync("Reject");
        await history.Locator("[data-filter-key=actor]").SelectOptionAsync("Trần Bình");
        await history.Locator("[data-filter-query]").FillAsync("THIẾU");
        await history.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        Assert.Equal(1, await history.Locator("[data-filter-entry]:visible").CountAsync());
        Assert.Contains("Trần Bình", await history.Locator("[data-filter-entry]:visible").InnerTextAsync());
        Assert.Contains("Từ chối", await history.Locator("[data-filter-entry]:visible").InnerTextAsync());
        foreach (var term in new[] { "TỪ CHỐI", "Reject" })
        {
            await history.Locator("[data-filter-query]").FillAsync(term);
            await history.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
            Assert.Equal(1, await history.Locator("[data-filter-entry]:visible").CountAsync());
        }
        await Task12CostUiTests.AssertMobileSearch(page, "#history .quality-search-controls");
        await page.GetByRole(AriaRole.Tab, new() { Name = "Phạm vi" }).ClickAsync();
        Assert.Equal(1, await scope.Locator("[data-filter-entry]:visible").CountAsync());
        Assert.Equal("yes", await scope.Locator("[data-filter-key=wbs]").InputValueAsync());
        Assert.Equal(123, await page.EvaluateAsync<int>("() => window.filterTestMarker"));
        await scope.GetByRole(AriaRole.Button, new() { Name = "Xóa lọc" }).ClickAsync();
        Assert.Equal(2, await scope.Locator("[data-filter-entry]:visible").CountAsync());
        Assert.False(await scope.Locator("[data-filter-reset]").IsVisibleAsync());
        await scope.Locator("[data-filter-key=wbs]").SelectOptionAsync("no");
        await scope.Locator("[data-filter-key=quantity]").SelectOptionAsync("no");
        await scope.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        Assert.Contains("Hồ sơ phụ", await scope.Locator("[data-filter-entry]:visible").InnerTextAsync());
        Assert.True(await page.Locator("[data-table-filter]").EvaluateAllAsync<bool>(@"forms =>
            forms.every(form => [...form.querySelectorAll('button')].every(button =>
                button.classList.contains('text-white') && button.classList.contains('w-auto') &&
                ![...button.classList].some(c => c.startsWith('btn-outline-')) &&
                getComputedStyle(button).color === 'rgb(255, 255, 255)' &&
                getComputedStyle(button).backgroundColor !== 'rgba(0, 0, 0, 0)'))"));

        await using var materialsContext = await fixture.Browser.NewContextAsync();
        var materials = await fixture.LoginAsync(materialsContext, RoleNames.MaterialsStaff);
        await materials.GotoAsync($"{fixture.BaseUrl}/Handover/Details/{id}#checklist");
        Assert.Equal(1, await materials.Locator("#checklist [data-filter-entry]").CountAsync());
        Assert.Equal(0, await materials.Locator("#checklist [data-filter-key=domain] option[value=Site]").CountAsync());
        Assert.Equal(1, await materials.Locator("#checklist [data-filter-key=domain] option[value=Materials]").CountAsync());
        Assert.Equal(0, await materials.Locator("#documents [data-filter-entry], #history [data-filter-entry]").CountAsync());

        await using var workerContext = await fixture.Browser.NewContextAsync();
        var workerPage = await fixture.LoginAsync(workerContext, RoleNames.Worker);
        await workerPage.GotoAsync($"{fixture.BaseUrl}/Handover/Details/{id}#scope");
        Assert.DoesNotContain("Hồ sơ phụ", await workerPage.Locator("#scope").InnerTextAsync());
        Assert.DoesNotContain("Ghi chú riêng tư", await workerPage.Locator("#scope").InnerTextAsync());
        Assert.DoesNotContain("Ghi chú chung thử", await workerPage.Locator("#general").InnerTextAsync());
        Assert.Contains("Ghi chú móng", await workerPage.Locator("#scope").InnerTextAsync());
        Assert.Equal(1, await workerPage.Locator("#documents [data-filter-kind=inspection]").CountAsync());
        Assert.Equal(0, await workerPage.Locator("#documents [data-filter-kind=document], #history [data-filter-entry]").CountAsync());
        await using var clientContext = await fixture.Browser.NewContextAsync();
        await fixture.LoginAsync(clientContext, RoleNames.ClientRepresentative);
        Assert.Equal(404, (await clientContext.APIRequest.GetAsync($"{fixture.BaseUrl}/Handover/Details/{id}")).Status);
    }

    [Fact]
    public async Task LockedHandoverDetailsRemainReadOnlyAndShowSupplementOnlyForAccepted()
    {
        int acceptedId;
        int legacyId;
        await using (var db = fixture.OpenDb())
        {
            var actor = await db.Users.SingleAsync(x => x.Email == fixture.Emails[RoleNames.ProjectManager]);
            var accepted = new ProjectHandover
            {
                ProjectId = fixture.ActiveId, HandoverCode = "BG-" + Guid.NewGuid().ToString("N"),
                Title = "Phiếu đã nghiệm thu", HandedOverById = actor.Id, ReceivedByName = "Người nhận",
                HandoverType = HandoverType.InternalHandover, Status = HandoverStatus.Accepted, IsConfirmed = true
            };
            var legacy = new ProjectHandover
            {
                ProjectId = fixture.ActiveId, Title = "Phiếu cũ", HandedOverById = actor.Id,
                ReceivedByName = "Người nhận", IsConfirmed = true
            };
            db.ProjectHandovers.AddRange(accepted, legacy);
            await db.SaveChangesAsync();
            acceptedId = accepted.Id;
            legacyId = legacy.Id;
        }
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, RoleNames.ProjectManager);
        foreach (var (id, supplement) in new[] { (acceptedId, true), (legacyId, false) })
        {
            await page.GotoAsync($"{fixture.BaseUrl}/Handover/Details/{id}");
            Assert.Contains("Phiếu đã khóa chỉ đọc", await page.Locator("main").InnerTextAsync());
            Assert.Equal(supplement ? 1 : 0, await page.GetByRole(AriaRole.Link, new() { Name = "Lập biên bản bổ sung" }).CountAsync());
            Assert.Equal(0, await page.Locator("form[data-handover-form]").CountAsync());
            if (!supplement) Assert.Contains("Phiếu legacy không hỗ trợ", await page.Locator("main").InnerTextAsync());
            await page.SetViewportSizeAsync(320, 900);
            Assert.True(await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth <= document.documentElement.clientWidth"));
        }
    }

    [Fact]
    public async Task CompletionShowsArchiveOnlyForQualifyingHandovers()
    {
        var marker = $"ARCHIVE-{Guid.NewGuid():N}";
        int projectId;
        string projectCode;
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
            projectId = project.Id;
            projectCode = project.ProjectCode;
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
        var navigation = page.Locator(".module-tabs").Filter(new() { Has = page.GetByRole(AriaRole.Link, new() { Name = "Phiếu bàn giao", Exact = true }) });
        Assert.Equal(3, await navigation.Locator("a").CountAsync());
        Assert.Equal("page", await navigation.GetByRole(AriaRole.Link, new() { Name = "Hoàn thành & Lưu trữ" }).GetAttributeAsync("aria-current"));
        Assert.Equal(3, await page.Locator("#completion-tabs [role=tab]").CountAsync());
        Assert.True(await page.Locator("#completion-handovers").IsVisibleAsync());
        Assert.False(await page.Locator("#completion-costs").IsVisibleAsync());
        foreach (var (tab, hash) in new[] { ("Chi phí gần đây", "completion-costs"), ("Công việc còn mở", "completion-tasks"), ("Bàn giao", "completion-handovers") })
        {
            await page.GetByRole(AriaRole.Tab, new() { Name = tab }).ClickAsync();
            Assert.EndsWith("#" + hash, page.Url);
            await page.ReloadAsync();
            Assert.True(await page.Locator("#" + hash).IsVisibleAsync());
            Assert.Equal(1, await page.Locator("#" + hash + " .cost-pagination").CountAsync());
            if (hash != "completion-handovers")
            {
                var panel = page.Locator("#" + hash);
                var before = page.Url;
                await panel.Locator("select").SelectOptionAsync(fixture.ActiveId.ToString());
                Assert.Equal(before, page.Url);
                await panel.Locator(".quality-search-controls input").FillAsync(marker);
                await panel.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
                Assert.EndsWith("#" + hash, page.Url);
                await Task12CostUiTests.AssertMobileSearch(page, "#" + hash + " .quality-search-controls");
                await panel.GetByRole(AriaRole.Link, new() { Name = "Xóa lọc" }).ClickAsync();
                Assert.EndsWith("#" + hash, page.Url);
            }
        }
        foreach (var (suffix, expected) in new[] { ("-internal", 0), ("-partial", 0), ("-client", 1), ("-legacy", 1) })
        {
            var row = page.Locator("tr").Filter(new() { HasText = marker + suffix });
            Assert.Equal(1, await row.CountAsync());
            Assert.Equal(expected, await row.GetByRole(AriaRole.Button, new() { Name = "Chốt hoàn thành & Lưu trữ" }).CountAsync());
            Assert.Contains(marker, await row.Locator("td").First.InnerTextAsync());
            Assert.Equal(1, await row.GetByRole(AriaRole.Link, new() { Name = "Chi tiết" }).CountAsync());
        }
        var originalUrl = page.Url;
        var filter = page.Locator("select[name=handoverProjectId]");
        await filter.SelectOptionAsync(fixture.ActiveId.ToString());
        Assert.Equal(originalUrl, page.Url);
        var handoverSearch = page.Locator("#completion-handovers .quality-search-controls");
        await handoverSearch.Locator("input").FillAsync(marker);
        await handoverSearch.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("handoverProjectId=", StringComparison.Ordinal));
        Assert.Contains("Không tìm thấy", await page.Locator("#completion-handovers tbody").InnerTextAsync());
        await Task12CostUiTests.AssertMobileSearch(page, ".quality-search-bar:has(select[name=handoverProjectId]) .quality-search-controls");
        await handoverSearch.GetByRole(AriaRole.Link, new() { Name = "Xóa lọc" }).ClickAsync();
        Assert.DoesNotContain("handoverProjectId=", page.Url);
        await using (var adminContext = await fixture.Browser.NewContextAsync())
        {
            var admin = await fixture.LoginAsync(adminContext, RoleNames.Admin);
            await admin.GotoAsync($"{fixture.BaseUrl}/Completion");
            await admin.Locator("#completion-handovers tr").Filter(new() { HasText = marker + "-client" })
                .GetByRole(AriaRole.Button, new() { Name = "Chốt hoàn thành & Lưu trữ" }).ClickAsync();
            var reason = admin.Locator(".modal.show textarea[name=reason]");
            Assert.NotNull(await reason.GetAttributeAsync("required"));
            await admin.Locator(".modal.show").GetByRole(AriaRole.Button, new() { Name = "Xác nhận lưu trữ" }).ClickAsync();
            Assert.True(await reason.EvaluateAsync<bool>("el => !el.validity.valid"));
        }
        var clientRow = page.Locator("#completion-handovers tr").Filter(new() { HasText = marker + "-client" });
        await clientRow.GetByRole(AriaRole.Button, new() { Name = "Chốt hoàn thành & Lưu trữ" }).ClickAsync();
        var modal = page.Locator(".modal.show");
        Assert.Contains(projectCode, await modal.InnerTextAsync());
        Assert.Contains(marker, await modal.InnerTextAsync());
        Assert.Contains("Chỉ đọc", await modal.InnerTextAsync());
        Assert.True(await modal.Locator(".modal-footer").EvaluateAsync<bool>(@"footer => {
            const buttons = [...footer.querySelectorAll('button')], rects = buttons.map(x => x.getBoundingClientRect());
            return buttons.length === 2 && Math.abs(rects[0].top - rects[1].top) < 2 &&
                buttons.every(x => x.classList.contains('text-white') && x.classList.contains('w-auto') &&
                    ![...x.classList].some(c => c.startsWith('btn-outline-')) &&
                    getComputedStyle(x).color === 'rgb(255, 255, 255)' &&
                    getComputedStyle(x).backgroundColor !== 'rgba(0, 0, 0, 0)');
        }"));
        await modal.Locator("textarea[name=reason]").FillAsync("Chưa lưu");
        await modal.GetByRole(AriaRole.Button, new() { Name = "Hủy" }).ClickAsync();
        await clientRow.GetByRole(AriaRole.Button, new() { Name = "Chốt hoàn thành & Lưu trữ" }).ClickAsync();
        Assert.Equal("", await page.Locator(".modal.show textarea[name=reason]").InputValueAsync());
        await page.Locator(".modal.show").GetByRole(AriaRole.Button, new() { Name = "Xác nhận lưu trữ" }).ClickAsync();
        var notice = await page.Locator(".alert-success").InnerTextAsync();
        Assert.Contains(projectCode, notice);
        Assert.Contains(marker, notice);
        Assert.Contains("Chỉ đọc", notice);
        Assert.Contains("nhật ký kiểm toán", notice);
        await using var verify = fixture.OpenDb();
        Assert.True((await verify.Projects.SingleAsync(x => x.Id == projectId)).IsArchived);
        Assert.Equal(1, await verify.Set<Task12AuditLog>().CountAsync(x => x.ProjectId == projectId && x.Action == "ProjectArchived"));
    }

    [Fact]
    public async Task HandoverCodesAndCancellationRemainConsistentAcrossPages()
    {
        var marker = "H-CODE-" + Guid.NewGuid().ToString("N")[..12];
        var rawCode = "BG-" + fixture.ActiveId + "-" + Guid.NewGuid().ToString("N");
        int id;
        int legacyId;
        await using (var db = fixture.OpenDb())
        {
            var user = await db.Users.SingleAsync(x => x.Email == fixture.Emails[RoleNames.ProjectManager]);
            var current = new ProjectHandover
            {
                ProjectId = fixture.ActiveId, HandoverCode = rawCode, Title = marker,
                HandedOverById = user.Id, ReceivedByName = "Receiver", HandoverDate = DateTime.UtcNow,
                HandoverType = HandoverType.InternalHandover, Status = HandoverStatus.Draft
            };
            var legacy = new ProjectHandover
            {
                ProjectId = fixture.ActiveId, Title = marker, HandedOverById = user.Id,
                ReceivedByName = "Receiver", HandoverDate = DateTime.UtcNow, Status = null
            };
            db.ProjectHandovers.AddRange(current, legacy);
            await db.SaveChangesAsync();
            id = current.Id;
            legacyId = legacy.Id;
        }

        var code = $"BG-{id:D6}";
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, RoleNames.Admin);
        await page.GotoAsync($"{fixture.BaseUrl}/Handover?keyword={marker}");
        Assert.Contains(code, await page.Locator("table tbody").InnerTextAsync());
        Assert.Contains($"BG-{legacyId:D6}", await page.Locator("table tbody").InnerTextAsync());
        foreach (var keyword in new[] { rawCode, code })
        {
            await page.GotoAsync($"{fixture.BaseUrl}/Handover?keyword={keyword}");
            Assert.Contains(code, await page.Locator("table tbody").InnerTextAsync());
            await page.GotoAsync($"{fixture.BaseUrl}/HandoverReport?keyword={keyword}");
            Assert.Contains(code, await page.Locator("#report-list-data tbody").InnerTextAsync());
            await page.GotoAsync($"{fixture.BaseUrl}/Completion?handoverKeyword={keyword}#completion-handovers");
            Assert.Contains(code, await page.Locator("#completion-handovers tbody").InnerTextAsync());
        }
        var returnUrl = "/Handover?keyword=" + marker;
        await page.GotoAsync($"{fixture.BaseUrl}/Handover/Details/{id}?returnUrl={Uri.EscapeDataString(returnUrl)}#documents");
        Assert.Contains(code, await page.Locator("h1").InnerTextAsync());
        var linkForm = page.Locator("form[action*='/Handover/LinkDocument/']");
        await linkForm.Locator("#documentReason").FillAsync("Lý do chưa lưu");
        await linkForm.GetByRole(AriaRole.Button, new() { Name = "Hủy" }).ClickAsync();
        Assert.Equal("", await linkForm.Locator("#documentReason").InputValueAsync());
        await page.EvaluateAsync("window.handoverEditSentinel = 1");
        await page.GetByRole(AriaRole.Link, new() { Name = "Sửa", Exact = true }).ScrollIntoViewIfNeededAsync();
        var detailUrl = page.Url;
        var detailTop = await page.Locator("h1").EvaluateAsync<double>("el => el.getBoundingClientRect().top");
        await page.GetByRole(AriaRole.Link, new() { Name = "Sửa", Exact = true }).ClickAsync();
        var editor = page.Locator("#handover-edit-modal");
        await editor.Locator("#Title").FillAsync("Không lưu");
        await editor.Locator("#add-handover-row").ClickAsync();
        Assert.Equal(2, await editor.Locator(".handover-row").CountAsync());
        await editor.GetByRole(AriaRole.Button, new() { Name = "Hủy", Exact = true }).ClickAsync();
        await editor.WaitForAsync(new() { State = WaitForSelectorState.Hidden });
        await page.Locator(".modal-backdrop").WaitForAsync(new() { State = WaitForSelectorState.Detached });
        await page.WaitForFunctionAsync("() => document.activeElement === document.querySelector('[data-handover-edit]')");
        Assert.True(await page.Locator("[data-handover-edit]").EvaluateAsync<bool>("el => getComputedStyle(el).boxShadow === 'none'"));
        Assert.Equal(detailUrl, page.Url);
        Assert.Equal(1, await page.EvaluateAsync<int>("window.handoverEditSentinel"));
        Assert.InRange(Math.Abs(detailTop - await page.Locator("h1").EvaluateAsync<double>("el => el.getBoundingClientRect().top")), 0, 1);
        Assert.Equal(0, await page.Locator(".modal-backdrop, body.modal-open").CountAsync());
        Assert.EndsWith("#documents", page.Url);
        Assert.Equal(returnUrl, await page.GetByRole(AriaRole.Link, new() { Name = "Quay lại" }).GetAttributeAsync("href"));
        await page.GetByRole(AriaRole.Link, new() { Name = "Sửa", Exact = true }).ClickAsync();
        Assert.Equal(marker, await editor.Locator("#Title").InputValueAsync());
        Assert.Equal(1, await editor.Locator(".handover-row").CountAsync());
        await page.Keyboard.PressAsync("Escape");
        await editor.WaitForAsync(new() { State = WaitForSelectorState.Hidden });
        await page.GotoAsync($"{fixture.BaseUrl}/Completion?handoverKeyword={marker}#completion-handovers");
        await page.Locator("#completion-handovers tbody tr").Filter(new() { HasText = code })
            .GetByRole(AriaRole.Link, new() { Name = "Chi tiết" }).ClickAsync();
        Assert.Equal(0, await page.Locator(".module-tabs").CountAsync());
        await page.GetByRole(AriaRole.Link, new() { Name = "Quay lại" }).ClickAsync();
        await page.WaitForFunctionAsync("() => document.readyState === 'complete' && document.getElementById('completion-tabs') && location.hash === '#completion-handovers'");
        Assert.Contains("handoverKeyword=" + marker, page.Url);
        Assert.EndsWith("#completion-handovers", page.Url);
        Assert.True(await page.Locator("#completion-handovers").IsVisibleAsync());
        var completionState = await page.EvaluateAsync<string>(@"() => JSON.stringify({
            scrollY: window.scrollY,
            active: document.activeElement?.tagName + '#' + document.activeElement?.id,
            highlighted: document.querySelectorAll('#completion-handovers .table-active, #completion-handovers .border-primary, #completion-handovers .border-info').length
        })");
        Assert.True(await page.EvaluateAsync<bool>("() => window.scrollY < 2"), completionState);
        Assert.True(await page.EvaluateAsync<bool>("() => !document.querySelector('#completion-handovers').contains(document.activeElement)"), completionState);
        Assert.True(await page.EvaluateAsync<bool>("() => !document.querySelector('#completion-handovers .table-active, #completion-handovers .border-primary, #completion-handovers .border-info')"), completionState);
        await page.GotoAsync($"{fixture.BaseUrl}/Handover/Edit/{id}?returnUrl=https%3A%2F%2Fexample.com");
        Assert.Equal($"/Handover/Details/{id}", await page.GetByRole(AriaRole.Link, new() { Name = "Hủy" }).GetAttributeAsync("href"));
        foreach (var label in new[] { "Lập bàn giao", "Phát hành checklist chuẩn" })
        {
            await page.GotoAsync(fixture.BaseUrl + returnUrl);
            await page.GetByRole(AriaRole.Link, new() { Name = label, Exact = true }).ClickAsync();
            Assert.Equal(returnUrl, await page.GetByRole(AriaRole.Link, new() { Name = "Hủy", Exact = true }).GetAttributeAsync("href"));
        }
        foreach (var path in new[] { "/Handover/Create", "/Handover/Template" })
        {
            await page.GotoAsync(fixture.BaseUrl + path);
            Assert.Equal("/Handover", await page.GetByRole(AriaRole.Link, new() { Name = "Hủy", Exact = true }).GetAttributeAsync("href"));
        }
        await using var verify = fixture.OpenDb();
        var saved = await verify.ProjectHandovers.SingleAsync(x => x.Id == id);
        Assert.Equal(rawCode, saved.HandoverCode);
        Assert.Equal(marker, saved.Title);
    }

    [Fact]
    public async Task HandoverNavigationMatchesQualityTabsOnEveryList()
    {
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, RoleNames.ProjectManager);
        await page.GotoAsync(fixture.BaseUrl + "/Quality");
        const string style = @"el => { const s = getComputedStyle(el); return JSON.stringify(
            [s.backgroundColor, s.color, s.borderColor, s.borderRadius, s.padding, s.fontSize]); }";
        var active = await page.Locator(".module-tabs .btn-primary").First.EvaluateAsync<string>(style);
        var inactive = await page.Locator(".module-tabs .btn-outline-primary").First.EvaluateAsync<string>(style);
        foreach (var (path, label) in new[] {
            ("/Handover", "Phiếu bàn giao"), ("/HandoverReport", "Báo cáo bàn giao"),
            ("/Completion", "Hoàn thành & Lưu trữ") })
        {
            await page.GotoAsync(fixture.BaseUrl + path);
            var nav = page.Locator(".module-tabs");
            Assert.Equal(3, await nav.Locator("a").CountAsync());
            Assert.Equal(active, await nav.GetByRole(AriaRole.Link, new() { Name = label, Exact = true }).EvaluateAsync<string>(style));
            Assert.Equal(inactive, await nav.Locator(".btn-outline-primary").First.EvaluateAsync<string>(style));
            Assert.Equal("page", await nav.GetByRole(AriaRole.Link, new() { Name = label, Exact = true }).GetAttributeAsync("aria-current"));
            await page.SetViewportSizeAsync(320, 900);
            Assert.True(await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth <= document.documentElement.clientWidth"));
            await page.SetViewportSizeAsync(1280, 720);
        }
    }
}
