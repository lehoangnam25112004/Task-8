using ConstructionProjectManagement.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using Task = System.Threading.Tasks.Task;

namespace WbsUi.Tests;

public sealed class NavigationUiTests(WbsUiFixture fixture) : IClassFixture<WbsUiFixture>
{
    [Fact]
    public async Task DocumentCreate_FilePickersPreserveDynamicRowsValidationAndUploads()
    {
        int categoryId;
        await using (var db = fixture.OpenDb())
        {
            var category = await db.DocumentCategories.SingleOrDefaultAsync(item => item.Code == "Other");
            if (category is null)
            {
                category = new DocumentCategory { Code = "Other", Name = "Khác" };
                db.DocumentCategories.Add(category);
                await db.SaveChangesAsync();
            }
            categoryId = category.Id;
        }

        var marker = "DOC-CREATE-" + Guid.NewGuid().ToString("N")[..8];
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, RoleNames.ProjectManager);
        await page.GotoAsync($"{fixture.BaseUrl}/Documents/Create");
        var header = page.GetByRole(AriaRole.Heading, new() { Name = "Tạo tài liệu", Exact = true }).Locator("..");
        Assert.Equal(0, await header.Locator("a, button").CountAsync());
        Assert.Equal(0, await page.Locator("main").GetByRole(AriaRole.Link, new() { Name = "Hợp đồng", Exact = true }).CountAsync());
        Assert.Equal(0, await page.Locator("main").GetByRole(AriaRole.Link, new() { Name = "Tài liệu", Exact = true }).CountAsync());
        Assert.Equal(0, await page.Locator("main [class*='btn-outline-']").CountAsync());
        Assert.True(await page.Locator("form[action$='/Documents/Create'] input[name='__RequestVerificationToken']").CountAsync() > 0);
        await page.Locator("#projectId").SelectOptionAsync(fixture.ActiveId.ToString());
        var rows = page.Locator("#fileRows .document-file-row");
        var first = rows.Nth(0);
        await Assertions.Expect(first.Locator("[data-file-picker]")).ToBeVisibleAsync();
        Assert.Equal("Chưa chọn tệp", await first.Locator("[data-file-status]").InnerTextAsync());
        Assert.Equal("Files[0].File", await first.Locator("input[type=file]").GetAttributeAsync("name"));
        await first.Locator("input[name$='.Title']").FillAsync(marker + "-1");
        await first.Locator("select[name$='.CategoryId']").SelectOptionAsync(categoryId.ToString());
        var submit = page.GetByRole(AriaRole.Button, new() { Name = "Tạo tài liệu", Exact = true });
        await submit.ClickAsync();
        await Assertions.Expect(first.Locator("[data-valmsg-for='Files[0].File']")).ToContainTextAsync("Vui lòng chọn tệp");
        Assert.Equal($"{fixture.BaseUrl}/Documents/Create", page.Url);
        Assert.True(await first.Locator("[data-file-button]").EvaluateAsync<bool>("el => document.activeElement === el"));
        var chooser = await page.RunAndWaitForFileChooserAsync(() => first.Locator("[data-file-button]").ClickAsync());
        var longName = new string('a', 150) + ".pdf";
        await chooser.SetFilesAsync(new FilePayload
        {
            Name = longName, MimeType = "application/pdf",
            Buffer = System.Text.Encoding.UTF8.GetBytes("%PDF-1.4\nFirst")
        });
        Assert.Equal(longName, await first.Locator("[data-file-status]").InnerTextAsync());
        Assert.Equal(longName, await first.Locator("[data-file-status]").GetAttributeAsync("title"));
        await Assertions.Expect(first.Locator("[data-valmsg-for='Files[0].File']")).ToBeEmptyAsync();
        foreach (var width in new[] { 375, 768, 1366 })
        {
            await page.SetViewportSizeAsync(width, 900);
            Assert.True(await first.Locator("[data-file-picker]").EvaluateAsync<bool>(@"picker => {
                const button = picker.querySelector('button').getBoundingClientRect();
                const box = picker.querySelector('.form-control').getBoundingClientRect();
                const text = picker.querySelector('[data-file-status]');
                const title = picker.closest('.document-file-row').querySelector('input[type=text]').getBoundingClientRect();
                return Math.abs(button.top - box.top) < 1 && button.right <= box.left &&
                    Math.abs(box.height - title.height) < 1 &&
                    box.right <= innerWidth && text.scrollWidth > text.clientWidth &&
                    getComputedStyle(text).textOverflow === 'ellipsis';
            }"));
        }
        await page.Locator("#addFileRow").ClickAsync();
        var second = rows.Nth(1);
        Assert.Equal("Files[1].File", await second.Locator("input[type=file]").GetAttributeAsync("name"));
        Assert.Equal("Chưa chọn tệp", await second.Locator("[data-file-status]").InnerTextAsync());
        await second.Locator("input[name$='.Title']").FillAsync(marker + "-2");
        await second.Locator("select[name$='.CategoryId']").SelectOptionAsync(categoryId.ToString());
        await submit.ClickAsync();
        await Assertions.Expect(second.Locator("[data-valmsg-for='Files[1].File']")).ToContainTextAsync("Vui lòng");
        Assert.Equal($"{fixture.BaseUrl}/Documents/Create", page.Url);
        Assert.True(await second.Locator("[data-file-button]").EvaluateAsync<bool>("el => document.activeElement === el"));
        await second.Locator("input[type=file]").SetInputFilesAsync(new FilePayload
        {
            Name = "second.pdf", MimeType = "application/pdf",
            Buffer = System.Text.Encoding.UTF8.GetBytes("%PDF-1.4\nSecond")
        });
        Assert.Equal("second.pdf", await second.Locator("[data-file-status]").InnerTextAsync());
        await Assertions.Expect(second.Locator("[data-valmsg-for='Files[1].File']")).ToBeEmptyAsync();
        await page.Locator("#addFileRow").ClickAsync();
        await rows.Nth(2).GetByRole(AriaRole.Button, new() { Name = "Bỏ tệp" }).ClickAsync();
        Assert.Equal(2, await rows.CountAsync());
        Assert.Equal(longName, await first.Locator("[data-file-status]").InnerTextAsync());
        await submit.ClickAsync();
        await page.WaitForURLAsync("**/Documents/Details/*");
        await using var verify = fixture.OpenDb();
        var documents = await verify.ProjectDocuments.Where(item => item.Title.StartsWith(marker))
            .OrderBy(item => item.Title).ToListAsync();
        Assert.Equal(2, documents.Count);
        Assert.Equal(longName, documents[0].FileName);
        Assert.Equal("second.pdf", documents[1].FileName);
    }

    [Fact]
    public async Task DocumentEdit_TabsPreserveFormsUploadAndLockRelease()
    {
        int documentId;
        var marker = "DOC-EDIT-" + Guid.NewGuid().ToString("N")[..8];
        await using (var db = fixture.OpenDb())
        {
            var user = await db.Users.SingleAsync(item => item.Email == fixture.Emails[RoleNames.ProjectManager]);
            var category = await db.DocumentCategories.SingleOrDefaultAsync(item => item.Code == "Other")
                ?? new DocumentCategory { Code = "Other", Name = "Khác" };
            var document = new ProjectDocument
            {
                ProjectId = fixture.ActiveId, DocumentCode = marker, Title = marker, Category = "Other",
                CategoryEntity = category, FileName = "original.pdf", StoredFileName = "original.pdf",
                ContentType = "application/pdf", UploadedById = user.Id, CreatedByUserId = user.Id,
                Versions = [new DocumentVersion
                {
                    VersionNumber = 1, IsCurrent = true, OriginalFileName = "original.pdf",
                    StoredFileName = "original.pdf", RelativeStoragePath = "Documents/original.pdf",
                    ContentType = "application/pdf", FileExtension = ".pdf",
                    UploadedById = user.Id, CreatedByUserId = user.Id
                }]
            };
            db.ProjectDocuments.Add(document);
            await db.SaveChangesAsync();
            documentId = document.Id;
        }

        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, RoleNames.ProjectManager);
        var editUrl = $"{fixture.BaseUrl}/Documents/Edit/{documentId}";
        await page.GotoAsync(editUrl);
        Assert.Equal(0, await page.Locator("main").GetByRole(AriaRole.Link, new() { Name = "Hợp đồng", Exact = true }).CountAsync());
        Assert.Equal(0, await page.Locator("main").GetByRole(AriaRole.Link, new() { Name = "Tài liệu", Exact = true }).CountAsync());
        Assert.Equal($"/Documents/Details/{documentId}", await page.GetByRole(AriaRole.Link, new() { Name = "Quay lại", Exact = true }).GetAttributeAsync("href"));
        Assert.Contains("Khóa chỉnh sửa của bạn có hiệu lực đến", await page.Locator("main").InnerTextAsync());
        foreach (var form in new[] { "#document-metadata-form", "#document-version-form", "form[action$='/Documents/ReleaseLock']" })
            Assert.True(await page.Locator(form + " input[name='__RequestVerificationToken']").CountAsync() > 0);
        Assert.Equal(0, await page.Locator("main [class*='btn-outline-']").CountAsync());
        var header = page.GetByRole(AriaRole.Heading, new() { Name = "Cập nhật tài liệu", Exact = true }).Locator("..");
        Assert.Equal(1, await header.Locator("a, button").CountAsync());
        Assert.Equal("Quay lại", await header.Locator("a, button").InnerTextAsync());
        var save = page.Locator("#document-metadata-form").GetByRole(AriaRole.Button, new() { Name = "Lưu", Exact = true });
        Assert.True(await save.IsVisibleAsync());
        Assert.True(await page.Locator("#document-metadata-form").GetByRole(AriaRole.Link, new() { Name = "Hủy", Exact = true }).IsVisibleAsync());
        await page.Locator("#Title").FillAsync(marker + " đã sửa");
        await page.GetByRole(AriaRole.Tab, new() { Name = "Tạo phiên bản mới" }).ClickAsync();
        Assert.EndsWith("#document-version", page.Url);
        Assert.Equal(1, await header.Locator("a, button").CountAsync());
        Assert.True(await page.Locator("#document-version").GetByRole(AriaRole.Button, new() { Name = "Tải phiên bản", Exact = true }).IsVisibleAsync());
        Assert.True(await page.Locator("#document-version").GetByRole(AriaRole.Button, new() { Name = "Hủy sửa và nhả khóa", Exact = true }).IsVisibleAsync());
        await page.GetByRole(AriaRole.Tab, new() { Name = "Thông tin tài liệu" }).ClickAsync();
        Assert.Equal(marker + " đã sửa", await page.Locator("#Title").InputValueAsync());
        await save.ClickAsync();
        await page.WaitForURLAsync($"**/Documents/Details/{documentId}");
        await using (var db = fixture.OpenDb())
        {
            Assert.Equal(marker + " đã sửa", (await db.ProjectDocuments.SingleAsync(item => item.Id == documentId)).Title);
            Assert.Equal(1, await db.DocumentVersions.CountAsync(item => item.DocumentId == documentId));
            Assert.True((await db.DocumentEditLocks.SingleAsync(item => item.DocumentId == documentId)).IsReleased);
        }

        await page.GotoAsync(editUrl);
        await page.GetByRole(AriaRole.Tab, new() { Name = "Tạo phiên bản mới" }).ClickAsync();
        await page.ReloadAsync();
        await Assertions.Expect(page.Locator("#document-version")).ToBeVisibleAsync();
        var upload = page.Locator("#document-version").GetByRole(AriaRole.Button, new() { Name = "Tải phiên bản", Exact = true });
        Assert.True(await upload.IsVisibleAsync());
        Assert.Equal("Chưa chọn tệp", await page.Locator("#document-file-status").InnerTextAsync());
        Assert.Null(await page.Locator("#document-file-status").GetAttributeAsync("title"));
        Assert.True(await page.Locator("#document-file-status").EvaluateAsync<bool>("el => el.classList.contains('text-muted')"));
        await upload.ClickAsync();
        Assert.True(await page.Locator("#document-file-error").IsVisibleAsync());
        Assert.Equal("document-file-button", await page.EvaluateAsync<string>("() => document.activeElement.id"));
        var longName = new string('a', 150) + ".pdf";
        var chooser = await page.RunAndWaitForFileChooserAsync(() => page.Locator("#document-file-button").ClickAsync());
        await chooser.SetFilesAsync(new FilePayload
        {
            Name = longName, MimeType = "application/pdf",
            Buffer = System.Text.Encoding.UTF8.GetBytes("%PDF-1.4\nTest document")
        });
        Assert.Equal(longName, await page.Locator("#document-file-status").InnerTextAsync());
        Assert.Equal(longName, await page.Locator("#document-file-status").GetAttributeAsync("title"));
        foreach (var width in new[] { 375, 768, 1366 })
        {
            await page.SetViewportSizeAsync(width, 900);
            Assert.True(await page.Locator("#document-file-picker").EvaluateAsync<bool>(@"picker => {
                const button = picker.querySelector('button').getBoundingClientRect();
                const box = picker.querySelector('.form-control').getBoundingClientRect();
                const note = document.querySelector('#versionNote').getBoundingClientRect();
                const text = picker.querySelector('#document-file-status');
                return Math.abs(button.top - box.top) < 1 &&
                    button.right <= box.left && Math.abs(box.height - note.height) < 1 &&
                    box.right <= innerWidth && text.scrollWidth > text.clientWidth &&
                    getComputedStyle(text).textOverflow === 'ellipsis';
            }"));
        }
        await page.Locator("#file").SetInputFilesAsync(new FilePayload
        {
            Name = "ban-moi.pdf", MimeType = "application/pdf",
            Buffer = System.Text.Encoding.UTF8.GetBytes("%PDF-1.4\nTest document")
        });
        Assert.Equal("ban-moi.pdf", await page.Locator("#document-file-status").InnerTextAsync());
        Assert.False(await page.Locator("#document-file-error").IsVisibleAsync());
        await page.Locator("#versionNote").FillAsync("Bổ sung thông tin");
        await page.GetByRole(AriaRole.Tab, new() { Name = "Thông tin tài liệu" }).ClickAsync();
        await page.GetByRole(AriaRole.Tab, new() { Name = "Tạo phiên bản mới" }).ClickAsync();
        Assert.Equal("ban-moi.pdf", await page.Locator("#document-file-status").InnerTextAsync());
        Assert.Equal("Bổ sung thông tin", await page.Locator("#versionNote").InputValueAsync());
        await upload.ClickAsync();
        await page.WaitForURLAsync($"**/Documents/Details/{documentId}");
        await using (var db = fixture.OpenDb())
        {
            var version = await db.DocumentVersions.SingleAsync(item => item.DocumentId == documentId && item.VersionNumber == 2);
            Assert.Equal("ban-moi.pdf", version.OriginalFileName);
            Assert.Equal("Bổ sung thông tin", version.ChangeNote);
            Assert.True((await db.DocumentEditLocks.SingleAsync(item => item.DocumentId == documentId)).IsReleased);
        }

        await page.GotoAsync(editUrl + "#document-version");
        await Assertions.Expect(page.Locator("#document-version")).ToBeVisibleAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Hủy sửa và nhả khóa" }).ClickAsync();
        await page.WaitForURLAsync($"**/Documents/Details/{documentId}");
        await using (var db = fixture.OpenDb())
            Assert.True((await db.DocumentEditLocks.SingleAsync(item => item.DocumentId == documentId)).IsReleased);

        await using var workerContext = await fixture.Browser.NewContextAsync();
        await fixture.LoginAsync(workerContext, RoleNames.Worker);
        var denied = await workerContext.APIRequest.GetAsync(editUrl, new() { MaxRedirects = 0 });
        Assert.True(denied.Status is 302 or 403 or 404, $"Unexpected status: {denied.Status}");
        if (denied.Status == 302)
            Assert.Contains("AccessDenied", denied.Headers["location"], StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task WbsBackLink_PreservesListContextThroughEditsAndArchive()
    {
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, RoleNames.ProjectManager);
        const string list = "/Wbs?search=UI-ACTIVE&status=InProgress&mode=editable&page=1";
        async Task OpenDetail()
        {
            await page.GotoAsync(fixture.BaseUrl + list);
            await page.Locator("section.card").Filter(new() { HasText = "UI-ACTIVE" })
                .GetByRole(AriaRole.Link, new() { Name = "Chi tiết" }).ClickAsync();
        }
        async Task CheckBack()
        {
            var back = page.GetByRole(AriaRole.Link, new() { Name = "Quay lại", Exact = true });
            Assert.Equal(list, await back.GetAttributeAsync("href"));
            var response = await page.RunAndWaitForResponseAsync(() => back.ClickAsync(),
                item => item.Request.Method == "GET" && item.Url.Contains("/Wbs?search=", StringComparison.Ordinal));
            Assert.Equal(200, response.Status);
            Assert.Equal(fixture.BaseUrl + list, page.Url);
        }

        await OpenDetail();
        await page.Locator("section.card").Filter(new() { HasText = "UI phase" })
            .Locator("header").GetByRole(AriaRole.Link, new() { Name = "Sửa", Exact = true }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Lưu thay đổi" }).ClickAsync();
        await CheckBack();

        await OpenDetail();
        var item = page.Locator("li.list-group-item").Filter(new() { HasText = "UI root" }).First;
        await item.GetByRole(AriaRole.Link, new() { Name = "Sửa", Exact = true }).First.ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Lưu thay đổi" }).ClickAsync();
        await CheckBack();

        await OpenDetail();
        item = page.Locator("li.list-group-item").Filter(new() { HasText = "UI root" }).First;
        await item.Locator("select[name=status]").First.SelectOptionAsync("InProgress");
        await item.GetByRole(AriaRole.Button, new() { Name = "Cập nhật", Exact = true }).First.ClickAsync();
        await CheckBack();

        await OpenDetail();
        item = page.Locator("li.list-group-item").Filter(new() { HasText = "UI root" }).First;
        await item.GetByRole(AriaRole.Button, new() { Name = "Lưu trữ", Exact = true }).First.ClickAsync();
        await CheckBack();

        await OpenDetail();
        await page.Locator("section.card").Filter(new() { HasText = "UI phase" })
            .GetByRole(AriaRole.Button, new() { Name = "Lưu trữ giai đoạn" }).ClickAsync();
        await CheckBack();

        await page.GotoAsync($"{fixture.BaseUrl}/Wbs?projectId={fixture.ActiveId}",
            new() { Referer = $"{fixture.BaseUrl}/Wbs?projectId={fixture.ActiveId}" });
        Assert.Equal("/Wbs", await page.GetByRole(AriaRole.Link, new() { Name = "Quay lại", Exact = true }).GetAttributeAsync("href"));
        var detailReturn = Uri.EscapeDataString($"/Wbs?projectId={fixture.ActiveId}");
        await page.GotoAsync($"{fixture.BaseUrl}/Wbs?projectId={fixture.ActiveId}&returnUrl={detailReturn}");
        Assert.Equal("/Wbs", await page.GetByRole(AriaRole.Link, new() { Name = "Quay lại", Exact = true }).GetAttributeAsync("href"));
    }

    [Fact]
    public async Task DocumentActions_UseSolidButtonsOnIndexAndStatistics()
    {
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, RoleNames.ProjectManager);
        await page.GotoAsync(fixture.BaseUrl + "/Documents");
        foreach (var (label, color) in new[] { ("Tạo tài liệu", "btn-success"), ("Thống kê", "btn-info"),
                     ("Xuất Excel", "btn-primary"), ("Xuất PDF", "btn-danger") })
        {
            var link = page.GetByRole(AriaRole.Link, new() { Name = label, Exact = true });
            Assert.Contains(color, await link.GetAttributeAsync("class"));
            Assert.DoesNotContain("btn-outline-", await link.GetAttributeAsync("class"));
        }
        await page.GetByRole(AriaRole.Link, new() { Name = "Thống kê", Exact = true }).ClickAsync();
        Assert.Contains("/Documents/Statistics", page.Url);
        var back = page.GetByRole(AriaRole.Link, new() { Name = "Quay lại", Exact = true });
        Assert.Equal("/Documents", await back.GetAttributeAsync("href"));
        Assert.Contains("btn-secondary", await back.GetAttributeAsync("class"));
        Assert.Equal(0, await page.GetByRole(AriaRole.Link, new() { Name = "← Quản lý tài liệu", Exact = true }).CountAsync());
        Assert.Contains("btn-primary", await page.GetByRole(AriaRole.Link, new() { Name = "Xuất Excel", Exact = true }).GetAttributeAsync("class"));
        Assert.Contains("btn-danger", await page.GetByRole(AriaRole.Link, new() { Name = "Xuất PDF", Exact = true }).GetAttributeAsync("class"));
        await page.Locator("#statistics-status input[type=search]").FillAsync("not-found");
        await page.Locator("#statistics-status input[type=search]").PressAsync("Enter");
        await Assertions.Expect(page.Locator("#statistics-status tbody")).ToContainTextAsync("Không tìm thấy dữ liệu phù hợp.");
        foreach (var width in new[] { 375, 1024, 1440 })
        {
            await page.SetViewportSizeAsync(width, 900);
            var headerButtons = await page.GetByRole(AriaRole.Link, new() { Name = "Quay lại", Exact = true })
                .EvaluateAsync<bool>(@"button => {
                    const buttons = [...button.parentElement.querySelectorAll('a')];
                    const boxes = buttons.map(item => item.getBoundingClientRect());
                    return buttons.length === 3 && buttons.every(item => item.classList.contains('text-white') &&
                        item.classList.contains('text-nowrap') && item.classList.contains('w-auto')) &&
                        boxes.every(box => Math.abs(box.top - boxes[0].top) <= 1);
                }");
            Assert.True(headerButtons);
            foreach (var id in new[] { "statistics-status", "statistics-category", "statistics-month", "statistics-project" })
            {
                await page.Locator($"[data-bs-target='#{id}']").ClickAsync();
                var card = page.Locator("#" + id);
                await Assertions.Expect(card).ToBeVisibleAsync();
                var input = await card.Locator("input[type=search]").BoundingBoxAsync();
                var button = await card.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).BoundingBoxAsync();
                Assert.NotNull(input);
                Assert.NotNull(button);
                Assert.InRange(Math.Abs(input.Y - button.Y), 0, 2);
                Assert.True(button.X + button.Width <= width);
                Assert.Equal("nowrap", await card.Locator("th").Last.EvaluateAsync<string>("el => getComputedStyle(el).whiteSpace"));
                Assert.True(await card.Locator("table").EvaluateAsync<bool>(@"table => {
                    const headers = [...table.querySelectorAll('th')];
                    const total = table.getBoundingClientRect().width;
                    return getComputedStyle(table).tableLayout === 'fixed' &&
                        headers.every((cell, index) => Math.abs(cell.getBoundingClientRect().width / total -
                            [0.5, 0.25, 0.25][index]) < 0.01) &&
                        headers.every((cell, index) => getComputedStyle(cell).textAlign === (index === 0 ? 'left' : 'right')) &&
                        getComputedStyle(headers[0]).overflowWrap === 'anywhere';
                }"));
            }
        }
        Assert.Equal(4, await page.Locator("#document-statistics-tabs [role=tab]").CountAsync());
        await page.ReloadAsync();
        await Assertions.Expect(page.Locator("#statistics-project")).ToBeVisibleAsync();
    }

    [Fact]
    public async Task DocumentListAndDetails_KeepActionsReadableWithinContent()
    {
        var marker = "DOC-LAYOUT-" + Guid.NewGuid().ToString("N")[..8];
        int documentId;
        await using (var db = fixture.OpenDb())
        {
            var user = await db.Users.SingleAsync(item => item.Email == fixture.Emails[RoleNames.ProjectManager]);
            var document = new ProjectDocument
            {
                ProjectId = fixture.ActiveId, DocumentCode = marker, Title = marker + new string('X', 150),
                Category = new string('Y', 90), FileName = marker + ".txt", StoredFileName = marker + ".txt",
                ContentType = "text/plain", UploadedById = user.Id, CreatedByUserId = user.Id
            };
            db.ProjectDocuments.Add(document);
            await db.SaveChangesAsync();
            documentId = document.Id;
        }
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, RoleNames.ProjectManager);
        foreach (var width in new[] { 1024, 1366 })
        {
            await page.SetViewportSizeAsync(width, 900);
            await page.GotoAsync($"{fixture.BaseUrl}/Documents?keyword={marker}");
            var row = page.Locator("tbody tr").Filter(new() { HasText = marker });
            var input = row.GetByPlaceholder("Nhập lý do lưu trữ");
            var button = row.GetByRole(AriaRole.Button, new() { Name = "Lưu trữ", Exact = true });
            var inputBox = await input.BoundingBoxAsync();
            var buttonBox = await button.BoundingBoxAsync();
            Assert.NotNull(inputBox);
            Assert.NotNull(buttonBox);
            Assert.True(buttonBox.Y >= inputBox.Y + inputBox.Height - 1);
            Assert.True(await page.Locator(".document-list-table").EvaluateAsync<bool>(
                "el => el.scrollWidth <= el.parentElement.clientWidth + 1"));
            Assert.True(buttonBox.X + buttonBox.Width <= width);
        }
        await page.GotoAsync($"{fixture.BaseUrl}/Documents/Details/{documentId}?returnUrl=%2FDocuments%3Fkeyword%3D{marker}");
        Assert.Equal("/Documents?keyword=" + marker,
            await page.GetByRole(AriaRole.Link, new() { Name = "Quay lại", Exact = true }).GetAttributeAsync("href"));
        Assert.Contains("btn-secondary", await page.GetByRole(AriaRole.Link, new() { Name = "Quay lại", Exact = true }).GetAttributeAsync("class"));
        Assert.Contains("btn-primary", await page.GetByRole(AriaRole.Link, new() { Name = "Tải xuống", Exact = true }).GetAttributeAsync("class"));
        Assert.Contains("btn-primary", await page.GetByRole(AriaRole.Link, new() { Name = "Sửa / phiên bản mới", Exact = true }).GetAttributeAsync("class"));
        Assert.Contains("btn-danger", await page.GetByRole(AriaRole.Button, new() { Name = "Lưu trữ", Exact = true }).GetAttributeAsync("class"));
        Assert.True(await page.Locator("#document-info").IsVisibleAsync());
        Assert.Equal(0, await page.Locator("main").GetByRole(AriaRole.Link, new() { Name = "Hợp đồng", Exact = true }).CountAsync());
        Assert.Equal(0, await page.Locator("main").GetByRole(AriaRole.Link, new() { Name = "Tài liệu", Exact = true }).CountAsync());
        var actions = page.Locator(".document-detail-actions");
        Assert.Equal(0, await actions.Locator("input:not([type=hidden])").CountAsync());
        Assert.Equal(0, await actions.Locator("[class*='btn-outline-'], .text-dark").CountAsync());
        Assert.True(await actions.Locator(".btn").EvaluateAllAsync<bool>(
            "buttons => buttons.every(button => button.classList.contains('text-white') && getComputedStyle(button).whiteSpace === 'nowrap')"));
        var modal = page.Locator("#document-archive-modal");
        Assert.False(await modal.IsVisibleAsync());
        await actions.GetByRole(AriaRole.Button, new() { Name = "Lưu trữ", Exact = true }).ClickAsync();
        await Assertions.Expect(modal).ToBeVisibleAsync();
        Assert.Equal("/Documents/Archive", await modal.Locator("form").GetAttributeAsync("action"));
        Assert.False(string.IsNullOrWhiteSpace(await modal.Locator("input[name=__RequestVerificationToken]").InputValueAsync()));
        Assert.Equal(documentId.ToString(), await modal.Locator("input[name=id]").InputValueAsync());
        Assert.Equal("500", await modal.Locator("input[name=reason]").GetAttributeAsync("maxlength"));
        Assert.NotNull(await modal.Locator("input[name=reason]").GetAttributeAsync("required"));
        Assert.Equal("return confirm('Lưu trữ tài liệu này?')", await modal.Locator("form").GetAttributeAsync("onsubmit"));
        foreach (var width in new[] { 1280, 1024, 768 })
        {
            await page.SetViewportSizeAsync(width, 900);
            var sizes = await modal.Locator(".modal-footer button").EvaluateAllAsync<double[][]>(
                "buttons => buttons.map(button => [button.getBoundingClientRect().width, button.getBoundingClientRect().height])");
            Assert.Equal(sizes[0][0], sizes[1][0], 1);
            Assert.Equal(sizes[0][1], sizes[1][1], 1);
            Assert.True(sizes[0][0] >= 120);
            Assert.True(await modal.Locator(".modal-footer button").EvaluateAllAsync<bool>(
                "buttons => buttons.every(button => button.scrollWidth <= button.clientWidth)"));
        }
        await modal.GetByRole(AriaRole.Button, new() { Name = "Hủy", Exact = true }).ClickAsync();
        await Assertions.Expect(modal).ToBeHiddenAsync();
    }

    [Fact]
    public async Task ContractDocument_DownloadButtonPreservesDownloadAndAuthorization()
    {
        var name = $"ui-contract-{Guid.NewGuid():N}.txt";
        var path = Path.Combine(fixture.StorageRoot, "App_Data", "Documents", name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write))
        await using (var writer = new StreamWriter(stream))
            await writer.WriteAsync("contract evidence");
        try
        {
            int contractId;
            int documentId;
            await using (var db = fixture.OpenDb())
            {
                var admin = await db.Users.SingleAsync(user => user.Email == fixture.Emails[RoleNames.Admin]);
                var contract = new Contract
                {
                    ContractNumber = "UI-DOC-" + Guid.NewGuid().ToString("N")[..8], Title = "Document test",
#pragma warning disable CS0618
                    ProjectId = fixture.ActiveId,
#pragma warning restore CS0618
                    ContractProjects = [new ContractProject { ProjectId = fixture.ActiveId }]
                };
                var document = new ProjectDocument
                {
                    Contract = contract, ProjectId = fixture.ActiveId, DocumentCode = "UI-" + Guid.NewGuid().ToString("N")[..8],
                    Title = name, FileName = name, StoredFileName = name, ContentType = "text/plain", Category = "Other",
                    UploadedById = admin.Id, CreatedByUserId = admin.Id,
                    Versions = [new DocumentVersion { OriginalFileName = name, StoredFileName = name,
                        RelativeStoragePath = "Documents/" + name, ContentType = "text/plain", FileExtension = ".txt",
                        UploadedById = admin.Id, CreatedByUserId = admin.Id, VersionNumber = 1, IsCurrent = true }]
                };
                db.ProjectDocuments.Add(document);
                await db.SaveChangesAsync();
                contractId = contract.Id;
                documentId = document.Id;
            }

            await using var context = await fixture.Browser.NewContextAsync();
            var page = await fixture.LoginAsync(context, RoleNames.Admin);
            await page.GotoAsync($"{fixture.BaseUrl}/Contracts/Details/{contractId}#documents");
            var download = page.GetByRole(AriaRole.Link, new() { Name = "Tải xuống", Exact = true });
            Assert.True(await download.IsVisibleAsync());
            Assert.Contains("btn-sm", await download.GetAttributeAsync("class"));
            Assert.Contains("btn-primary", await download.GetAttributeAsync("class"));
            var href = await download.GetAttributeAsync("href");
            Assert.Equal($"/Contracts/DownloadDocument/{documentId}", href);
            var response = await context.APIRequest.GetAsync(fixture.BaseUrl + href);
            Assert.Equal(200, response.Status);
            Assert.Equal("contract evidence", await response.TextAsync());
            Assert.Contains(name, response.Headers["content-disposition"]);

            await using var workerContext = await fixture.Browser.NewContextAsync();
            await fixture.LoginAsync(workerContext, RoleNames.Worker);
            Assert.Equal(404, (await workerContext.APIRequest.GetAsync(fixture.BaseUrl + href)).Status);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Theory]
    [InlineData(RoleNames.Admin, false)]
    [InlineData(RoleNames.ProjectManager, true)]
    public async Task ContractDetails_ModalsAndTabActionPreservePermissions(string role, bool canManage)
    {
        int contractId;
        await using (var db = fixture.OpenDb())
        {
            var manager = await db.Users.SingleAsync(user => user.Email == fixture.Emails[RoleNames.ProjectManager]);
            var contract = new Contract
            {
                ContractNumber = "UI-CONTRACT-LAYOUT-" + Guid.NewGuid().ToString("N")[..8],
                CreatedById = manager.Id,
#pragma warning disable CS0618
                ProjectId = fixture.ActiveId,
#pragma warning restore CS0618
                ContractProjects = [new ContractProject { ProjectId = fixture.ActiveId }]
            };
            db.Contracts.Add(contract);
            await db.SaveChangesAsync();
            contractId = contract.Id;
        }
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, role);
        var errors = new List<string>();
        page.PageError += (_, error) => errors.Add(error);
        Assert.Equal(200, (await page.GotoAsync($"{fixture.BaseUrl}/Contracts/Details/{contractId}"))!.Status);
        Assert.Equal(0, await page.Locator("main [class*='btn-outline-'], main .nav-pills").CountAsync());
        Assert.Equal(0, await page.Locator("main").GetByRole(AriaRole.Link, new() { Name = "Hợp đồng", Exact = true }).CountAsync());
        Assert.Equal(0, await page.Locator("main").GetByRole(AriaRole.Link, new() { Name = "Tài liệu", Exact = true }).CountAsync());
        var create = page.Locator("#contract-create-amendment");
        Assert.False(await create.IsVisibleAsync());
        var archive = page.GetByRole(AriaRole.Button, new() { Name = "Lưu trữ", Exact = true });
        Assert.Equal(canManage ? 1 : 0, await archive.CountAsync());
        await page.Locator("#contract-detail-tabs [data-bs-target='#amendments']").ClickAsync();
        if (canManage)
        {
            await Assertions.Expect(create).ToBeVisibleAsync();
            await create.ClickAsync();
            var modal = page.Locator("#contract-amendment-modal");
            await Assertions.Expect(modal).ToBeVisibleAsync();
            Assert.Equal("/Contracts/CreateAmendment", await modal.Locator("form").GetAttributeAsync("action"));
            Assert.False(string.IsNullOrWhiteSpace(await modal.Locator("input[name='__RequestVerificationToken']").InputValueAsync()));
            var buttons = modal.Locator(".modal-footer button");
            var sizes = await buttons.EvaluateAllAsync<double[]>("buttons => buttons.map(button => button.getBoundingClientRect().width)");
            Assert.Equal(sizes[0], sizes[1], 1);
            Assert.True(await buttons.EvaluateAllAsync<bool>("buttons => buttons.every(button => button.scrollWidth <= button.clientWidth)"));
            await modal.GetByRole(AriaRole.Button, new() { Name = "Hủy" }).ClickAsync();
            await Assertions.Expect(modal).ToBeHiddenAsync();
            await page.Locator("#contract-detail-tabs [data-bs-target='#documents']").ClickAsync();
            await Assertions.Expect(create).ToBeHiddenAsync();
            await archive.First.ClickAsync();
            var archiveModal = page.Locator("#contract-archive-modal");
            await Assertions.Expect(archiveModal).ToBeVisibleAsync();
            Assert.Equal("/Contracts/Archive", await archiveModal.Locator("form").GetAttributeAsync("action"));
            Assert.False(string.IsNullOrWhiteSpace(await archiveModal.Locator("input[name='__RequestVerificationToken']").InputValueAsync()));
            Assert.Equal("500", await archiveModal.Locator("[name=reason]").GetAttributeAsync("maxlength"));
            await archiveModal.GetByRole(AriaRole.Button, new() { Name = "Hủy" }).ClickAsync();
            await Assertions.Expect(archiveModal).ToBeHiddenAsync();
            await page.GotoAsync($"{fixture.BaseUrl}/Contracts/Details/{contractId}#amendments");
            await Assertions.Expect(create).ToBeVisibleAsync();
        }
        else
        {
            Assert.Equal(0, await create.CountAsync());
            Assert.Equal(0, await page.Locator("#contract-amendment-modal, #contract-archive-modal").CountAsync());
        }
        Assert.Empty(errors);
    }

    [Theory]
    [InlineData(RoleNames.Admin, true)]
    [InlineData(RoleNames.Worker, false)]
    public async Task ProjectDetails_MembersTabPreservesManagementPermission(string role, bool canManage)
    {
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, role);
        Assert.Equal(200, (await page.GotoAsync($"{fixture.BaseUrl}/Projects/Details/{fixture.ActiveId}"))!.Status);

        var members = page.Locator("#project-members");
        Assert.Equal(0, await page.Locator("#project-info").GetByText("Thành viên dự án").CountAsync());
        Assert.False(await members.IsVisibleAsync());
        Assert.Equal(0, await page.Locator("h1 + div").GetByRole(AriaRole.Link, new() { Name = "Thành viên", Exact = true }).CountAsync());

        await page.Locator("#project-members-button").ClickAsync();
        Assert.True(await members.IsVisibleAsync());
        Assert.True(await members.GetByText("Thành viên dự án").IsVisibleAsync());
        Assert.True(await members.Locator(".list-group-item").CountAsync() > 0);
        var manageLink = members.GetByRole(AriaRole.Link, new() { Name = "Quản lý thành viên", Exact = true });
        Assert.Equal(canManage ? 1 : 0, await manageLink.CountAsync());
        if (canManage)
            Assert.Equal($"/ProjectMembers?projectId={fixture.ActiveId}", await manageLink.GetAttributeAsync("href"));

        await page.Locator("#project-info-button").ClickAsync();
        Assert.True(await page.Locator("#project-info").IsVisibleAsync());
        Assert.False(await members.IsVisibleAsync());
    }

    [Fact]
    public async Task ProjectDetails_MemberFiltersSearchRolesAndResetWithoutRequests()
    {
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, RoleNames.Admin);
        await page.GotoAsync($"{fixture.BaseUrl}/Projects/Details/{fixture.ActiveId}");
        await page.Locator("#project-members-button").ClickAsync();
        var panel = page.Locator("#project-members");
        var rows = panel.Locator("[data-project-member]");
        var total = await rows.CountAsync();
        Assert.True(total > 0);
        var search = panel.Locator("#project-member-search");
        var roles = panel.Locator("#project-member-role");
        var requests = new List<string>();
        page.Request += (_, request) => requests.Add(request.Url);

        foreach (var field in new[] { "name", "email", "code" })
        {
            var value = await rows.First.GetAttributeAsync($"data-member-{field}");
            if (string.IsNullOrWhiteSpace(value)) continue;
            await search.FillAsync(value.ToUpperInvariant());
            Assert.True(await rows.First.IsVisibleAsync());
            Assert.False(await panel.Locator("#project-member-empty").IsVisibleAsync());
        }
        await search.FillAsync("");
        var options = await roles.Locator("option").EvaluateAllAsync<string[]>("options => options.map(option => option.value)");
        foreach (var option in options.Where(value => value.Length > 0))
        {
            await roles.SelectOptionAsync(option);
            var expected = await rows.EvaluateAllAsync<int>(@"(rows, value) => rows.filter(row => {
                const roles = JSON.parse(row.dataset.memberRoles);
                return value === 'unassigned' ? roles.length === 0 : roles.includes(value.slice(5));
            }).length", option);
            Assert.Equal(expected, await panel.Locator("[data-project-member]:visible").CountAsync());
            Assert.Equal(expected == 0, await panel.Locator("#project-member-empty").IsVisibleAsync());
        }
        await search.FillAsync("no-member-matches-this-query");
        Assert.Equal(0, await panel.Locator("[data-project-member]:visible").CountAsync());
        Assert.True(await panel.GetByText("Không tìm thấy thành viên phù hợp.", new() { Exact = true }).IsVisibleAsync());
        await panel.Locator("#project-member-reset").ClickAsync();
        Assert.Equal("", await search.InputValueAsync());
        Assert.Equal("", await roles.InputValueAsync());
        Assert.Equal(total, await panel.Locator("[data-project-member]:visible").CountAsync());
        Assert.False(await panel.Locator("#project-member-empty").IsVisibleAsync());
        Assert.Empty(requests);
    }

    [Fact]
    public async Task ProjectMembers_ModalAndTableFiltersPreserveForms()
    {
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, RoleNames.Admin);
        Assert.Equal(200, (await page.GotoAsync($"{fixture.BaseUrl}/ProjectMembers?projectId={fixture.ActiveId}"))!.Status);
        var back = page.GetByRole(AriaRole.Link, new() { Name = "Quay lại", Exact = true });
        Assert.Equal($"/Projects/Details/{fixture.ActiveId}", await back.GetAttributeAsync("href"));
        Assert.Equal(0, await page.Locator("main [class*='btn-outline-']").CountAsync());
        var modal = page.Locator("#project-member-assignment-modal");
        Assert.False(await modal.IsVisibleAsync());
        await page.GetByRole(AriaRole.Button, new() { Name = "Lưu phân công", Exact = true }).First.ClickAsync();
        await Assertions.Expect(modal).ToBeVisibleAsync();
        Assert.Equal("/ProjectMembers/Add", await modal.Locator("form").GetAttributeAsync("action"));
        Assert.False(string.IsNullOrWhiteSpace(await modal.Locator("input[name='__RequestVerificationToken']").InputValueAsync()));
        var save = await modal.GetByRole(AriaRole.Button, new() { Name = "Lưu phân công", Exact = true }).BoundingBoxAsync();
        var cancel = modal.GetByRole(AriaRole.Button, new() { Name = "Hủy", Exact = true });
        var cancelBox = await cancel.BoundingBoxAsync();
        Assert.Equal(save!.Width, cancelBox!.Width, 1);
        foreach (var width in new[] { 1280, 375, 320 })
        {
            await page.SetViewportSizeAsync(width, 800);
            var buttons = modal.Locator(".modal-footer button");
            var sizes = await buttons.EvaluateAllAsync<double[][]>(
                "buttons => buttons.map(button => [button.getBoundingClientRect().width, button.getBoundingClientRect().height])");
            Assert.Equal(sizes[0][0], sizes[1][0], 1);
            Assert.Equal(sizes[0][1], sizes[1][1], 1);
            Assert.True(await buttons.EvaluateAllAsync<bool>(
                "buttons => buttons.every(button => getComputedStyle(button).whiteSpace === 'nowrap' && button.scrollWidth <= button.clientWidth)"));
        }
        await page.SetViewportSizeAsync(1280, 800);
        await cancel.ClickAsync();
        await Assertions.Expect(modal).ToBeHiddenAsync();

        var panel = page.Locator("#project-members");
        var rows = panel.Locator("[data-project-member]");
        var total = await rows.CountAsync();
        Assert.True(total > 0);
        Assert.True(await rows.Locator("form[action='/ProjectMembers/EndMembership'] button").EvaluateAllAsync<bool>(
            "buttons => buttons.length > 0 && buttons.every(button => getComputedStyle(button).whiteSpace === 'nowrap' && button.scrollWidth <= button.clientWidth)"));
        foreach (var form in await rows.Locator("form").AllAsync())
            Assert.False(string.IsNullOrWhiteSpace(await form.Locator("input[name='__RequestVerificationToken']").InputValueAsync()));
        var requests = new List<string>();
        page.Request += (_, request) => requests.Add(request.Url);
        var search = panel.Locator("#project-member-search");
        var statuses = panel.Locator("#project-member-status");
        var roles = panel.Locator("#project-member-role");
        foreach (var field in new[] { "code", "name", "email" })
        {
            var value = await rows.First.GetAttributeAsync($"data-member-{field}");
            if (string.IsNullOrWhiteSpace(value)) continue;
            await search.FillAsync(value.ToUpperInvariant());
            Assert.True(await rows.First.IsVisibleAsync());
        }
        await search.FillAsync("");
        var roleOptions = await roles.Locator("option").EvaluateAllAsync<string[]>("options => options.map(option => option.value)");
        foreach (var status in new[] { "", "active", "ended" })
        {
            await statuses.SelectOptionAsync(status);
            foreach (var role in roleOptions)
            {
                await roles.SelectOptionAsync(role);
                var expected = await rows.EvaluateAllAsync<int>(@"(rows, filter) => rows.filter(row => {
                    const roles = JSON.parse(row.dataset.memberRoles);
                    return (!filter.status || row.dataset.memberStatus === filter.status) &&
                        (!filter.role || (filter.role === 'unassigned' ? roles.length === 0 : roles.includes(filter.role.slice(5))));
                }).length", new { status, role });
                Assert.Equal(expected, await panel.Locator("[data-project-member]:visible").CountAsync());
                Assert.Equal(expected == 0, await panel.Locator("#project-member-empty").IsVisibleAsync());
            }
        }
        await search.FillAsync("no-member-matches-this-query");
        Assert.True(await panel.Locator("#project-member-empty").IsVisibleAsync());
        await panel.Locator("#project-member-reset").ClickAsync();
        Assert.Equal(total, await panel.Locator("[data-project-member]:visible").CountAsync());
        Assert.Equal("", await statuses.InputValueAsync());
        Assert.Equal("", await roles.InputValueAsync());
        Assert.Equal("", await search.InputValueAsync());
        Assert.Empty(requests);
    }

    [Theory]
    [InlineData(RoleNames.Admin)]
    [InlineData(RoleNames.ProjectDirector)]
    [InlineData(RoleNames.ProjectManager)]
    public async Task ProjectDetails_WbsLinkOpensSameProject(string role)
    {
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, role);
        Assert.Equal(200, (await page.GotoAsync($"{fixture.BaseUrl}/Projects/Details/{fixture.ActiveId}"))!.Status);
        var link = page.GetByRole(AriaRole.Link, new() { Name = "Xem WBS", Exact = true });
        var href = await link.GetAttributeAsync("href");
        Assert.Equal($"/Wbs?projectId={fixture.ActiveId}", href);
        var response = await page.RunAndWaitForResponseAsync(() => link.ClickAsync(),
            response => response.Url.Contains("/Wbs?projectId=", StringComparison.Ordinal));
        Assert.Equal(200, response!.Status);
        Assert.Contains("UI-ACTIVE", await page.Locator("main").InnerTextAsync());
    }

    [Fact]
    public async Task ProjectDetails_ExplainsWhenWbsIsOutsideUserScope()
    {
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, RoleNames.ProjectDirector);
        Assert.Equal(200, (await page.GotoAsync($"{fixture.BaseUrl}/Projects/Details/{fixture.OutsideId}"))!.Status);
        Assert.Equal(0, await page.GetByRole(AriaRole.Link, new() { Name = "Xem WBS", Exact = true }).CountAsync());
        Assert.Contains("Bạn không có quyền xem WBS", await page.Locator("main").InnerTextAsync());
        var direct = await context.APIRequest.GetAsync($"{fixture.BaseUrl}/Wbs?projectId={fixture.OutsideId}");
        Assert.Equal(404, direct.Status);
    }

    [Fact]
    public async Task ProjectDetails_AssignedManagerWithoutMembershipDoesNotGetBrokenWbsLink()
    {
        await using var db = fixture.OpenDb();
        var manager = await db.Users.SingleAsync(user => user.Email == fixture.Emails[RoleNames.ProjectManager]);
        var project = new Project
        {
            ProjectCode = "UI-MANAGER-NO-MEMBER",
            Name = "UI manager without membership",
            ProjectManagerId = manager.Id,
            StartDate = DateTime.UtcNow.Date,
            ExpectedEndDate = DateTime.UtcNow.Date.AddDays(30),
            Status = ProjectStatus.InProgress
        };
        db.Projects.Add(project);
        await db.SaveChangesAsync();
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, RoleNames.ProjectManager);
        Assert.Equal(200, (await page.GotoAsync($"{fixture.BaseUrl}/Projects/Details/{project.Id}"))!.Status);
        Assert.Equal(0, await page.GetByRole(AriaRole.Link, new() { Name = "Xem WBS", Exact = true }).CountAsync());
        Assert.Contains("Bạn không có quyền xem WBS", await page.Locator("main").InnerTextAsync());
    }

    [Fact]
    public async Task ProjectActionButtonsUseDistinctFunctionColors()
    {
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, RoleNames.Admin);
        await page.GotoAsync(fixture.BaseUrl + "/Projects?keyword=UI-ACTIVE");
        var row = page.Locator("tbody tr").Filter(new() { HasText = "UI-ACTIVE" });
        Assert.Contains("btn-success", await page.GetByRole(AriaRole.Link, new() { Name = "Tạo dự án" }).GetAttributeAsync("class"));
        Assert.Contains("btn-info", await row.GetByRole(AriaRole.Link, new() { Name = "Chi tiết" }).GetAttributeAsync("class"));
        Assert.Contains("btn-primary", await row.GetByRole(AriaRole.Link, new() { Name = "Sửa" }).GetAttributeAsync("class"));
        await row.GetByRole(AriaRole.Link, new() { Name = "Chi tiết" }).ClickAsync();
        Assert.Contains("btn-outline-secondary", await page.GetByRole(AriaRole.Link, new() { Name = "Quay lại", Exact = true }).GetAttributeAsync("class"));
        Assert.Contains("btn-primary", await page.GetByRole(AriaRole.Link, new() { Name = "Cập nhật", Exact = true }).GetAttributeAsync("class"));
        Assert.Contains("btn-info", await page.GetByRole(AriaRole.Link, new() { Name = "Xem WBS", Exact = true }).GetAttributeAsync("class"));
        Assert.Contains("btn-success", await page.GetByRole(AriaRole.Link, new() { Name = "Thành viên", Exact = true }).GetAttributeAsync("class"));
    }

    [Fact]
    public async Task DetailsBackLinkPreservesListContextAndRejectsExternalUrls()
    {
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, RoleNames.Admin);
        await page.GotoAsync(fixture.BaseUrl + "/Projects?keyword=UI-ACTIVE&status=InProgress&page=1");
        var row = page.Locator("tbody tr").Filter(new() { HasText = "UI-ACTIVE" });
        var badge = row.Locator(".badge");
        Assert.Equal("Đang thực hiện", await badge.InnerTextAsync());
        Assert.Contains("text-bg-primary", await badge.GetAttributeAsync("class"));
        await row.GetByRole(AriaRole.Link, new() { Name = "Chi tiết" }).ClickAsync();
        var back = page.GetByRole(AriaRole.Link, new() { Name = "Quay lại", Exact = true });
        var href = await back.GetAttributeAsync("href");
        Assert.Contains("keyword=UI-ACTIVE", href);
        Assert.Contains("status=InProgress", href);
        Assert.Contains("page=1", href);
        Assert.Equal("Đang thực hiện", await page.Locator("dd .badge").InnerTextAsync());
        await back.ClickAsync();
        Assert.Contains("keyword=UI-ACTIVE", page.Url);

        await page.GotoAsync($"{fixture.BaseUrl}/Projects/Details/{fixture.ActiveId}?returnUrl=https%3A%2F%2Fexample.com");
        Assert.Equal("/Projects", await back.GetAttributeAsync("href"));
        await page.GotoAsync($"{fixture.BaseUrl}/Projects/Details/{fixture.ActiveId}",
            new() { Referer = fixture.BaseUrl + "/Projects/Index?keyword=example&page=2" });
        Assert.Equal("/Projects/Index?keyword=example&page=2", await back.GetAttributeAsync("href"));
        await page.GotoAsync(fixture.BaseUrl + "/Wbs?search=UI-ACTIVE");
        await page.Locator("section.card").Filter(new() { HasText = "UI-ACTIVE" })
            .GetByRole(AriaRole.Link, new() { Name = "Chi tiết" }).ClickAsync();
        Assert.Equal("/Wbs?search=UI-ACTIVE", await back.GetAttributeAsync("href"));
        await page.GotoAsync($"{fixture.BaseUrl}/Projects/Create");
        Assert.Equal("Đang thực hiện", await page.Locator("select[name=Status] option[value='2']").InnerTextAsync());
        Assert.Equal("Đã hủy", await page.Locator("select[name=Status] option[value='5']").InnerTextAsync());

        await using var managerContext = await fixture.Browser.NewContextAsync();
        var manager = await fixture.LoginAsync(managerContext, RoleNames.ProjectManager);
        await manager.GotoAsync(fixture.BaseUrl + "/Contracts/Create");
        Assert.Equal("Đã chấm dứt", await manager.Locator("select[name=Status] option[value='5']").InnerTextAsync());
    }

    [Theory]
    [InlineData(RoleNames.Admin)]
    [InlineData(RoleNames.ProjectDirector)]
    [InlineData(RoleNames.ProjectManager)]
    [InlineData(RoleNames.SiteManager)]
    [InlineData(RoleNames.SupervisingEngineer)]
    [InlineData(RoleNames.MaterialsStaff)]
    [InlineData(RoleNames.Worker)]
    [InlineData(RoleNames.ClientRepresentative)]
    public async Task SidebarDestinationsAreAccessibleForEachRole(string role)
    {
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, role);
        await page.GotoAsync(fixture.BaseUrl + "/Dashboard");
        var links = page.Locator(".sidebar nav a");
        for (var index = 0; index < await links.CountAsync(); index++)
        {
            var link = links.Nth(index);
            var href = await link.GetAttributeAsync("href");
            var response = await context.APIRequest.GetAsync(fixture.BaseUrl + href, new() { MaxRedirects = 0 });
            Assert.True(response.Status == 200, $"{role}: {await link.InnerTextAsync()} ({href}) returned {response.Status}");
        }
    }

    [Fact]
    public async Task AdminHasFourteenItemsAndGroupedTabsRemainActiveOnSubpages()
    {
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, RoleNames.Admin);
        await page.GotoAsync(fixture.BaseUrl + "/Contracts");
        Assert.Equal(14, await page.Locator(".sidebar nav a").CountAsync());
        Assert.True(await page.Locator(".sidebar-icon").EvaluateAllAsync<bool>(
            "images => images.length === 14 && images.every(image => image.complete && image.naturalWidth > 0)"));
        Assert.Equal("/Contracts", await page.Locator(".sidebar a.active").GetAttributeAsync("href"));
        Assert.Equal(1, await page.Locator(".module-tabs a.btn-primary").Filter(new() { HasText = "Hợp đồng" }).CountAsync());
        Assert.Equal("/Documents", await page.Locator(".module-tabs a").Filter(new() { HasText = "Tài liệu" }).GetAttributeAsync("href"));
        await page.GotoAsync(fixture.BaseUrl + "/Documents/Categories");
        Assert.Contains("Hợp đồng & Tài liệu", await page.Locator(".sidebar a.active").InnerTextAsync());
        Assert.Equal(1, await page.Locator(".module-tabs a.btn-primary").Filter(new() { HasText = "Tài liệu" }).CountAsync());

        await page.GotoAsync(fixture.BaseUrl + "/QualitySnapshot");
        Assert.Contains("Báo cáo", await page.Locator(".sidebar a.active").InnerTextAsync());
        Assert.Equal("/ResourceSnapshot", await page.Locator(".module-tabs a").Filter(new() { HasText = "Nguồn lực" }).GetAttributeAsync("href"));
        Assert.Equal("/QualityReport", await page.Locator(".module-tabs a").Filter(new() { HasText = "Hiện hành" }).GetAttributeAsync("href"));
        await page.GotoAsync(fixture.BaseUrl + "/CostSnapshot");
        Assert.Equal("/CostReport", await page.Locator(".module-tabs a").Filter(new() { HasText = "Hiện hành" }).GetAttributeAsync("href"));
        Assert.Contains("Chi phí dự án", await page.Locator(".sidebar a.active").InnerTextAsync());
    }

    [Fact]
    public async Task RoleSpecificDefaultsAvoidInaccessiblePages()
    {
        await using (var context = await fixture.Browser.NewContextAsync())
        {
            var page = await fixture.LoginAsync(context, RoleNames.Worker);
            await page.GotoAsync(fixture.BaseUrl + "/Dashboard");
            Assert.Equal("/Documents", await page.Locator(".sidebar a").Filter(new() { HasText = "Hợp đồng & Tài liệu" }).GetAttributeAsync("href"));
            Assert.Equal("/Teams", await page.Locator(".sidebar a").Filter(new() { HasText = "Nhân sự & Đội thi công" }).GetAttributeAsync("href"));
        }
        await using (var context = await fixture.Browser.NewContextAsync())
        {
            var page = await fixture.LoginAsync(context, RoleNames.ClientRepresentative);
            await page.GotoAsync(fixture.BaseUrl + "/Dashboard");
            Assert.Equal("/Equipment", await page.Locator(".sidebar a").Filter(new() { HasText = "Vật tư & Thiết bị" }).GetAttributeAsync("href"));
            Assert.Equal("/ProgressSnapshot", await page.Locator(".sidebar a").Filter(new() { HasText = "Báo cáo" }).GetAttributeAsync("href"));
            Assert.Equal("/CostSnapshot", await page.Locator(".sidebar a").Filter(new() { HasText = "Chi phí dự án" }).GetAttributeAsync("href"));
            Assert.Equal(0, await page.Locator(".sidebar a").Filter(new() { HasText = "Nhân sự & Đội thi công" }).CountAsync());
            await page.GotoAsync(fixture.BaseUrl + "/QualitySnapshot");
            Assert.Equal(0, await page.Locator(".module-tabs a").Filter(new() { HasText = "Hiện hành" }).CountAsync());
        }
    }

    [Fact]
    public async Task DirectorClientOnlySeesPermittedCostReportState()
    {
        string userId;
        string roleId;
        await using (var db = fixture.OpenDb())
        {
            userId = (await db.Users.SingleAsync(user => user.Email == fixture.Emails[RoleNames.ProjectDirector])).Id;
            roleId = (await db.Roles.SingleAsync(role => role.Name == RoleNames.ClientRepresentative)).Id;
            db.UserRoles.Add(new IdentityUserRole<string> { UserId = userId, RoleId = roleId });
            await db.SaveChangesAsync();
        }
        try
        {
            await using var context = await fixture.Browser.NewContextAsync();
            var page = await fixture.LoginAsync(context, RoleNames.ProjectDirector);
            await page.GotoAsync(fixture.BaseUrl + "/CostSnapshot");
            Assert.Equal(0, await page.Locator(".module-tabs a").Filter(new() { HasText = "Hiện hành" }).CountAsync());
            Assert.Equal("/CostSnapshot", await page.Locator(".module-tabs a").Filter(new() { HasText = "Báo cáo chi phí" }).GetAttributeAsync("href"));
            Assert.Equal(1, await page.Locator(".module-tabs a").Filter(new() { HasText = "Đã chốt" }).CountAsync());
            var mode = page.GetByRole(AriaRole.Navigation, new() { Name = "Chế độ báo cáo chi phí" });
            Assert.Contains("nav-tabs", await mode.GetAttributeAsync("class"));
            Assert.Equal(1, await mode.Locator("a.nav-link.active").CountAsync());
        }
        finally
        {
            await using var db = fixture.OpenDb();
            var assignment = await db.UserRoles.SingleAsync(role => role.UserId == userId && role.RoleId == roleId);
            db.UserRoles.Remove(assignment);
            await db.SaveChangesAsync();
        }
    }

    [Fact]
    public async Task QualityTabsSwitchPanelsAndKeepFilteringInSelectedPanel()
    {
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, RoleNames.ProjectManager);
        await page.GotoAsync(fixture.BaseUrl + "/Quality#quality-incident");
        Assert.True(await page.Locator("#quality-incident").IsVisibleAsync());
        Assert.False(await page.Locator("#quality-rfi").IsVisibleAsync());
        await page.EvaluateAsync("window.qualityNavigationSentinel = 1");
        await page.Locator("[data-quality-tab=quality-rfi]").ClickAsync();
        await page.WaitForURLAsync(url => url.EndsWith("#quality-rfi", StringComparison.Ordinal));
        Assert.True(await page.Locator("#quality-rfi").IsVisibleAsync());
        Assert.False(await page.Locator("#quality-incident").IsVisibleAsync());
        await page.Locator("#quality-rfi .table-search-bar input[type=search]").FillAsync("test");
        await page.Locator("#quality-rfi .table-search-bar button[type=submit]").ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("keyword=test", StringComparison.OrdinalIgnoreCase));
        Assert.EndsWith("#quality-rfi", page.Url);
        Assert.True(await page.Locator("#quality-rfi").IsVisibleAsync());
        await page.Locator("[data-quality-tab=quality-incident]").ClickAsync();
        await page.WaitForURLAsync(url => url.EndsWith("#quality-incident", StringComparison.Ordinal));
        Assert.Contains("keyword=test", page.Url, StringComparison.OrdinalIgnoreCase);
        Assert.True(await page.Locator("#quality-incident").IsVisibleAsync());
        Assert.Equal(1, await page.EvaluateAsync<int>("window.qualityNavigationSentinel"));
        await page.GoBackAsync();
        await page.WaitForURLAsync(url => url.EndsWith("#quality-rfi", StringComparison.Ordinal));
        await page.Locator("#quality-rfi").WaitForAsync(new() { State = WaitForSelectorState.Visible });
        Assert.Equal("page", await page.Locator("[data-quality-tab=quality-rfi]").GetAttributeAsync("aria-current"));
    }
}
