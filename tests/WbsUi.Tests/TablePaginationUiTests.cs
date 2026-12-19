using ConstructionProjectManagement.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using Task = System.Threading.Tasks.Task;

namespace WbsUi.Tests;

public sealed class TablePaginationUiTests(WbsUiFixture fixture) : IClassFixture<WbsUiFixture>
{
    [Fact]
    public async Task TaskDetails_TabsFilterAndPageIndependentlyOnBothRoutes()
    {
        var marker = "TASK-TABS-" + Guid.NewGuid().ToString("N")[..8];
        int taskId;
        string managerId;
        await using (var db = fixture.OpenDb())
        {
            var manager = await db.Users.SingleAsync(user => user.Email == fixture.Emails[RoleNames.ProjectManager]);
            var worker = await db.Users.SingleAsync(user => user.Email == fixture.Emails[RoleNames.Worker]);
            managerId = manager.Id;
            var task = new ConstructionProjectManagement.Models.Task
            {
                ProjectId = fixture.ActiveId, Title = marker, PlannedEndDate = DateTime.Today.AddDays(10)
            };
            db.Tasks.Add(task);
            await db.SaveChangesAsync();
            taskId = task.Id;
            for (var index = 0; index < 25; index++)
            {
                var predecessor = new ConstructionProjectManagement.Models.Task
                {
                    ProjectId = fixture.ActiveId, Title = $"{marker}-PRE-{index:D2}",
                    Status = ConstructionProjectManagement.Models.TaskStatus.InProgress,
                    Priority = TaskPriority.High, PlannedEndDate = DateTime.Today.AddDays(10)
                };
                db.TaskDependencies.Add(new TaskDependency { TaskId = taskId, PredecessorTask = predecessor });
                db.TaskProgressHistories.Add(new TaskProgressHistory { TaskId = taskId, UpdatedById = manager.Id,
                    NewStatus = ConstructionProjectManagement.Models.TaskStatus.InProgress, Note = marker });
                db.TaskAuditLogs.Add(new TaskAuditLog { TaskId = taskId, PerformedById = manager.Id,
                    Action = "ProgressUpdated", FieldName = "PercentComplete", OldValue = "0", NewValue = "45", Reason = marker });
                db.TaskComments.Add(new TaskComment { TaskId = taskId, AuthorId = manager.Id,
                    Content = marker + "-BLOCKER", IsBlocker = true });
            }
            db.TaskComments.Add(new TaskComment { TaskId = taskId, AuthorId = worker.Id, Content = marker + "-NORMAL" });
            await db.SaveChangesAsync();
        }

        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, RoleNames.ProjectManager);
        async Task WaitForTaskTablesAsync()
        {
            await page.WaitForFunctionAsync(@"() => {
                const content = document.querySelector('[data-task-tables]');
                return content && !content.hasAttribute('aria-busy');
            }");
            Assert.Equal(0, await page.Locator(".document-table-error").CountAsync());
            Assert.Equal("kept", await page.EvaluateAsync<string>("() => window.taskTablePageToken"));
        }
        async Task AssertSearchOrder(ILocator section)
        {
            foreach (var width in new[] { 375, 1024, 1440 })
            {
                await page.SetViewportSizeAsync(width, 900);
                Assert.True(await section.Locator(".table-search-bar").EvaluateAsync<bool>(@"bar => {
                    const input = bar.querySelector('input[type=search]');
                    const button = bar.querySelector('button[type=submit]');
                    const filters = [...bar.querySelectorAll('select')];
                    if (!input || !button || !filters.length) return false;
                    if (!bar.classList.contains('table-search-bar-multifilter'))
                        return !!(input.compareDocumentPosition(filters[0]) & Node.DOCUMENT_POSITION_FOLLOWING);
                    const actions = bar.querySelector('.table-search-actions');
                    const searchRect = input.getBoundingClientRect();
                    const buttonRect = button.getBoundingClientRect();
                    return actions.contains(input) && actions.contains(button) &&
                        filters.every(filter => !!(filter.compareDocumentPosition(actions) & Node.DOCUMENT_POSITION_FOLLOWING)) &&
                        Math.abs(searchRect.top - buttonRect.top) < 2 && searchRect.right <= buttonRect.left &&
                        bar.scrollWidth <= bar.clientWidth + 1;
                }"));
            }
        }
        foreach (var route in new[] { "Tasks", "Progress" })
        {
            await page.GotoAsync($"{fixture.BaseUrl}/{route}/Details/{taskId}?dependencyPage=2&historyPage=2&auditPage=2&commentPage=2#task-comments");
            var comments = page.Locator("#task-comments");
            await comments.WaitForAsync(new() { State = WaitForSelectorState.Visible });
            await page.EvaluateAsync("() => window.taskTablePageToken = 'kept'");
            await AssertSearchOrder(comments);
            Assert.True(await comments.EvaluateAsync<bool>(@"panel => {
                const search = panel.querySelector('.table-search-bar');
                const list = panel.querySelector('.table-responsive table');
                const pagination = panel.querySelector('.table-pagination');
                return !!search && !!list && !!pagination && list.querySelectorAll('th').length === 4 &&
                    !!(search.compareDocumentPosition(list) & Node.DOCUMENT_POSITION_FOLLOWING) &&
                    !!(list.compareDocumentPosition(pagination) & Node.DOCUMENT_POSITION_FOLLOWING) &&
                    pagination === panel.querySelector('.card-body').lastElementChild &&
                    !panel.querySelector('form[action*=""AddComment""]');
            }"));
            await Assertions.Expect(page.Locator("#task-add-comment")).ToBeVisibleAsync();
            await Assertions.Expect(page.Locator("#task-add-dependency")).Not.ToBeVisibleAsync();
            Assert.Contains("21–26", await comments.Locator(".table-pagination").InnerTextAsync());
            await comments.Locator("select[name=commentBlocker]").SelectOptionAsync("blocker");
            Assert.Contains("commentPage=2", page.Url);
            var beforeSearch = await comments.Locator(".task-detail-results").BoundingBoxAsync();
            await comments.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
            await WaitForTaskTablesAsync();
            var afterSearch = await comments.Locator(".task-detail-results").BoundingBoxAsync();
            Assert.Equal(beforeSearch!.Height, afterSearch!.Height, 1);
            Assert.Equal(beforeSearch.Y, afterSearch.Y, 1);
            Assert.Equal("none", await comments.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" })
                .EvaluateAsync<string>("button => getComputedStyle(button).boxShadow"));
            Assert.DoesNotContain("commentPage=2", page.Url);
            Assert.Contains("dependencyPage=2", page.Url);
            Assert.Contains("historyPage=2", page.Url);
            Assert.Contains("auditPage=2", page.Url);
            await comments.Locator("select[name=commentUser]").SelectOptionAsync(managerId);
            await comments.WaitForAsync(new() { State = WaitForSelectorState.Visible });
            await comments.Locator("input[type=search]").FillAsync(marker);
            await comments.Locator("input[type=search]").PressAsync("Enter");
            await WaitForTaskTablesAsync();
            Assert.Contains("trên tổng 25 mục", await comments.Locator(".table-pagination").InnerTextAsync());
            Assert.DoesNotContain(marker + "-NORMAL", await comments.InnerTextAsync());
            await comments.Locator(".table-pagination").GetByRole(AriaRole.Link, new() { Name = "2", Exact = true }).ClickAsync();
            await WaitForTaskTablesAsync();
            Assert.Contains("21–25", await comments.Locator(".table-pagination").InnerTextAsync());
            Assert.Equal("blocker", await comments.Locator("select[name=commentBlocker]").InputValueAsync());
            Assert.Equal(managerId, await comments.Locator("select[name=commentUser]").InputValueAsync());

            foreach (var (tab, panel, filter, value, secondFilter, secondValue) in new[] {
                ("#task-dependencies-tab", "#task-dependencies", "dependencyStatus", "InProgress", "dependencyPriority", "High"),
                ("#task-history-tab", "#task-history", "historyStatus", "InProgress", "historyUser", managerId),
                ("#task-audit-tab", "#task-audit", "auditAction", "ProgressUpdated", "auditUser", managerId) })
            {
                await page.Locator(tab).ClickAsync();
                var section = page.Locator(panel);
                Assert.Equal(panel == "#task-audit" ? 4 : 3, await section.Locator(".table-responsive th").CountAsync());
                Assert.True(await section.EvaluateAsync<bool>(@"panel =>
                    panel.querySelector('.table-pagination') === panel.querySelector('.card-body').lastElementChild"));
                await Assertions.Expect(page.Locator("#task-add-comment")).Not.ToBeVisibleAsync();
                if (panel == "#task-dependencies")
                {
                    await Assertions.Expect(page.Locator("#task-add-dependency")).ToBeVisibleAsync();
                    Assert.True(await section.EvaluateAsync<bool>(@"panel =>
                        panel.querySelector('.table-pagination') === panel.querySelector('.card-body').lastElementChild &&
                        !panel.querySelector('form[action*=""AddDependency""]')"));
                }
                Assert.Contains("21–25", await section.Locator(".table-pagination").InnerTextAsync());
                await section.Locator($"select[name={filter}]").SelectOptionAsync(value);
                await section.WaitForAsync(new() { State = WaitForSelectorState.Visible });
                await section.Locator($"select[name={secondFilter}]").SelectOptionAsync(secondValue);
                await section.WaitForAsync(new() { State = WaitForSelectorState.Visible });
                Assert.Contains("commentPage=2", page.Url);
                Assert.Contains("trên tổng 25 mục", await section.Locator(".table-pagination").InnerTextAsync());
                await AssertSearchOrder(section);
                if (panel == "#task-audit")
                {
                    Assert.Equal("Cập nhật tiến độ", await section.Locator("option[value=ProgressUpdated]").InnerTextAsync());
                    Assert.Contains("Tiến độ hoàn thành: 0% → 45%", await section.Locator("tbody").InnerTextAsync());
                    Assert.DoesNotContain("ProgressUpdated", await section.Locator("tbody").InnerTextAsync());
                }
                await section.Locator("input[type=search]").FillAsync("no-such-item");
                await section.Locator("input[type=search]").PressAsync("Enter");
                await WaitForTaskTablesAsync();
                Assert.Contains("Không tìm thấy dữ liệu phù hợp.", await section.InnerTextAsync());
                await section.GetByRole(AriaRole.Link, new() { Name = "Xóa lọc" }).ClickAsync();
                await WaitForTaskTablesAsync();
                Assert.Equal("", await section.Locator($"select[name={filter}]").InputValueAsync());
                Assert.Contains("commentPage=2", page.Url);
            }
            Assert.Equal(400, (await context.APIRequest.GetAsync($"{fixture.BaseUrl}/{route}/Details/{taskId}?commentPage=0")).Status);
            Assert.Equal(400, (await context.APIRequest.GetAsync($"{fixture.BaseUrl}/{route}/Details/{taskId}?dependencyStatus=999")).Status);
        }
    }

    [Fact]
    public async Task WbsFilters_CombineSearchStatusModePagingAndProjectScope()
    {
        var marker = "WBS-FILTER-" + Guid.NewGuid().ToString("N")[..8];
        await using (var db = fixture.OpenDb())
        {
            var manager = await db.Users.SingleAsync(user => user.Email == fixture.Emails[RoleNames.ProjectManager]);
            for (var index = 0; index < 23; index++)
                db.Projects.Add(new Project { ProjectCode = $"{marker}-{index:D2}", Name = marker,
                    Status = ProjectStatus.InProgress,
                    Members = [new ProjectMember { UserId = manager.Id, IsActive = true }] });
            db.Projects.Add(new Project { ProjectCode = marker + "-done", Name = marker, Status = ProjectStatus.Completed,
                Members = [new ProjectMember { UserId = manager.Id, IsActive = true }] });
            db.Projects.Add(new Project { ProjectCode = marker + "-outside", Name = marker, Status = ProjectStatus.InProgress });
            await db.SaveChangesAsync();
        }

        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, RoleNames.ProjectManager);
        await page.GotoAsync($"{fixture.BaseUrl}/Wbs?search={marker}&page=2");
        var status = page.Locator("select[name=status]");
        var mode = page.Locator("select[name=mode]");
        await status.SelectOptionAsync("InProgress");
        Assert.Contains("page=2", page.Url);
        await page.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("status=InProgress"));
        Assert.DoesNotContain("page=2", page.Url);
        Assert.Contains("trên tổng 23 mục", await page.Locator(".table-pagination").InnerTextAsync());
        await mode.SelectOptionAsync("editable");
        await page.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("mode=editable"));
        await page.Locator(".table-pagination").GetByRole(AriaRole.Link, new() { Name = "2", Exact = true }).ClickAsync();
        Assert.Contains("Hiển thị 21–23 trên tổng 23 mục", await page.Locator(".table-pagination").InnerTextAsync());
        Assert.Equal(marker, await page.Locator(".table-search-bar input[type=search]").InputValueAsync());
        Assert.Equal("InProgress", await status.InputValueAsync());
        Assert.Equal("editable", await mode.InputValueAsync());
        Assert.DoesNotContain(marker + "-outside", await page.Locator("main").InnerTextAsync());
        await mode.SelectOptionAsync("readonly");
        await page.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("mode=readonly"));
        Assert.DoesNotContain("page=2", page.Url);
        Assert.Contains("Không có dự án WBS phù hợp", await page.Locator("main").InnerTextAsync());
        await status.SelectOptionAsync("Completed");
        await page.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("status=Completed"));
        Assert.Contains(marker + "-done", await page.Locator("main").InnerTextAsync());
        Assert.Contains("Chỉ đọc", await page.Locator("section.card").InnerTextAsync());
        await page.GetByRole(AriaRole.Link, new() { Name = "Xóa lọc" }).ClickAsync();
        Assert.Equal("", await status.InputValueAsync());
        Assert.Equal("", await mode.InputValueAsync());
        Assert.Equal(400, (await context.APIRequest.GetAsync(fixture.BaseUrl + "/Wbs?mode=unknown")).Status);
        Assert.Equal(400, (await context.APIRequest.GetAsync(fixture.BaseUrl + "/Wbs?status=999")).Status);

        await using var workerContext = await fixture.Browser.NewContextAsync();
        var worker = await fixture.LoginAsync(workerContext, RoleNames.Worker);
        await worker.GotoAsync(fixture.BaseUrl + "/Wbs?search=UI-ACTIVE&mode=readonly");
        Assert.Contains("UI-ACTIVE", await worker.Locator("main").InnerTextAsync());
        Assert.Contains("Chỉ đọc", await worker.Locator("section.card").InnerTextAsync());
        await worker.GotoAsync(fixture.BaseUrl + "/Wbs?search=UI-ACTIVE&mode=editable");
        Assert.Contains("Không có dự án WBS phù hợp", await worker.Locator("main").InnerTextAsync());
    }

    [Fact]
    public async Task DocumentDetails_TabsPreserveIndependentSearchAndPaging()
    {
        var marker = "DOC-TABS-" + Guid.NewGuid().ToString("N")[..8];
        int documentId;
        await using (var db = fixture.OpenDb())
        {
            var user = await db.Users.SingleAsync(item => item.Email == fixture.Emails[RoleNames.ProjectManager]);
            var document = new ProjectDocument
            {
                ProjectId = fixture.ActiveId, DocumentCode = marker, Title = marker, Category = "Other",
                FileName = marker + ".txt", StoredFileName = marker + ".txt", ContentType = "text/plain",
                UploadedById = user.Id, CreatedByUserId = user.Id
            };
            for (var index = 1; index <= 25; index++)
            {
                var version = new DocumentVersion { VersionNumber = index, IsCurrent = index == 25,
                    OriginalFileName = marker + ".txt", StoredFileName = marker + ".txt",
                    RelativeStoragePath = "Documents/" + marker + ".txt", ContentType = "text/plain",
                    UploadedById = user.Id, CreatedByUserId = user.Id };
                document.Versions.Add(version);
                document.ApprovalLogs.Add(new DocumentApprovalLog { DocumentVersion = version,
                    ActorUserId = user.Id, ActorRole = RoleNames.ProjectManager, Action = "Approved", CommentOrReason = marker });
                document.AuditLogs.Add(new DocumentAuditLog { PerformedById = user.Id, ActorUserId = user.Id,
                    ActorDisplayName = marker, ActorRole = RoleNames.ProjectManager, Action = "Created" });
            }
            db.ProjectDocuments.Add(document);
            await db.SaveChangesAsync();
            documentId = document.Id;
        }

        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, RoleNames.ProjectManager);
        await page.GotoAsync($"{fixture.BaseUrl}/Documents/Details/{documentId}?versionKeyword={marker}&versionPage=2&auditKeyword={marker}&auditPage=2#document-approvals");
        var approvals = page.Locator("#document-approvals");
        var versions = page.Locator("#document-versions");
        var audits = page.Locator("#document-audit");
        await approvals.WaitForAsync(new() { State = WaitForSelectorState.Visible });
        Assert.False(await versions.IsVisibleAsync());
        Assert.Equal(1, await approvals.Locator(".table-pagination").CountAsync());
        Assert.Contains("trên tổng 25 mục", await approvals.Locator(".table-pagination").InnerTextAsync());
        await approvals.Locator("input[type=search]").FillAsync(marker);
        await approvals.Locator("input[type=search]").PressAsync("Enter");
        await page.WaitForURLAsync(url => url.Contains("approvalKeyword="));
        Assert.EndsWith("#document-approvals", page.Url);
        Assert.Contains("versionPage=2", page.Url);
        Assert.Contains("auditPage=2", page.Url);
        await approvals.Locator(".table-pagination").GetByRole(AriaRole.Link, new() { Name = "2", Exact = true }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("approvalPage=2"));
        Assert.Contains("Hiển thị 21–25 trên tổng 25 mục", await approvals.Locator(".table-pagination").InnerTextAsync());

        await page.GetByRole(AriaRole.Tab, new() { Name = "Lịch sử phiên bản" }).ClickAsync();
        Assert.Contains("Hiển thị 21–25 trên tổng 25 mục", await versions.Locator(".table-pagination").InnerTextAsync());
        var download = versions.GetByRole(AriaRole.Link, new() { Name = "Tải", Exact = true }).First;
        Assert.Contains("btn-primary", await download.GetAttributeAsync("class"));
        Assert.Contains($"/Documents/Download/{documentId}", await download.GetAttributeAsync("href"));
        await versions.Locator("input[type=search]").FillAsync("not-found-version");
        await versions.Locator("input[type=search]").PressAsync("Enter");
        await page.WaitForURLAsync(address => address.Contains("versionKeyword=not-found-version"));
        await Assertions.Expect(versions.Locator("tbody")).ToContainTextAsync("Không tìm thấy dữ liệu phù hợp.");
        Assert.EndsWith("#document-versions", page.Url);
        Assert.Contains("approvalPage=2", page.Url);
        Assert.Contains("Không tìm thấy dữ liệu phù hợp.", await versions.Locator("tbody").InnerTextAsync());

        await page.GetByRole(AriaRole.Tab, new() { Name = "Lịch sử thao tác", Exact = true }).ClickAsync();
        Assert.Contains("Hiển thị 21–25 trên tổng 25 mục", await audits.Locator(".table-pagination").InnerTextAsync());
        var browserErrors = new List<string>();
        page.Console += (_, message) => { if (message.Type == "error") browserErrors.Add(message.Text); };
        await audits.Locator("input[type=search]").FillAsync("not-found-audit");
        await audits.Locator("input[type=search]").PressAsync("Enter");
        await page.WaitForFunctionAsync("() => !document.querySelector('[data-document-tables]').hasAttribute('aria-busy')");
        Assert.True(await page.Locator(".document-table-error").CountAsync() == 0, string.Join("\n", browserErrors));
        await Assertions.Expect(audits.Locator("tbody")).ToContainTextAsync("Không tìm thấy dữ liệu phù hợp.");
        Assert.Contains("Không tìm thấy dữ liệu phù hợp.", await audits.Locator("tbody").InnerTextAsync());
        Assert.Contains("versionKeyword=not-found-version", page.Url);
        await page.ReloadAsync();
        Assert.True(await audits.IsVisibleAsync());
        Assert.False(await versions.IsVisibleAsync());
        await page.GetByRole(AriaRole.Tab, new() { Name = "Lịch sử phê duyệt" }).ClickAsync();
        await approvals.Locator("input[type=search]").FillAsync("not-found-approval");
        await approvals.Locator("input[type=search]").PressAsync("Enter");
        await page.WaitForURLAsync(address => address.Contains("approvalKeyword=not-found-approval"));
        await Assertions.Expect(approvals.Locator("tbody")).ToContainTextAsync("Không tìm thấy dữ liệu phù hợp.");
        Assert.Contains("Không tìm thấy dữ liệu phù hợp.", await approvals.Locator("tbody").InnerTextAsync());
        Assert.Equal(1, await approvals.Locator(".table-pagination").CountAsync());
    }

    [Fact]
    public async Task DocumentHistory_FiltersPreserveScopePaginationAndReadableLayout()
    {
        int documentId;
        string managerId;
        string adminId;
        var marker = "DOC-FILTER-" + Guid.NewGuid().ToString("N")[..8];
        await using (var db = fixture.OpenDb())
        {
            var manager = await db.Users.SingleAsync(user => user.Email == fixture.Emails[RoleNames.ProjectManager]);
            var admin = await db.Users.SingleAsync(user => user.Email == fixture.Emails[RoleNames.Admin]);
            managerId = manager.Id;
            adminId = admin.Id;
            var document = new ProjectDocument
            {
                ProjectId = fixture.ActiveId, DocumentCode = marker, Title = marker, Category = "Other",
                FileName = marker + ".pdf", StoredFileName = marker + ".pdf", ContentType = "application/pdf",
                ApprovalStatus = DocumentApprovalStatus.Approved, UploadedById = manager.Id, CreatedByUserId = manager.Id,
                CategoryEntity = await db.DocumentCategories.SingleOrDefaultAsync(category => category.Code == "Other")
                    ?? new DocumentCategory { Code = "Other", Name = "Khác" }
            };
            for (var index = 1; index <= 25; index++)
            {
                var version = new DocumentVersion
                {
                    VersionNumber = index, IsCurrent = false, ApprovalStatus = DocumentApprovalStatus.Approved,
                    OriginalFileName = marker + ".pdf", StoredFileName = marker + ".pdf",
                    RelativeStoragePath = "Documents/" + marker + ".pdf", ContentType = "application/pdf",
                    UploadedById = manager.Id, CreatedByUserId = manager.Id
                };
                document.Versions.Add(version);
                document.ApprovalLogs.Add(new DocumentApprovalLog
                {
                    DocumentVersion = version, StepNumber = 2, ActorUserId = manager.Id, ActorRole = RoleNames.ProjectManager,
                    Action = "ApprovedFinal", CommentOrReason = "Older approval", CreatedAt = DateTime.UtcNow.AddDays(-100)
                });
                document.AuditLogs.Add(new DocumentAuditLog
                {
                    PerformedById = manager.Id, ActorUserId = manager.Id, ActorDisplayName = "Project Manager",
                    ActorRole = RoleNames.ProjectManager, Action = "Created", PerformedAt = DateTime.UtcNow.AddDays(-100)
                });
            }
            var current = new DocumentVersion
            {
                VersionNumber = 26, IsCurrent = true, ApprovalStatus = DocumentApprovalStatus.Draft,
                OriginalFileName = "New draft", StoredFileName = "", RelativeStoragePath = "", ContentType = "application/pdf",
                ChangeNote = "Current draft note", UploadedById = manager.Id, CreatedByUserId = manager.Id
            };
            document.Versions.Add(current);
            foreach (var log in new[]
            {
                new DocumentApprovalLog { DocumentVersion = current, StepNumber = 1, ActorUserId = manager.Id,
                    ActorRole = RoleNames.ProjectManager, Action = "Submitted", CommentOrReason = "Recent submission" },
                new DocumentApprovalLog { DocumentVersion = current, StepNumber = 1, ActorUserId = manager.Id,
                    ActorRole = RoleNames.ProjectManager, Action = "Rejected", CommentOrReason = "Recent rejection" }
            })
                document.ApprovalLogs.Add(log);
            document.AuditLogs.Add(new DocumentAuditLog
            {
                PerformedById = admin.Id, ActorUserId = admin.Id, ActorDisplayName = "Admin",
                ActorRole = RoleNames.Admin, Action = "Downloaded", Comment = "Recent download"
            });
            db.ProjectDocuments.Add(document);
            await db.SaveChangesAsync();
            documentId = document.Id;
        }
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, RoleNames.ProjectManager);
        var url = $"{fixture.BaseUrl}/Documents/Details/{documentId}";
        foreach (var fragment in new[] { "document-versions", "document-approvals", "document-audit" })
        {
            await page.GotoAsync(url + "#" + fragment);
            var panel = page.Locator("#" + fragment);
            await Assertions.Expect(panel).ToBeVisibleAsync();
            await Assertions.Expect(panel.Locator("select:visible")).ToHaveCountAsync(3);
            Assert.False(await panel.GetByRole(AriaRole.Link, new() { Name = "Xóa lọc", Exact = true }).IsVisibleAsync());
            foreach (var width in new[] { 1280, 1024, 768 })
            {
                await page.SetViewportSizeAsync(width, 900);
                var tabs = await page.Locator("#document-detail-tabs").BoundingBoxAsync();
                var search = await panel.Locator(".table-search-bar").BoundingBoxAsync();
                var table = await panel.Locator(".table-responsive").BoundingBoxAsync();
                Assert.True(search!.Y >= tabs!.Y + tabs.Height);
                Assert.True(table!.Y >= search.Y + search.Height);
                Assert.True(await panel.Locator(".table-search-bar").EvaluateAsync<bool>(
                    "bar => bar.scrollWidth <= bar.clientWidth + 1 && getComputedStyle(bar).overflowX !== 'auto'"));
                var input = await panel.Locator("input[type=search]").BoundingBoxAsync();
                var button = await panel.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm", Exact = true }).BoundingBoxAsync();
                Assert.Equal(input!.Y, button!.Y, 1);
                Assert.True(button.X + button.Width <= width);
            }
            if (fragment == "document-versions")
            {
                var download = panel.GetByRole(AriaRole.Link, new() { Name = "Tải", Exact = true }).First;
                await download.ScrollIntoViewIfNeededAsync();
                Assert.True(await download.EvaluateAsync<bool>(@"button => {
                    const box = button.getBoundingClientRect();
                    const hit = document.elementFromPoint(box.left + box.width / 2, box.top + box.height / 2);
                    return hit === button || button.contains(hit);
                }"));
                Assert.Contains($"/Documents/Download/{documentId}", await download.GetAttributeAsync("href"));
            }
        }
        await page.SetViewportSizeAsync(1280, 900);
        await page.GotoAsync(url + "?versionStatus=Draft&versionType=current&versionFile=no&versionKeyword=Current%20draft%20note&versionPage=2&approvalResult=rejected#document-versions");
        var versions = page.Locator("#document-versions");
        await Assertions.Expect(versions).ToBeVisibleAsync();
        Assert.Contains("Current draft note", await versions.Locator("tbody").InnerTextAsync());
        Assert.Contains("tổng 1 mục", await versions.Locator(".table-pagination").InnerTextAsync());
        await page.EvaluateAsync("() => window.documentHistoryPageToken = 'kept'");
        var beforeReset = await versions.Locator(".document-table-results").BoundingBoxAsync();
        var browserErrors = new List<string>();
        page.Console += (_, message) => { if (message.Type == "error") browserErrors.Add(message.Text); };
        await versions.GetByRole(AriaRole.Link, new() { Name = "Xóa lọc", Exact = true }).ClickAsync();
        await page.WaitForFunctionAsync("() => !document.querySelector('[data-document-tables]').hasAttribute('aria-busy')");
        Assert.True(await page.Locator(".document-table-error").CountAsync() == 0, string.Join("\n", browserErrors));
        await Assertions.Expect(versions.Locator(".table-pagination")).ToContainTextAsync("tổng 26 mục");
        Assert.Equal("kept", await page.EvaluateAsync<string>("() => window.documentHistoryPageToken"));
        var afterReset = await versions.Locator(".document-table-results").BoundingBoxAsync();
        Assert.Equal(beforeReset!.Height, afterReset!.Height, 1);
        Assert.Equal(beforeReset.Y, afterReset.Y, 1);
        Assert.DoesNotContain("versionStatus=", page.Url);
        Assert.DoesNotContain("versionPage=", page.Url);
        Assert.Contains("approvalResult=rejected", page.Url);
        Assert.Contains("tổng 26 mục", await versions.Locator(".table-pagination").InnerTextAsync());
        await versions.Locator("select[name=versionStatus]").SelectOptionAsync("Approved");
        await versions.Locator("select[name=versionType]").SelectOptionAsync("older");
        await versions.Locator("select[name=versionFile]").SelectOptionAsync("yes");
        await versions.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm", Exact = true }).ClickAsync();
        await page.WaitForURLAsync(address => address.Contains("versionStatus=Approved"));
        Assert.Equal("kept", await page.EvaluateAsync<string>("() => window.documentHistoryPageToken"));
        Assert.Equal("none", await versions.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm", Exact = true })
            .EvaluateAsync<string>("button => getComputedStyle(button).boxShadow"));
        await versions.Locator(".table-pagination").GetByRole(AriaRole.Link, new() { Name = "2", Exact = true }).ClickAsync();
        await page.WaitForURLAsync(address => address.Contains("versionPage=2"));
        await Assertions.Expect(versions.Locator(".table-pagination")).ToContainTextAsync("Hiển thị 21–25 trên tổng 25 mục");
        Assert.Contains("Hiển thị 21–25 trên tổng 25 mục", await versions.Locator(".table-pagination").InnerTextAsync());
        Assert.Contains("versionStatus=Approved", page.Url);
        await page.GotoAsync(url + "?approvalResult=pending&approvalStep=1&approvalRange=7#document-approvals");
        var approvals = page.Locator("#document-approvals");
        await Assertions.Expect(approvals).ToBeVisibleAsync();
        Assert.Contains("Recent submission", await approvals.Locator("tbody").InnerTextAsync());
        Assert.Contains("tổng 1 mục", await approvals.Locator(".table-pagination").InnerTextAsync());
        await page.GotoAsync(url + $"?auditType=download&auditActor={adminId}&auditRange=7#document-audit");
        var audits = page.Locator("#document-audit");
        await Assertions.Expect(audits).ToBeVisibleAsync();
        Assert.Contains("Recent download", await audits.Locator("tbody").InnerTextAsync());
        Assert.Contains("tổng 1 mục", await audits.Locator(".table-pagination").InnerTextAsync());
        await page.GotoAsync(url + $"?auditType=upload&auditActor={managerId}&auditRange=7#document-audit");
        await Assertions.Expect(audits).ToBeVisibleAsync();
        Assert.Contains("Không tìm thấy dữ liệu phù hợp.", await audits.Locator("tbody").InnerTextAsync());
        Assert.Equal(400, (await context.APIRequest.GetAsync(url + "?approvalRange=invalid")).Status);
        await using var workerContext = await fixture.Browser.NewContextAsync();
        var worker = await fixture.LoginAsync(workerContext, RoleNames.Worker);
        Assert.Equal(200, (await worker.GotoAsync(url + "?versionStatus=Draft#document-versions"))!.Status);
        await Assertions.Expect(worker.Locator("#document-versions")).ToBeVisibleAsync();
        Assert.Contains("Không tìm thấy dữ liệu phù hợp.", await worker.Locator("#document-versions tbody").InnerTextAsync());
    }

    [Fact]
    public async Task DocumentStatistics_TabsFilterBeforePagingAndKeepSmoothNavigation()
    {
        var marker = "STATS-" + Guid.NewGuid().ToString("N")[..8];
        await using (var db = fixture.OpenDb())
        {
            var admin = await db.Users.SingleAsync(user => user.Email == fixture.Emails[RoleNames.Admin]);
            var baseline = await db.ProjectDocuments.CountAsync(item => !item.IsArchived);
            var total = 100 + baseline * 10;
            var high = new Project { ProjectCode = "DEMO-" + marker, Name = marker + "-High" };
            var medium = new Project { ProjectCode = marker + "-M", Name = "[DEMO] " + marker + "-Medium" };
            var low = new Project { ProjectCode = marker + "-L", Name = marker + "-Low" };
            db.Projects.AddRange(high, medium, low);
            await db.SaveChangesAsync();
            for (var index = 0; index < total - baseline; index++)
            {
                var group = index < total / 2 ? 0 : index < total * 6 / 10 ? 1 : index < total * 69 / 100 ? 2 : 3;
                db.ProjectDocuments.Add(new ProjectDocument
                {
                    ProjectId = group == 0 ? high.Id : group == 1 ? medium.Id : group == 2 ? low.Id : fixture.ActiveId,
                    DocumentCode = $"{marker}-{index}", Title = marker, Category = $"{marker}-C{index % 25:D2}",
                    FileName = marker + ".txt", StoredFileName = marker + ".txt", ContentType = "text/plain",
                    UploadedById = admin.Id, CreatedByUserId = admin.Id,
                    UploadedAt = new DateTime(2026, group * 3 + 1, 15, 12, 0, 0, DateTimeKind.Utc),
                    ApprovalStatus = group == 0 ? DocumentApprovalStatus.Approved : group == 1
                        ? DocumentApprovalStatus.PendingApproval : group == 2 ? DocumentApprovalStatus.Draft : DocumentApprovalStatus.Rejected
                });
            }
            await db.SaveChangesAsync();
        }
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, RoleNames.Admin);
        var url = fixture.BaseUrl + "/Documents/Statistics";
        await page.GotoAsync(url + $"?categoryKeyword={marker}&categoryPage=2&projectKeyword={marker}&projectConcentration=high#statistics-project");
        var projects = page.Locator("#statistics-project");
        await Assertions.Expect(projects).ToBeVisibleAsync();
        await Assertions.Expect(projects.Locator("tbody")).ToContainTextAsync(marker + "-High");
        Assert.Equal(1, await projects.Locator("tbody tr").CountAsync());
        Assert.Equal(0, await page.Locator(".display-6").CountAsync());
        await page.EvaluateAsync("() => window.statisticsPageToken = 'kept'");
        var before = await projects.Locator(".document-table-results").BoundingBoxAsync();
        foreach (var (filter, name) in new[] { ("medium", "-Medium"), ("low", "-Low") })
        {
            await projects.Locator("select[name=projectConcentration]").SelectOptionAsync(filter);
            await projects.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm", Exact = true }).ClickAsync();
            await page.WaitForURLAsync(address => address.Contains("projectConcentration=" + filter));
            Assert.Equal(1, await projects.Locator("tbody tr").CountAsync());
            Assert.Contains(marker + name, await projects.Locator("tbody").InnerTextAsync());
            Assert.Contains("categoryPage=2", page.Url);
            Assert.Equal("kept", await page.EvaluateAsync<string>("() => window.statisticsPageToken"));
            var after = await projects.Locator(".document-table-results").BoundingBoxAsync();
            Assert.Equal(before!.Height, after!.Height, 1);
            Assert.Equal(before.Y, after.Y, 1);
        }
        await projects.GetByRole(AriaRole.Link, new() { Name = "Xóa lọc", Exact = true }).ClickAsync();
        await page.WaitForURLAsync(address => !address.Contains("projectConcentration="));
        Assert.DoesNotContain("projectKeyword=", page.Url);
        Assert.Contains("categoryPage=2", page.Url);
        await projects.Locator("select[name=projectGroup]").SelectOptionAsync("demo");
        await projects.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm", Exact = true }).ClickAsync();
        await page.WaitForURLAsync(address => address.Contains("projectGroup=demo"));
        Assert.Equal(2, await projects.Locator("tbody tr").CountAsync());
        Assert.DoesNotContain(marker + "-Low", await projects.Locator("tbody").InnerTextAsync());
        await page.GetByRole(AriaRole.Tab, new() { Name = "Theo danh mục", Exact = true }).ClickAsync();
        var categories = page.Locator("#statistics-category");
        await Assertions.Expect(categories.Locator(".table-pagination")).ToContainTextAsync("21–25 trên tổng 25 mục");
        await categories.Locator(".table-pagination").GetByRole(AriaRole.Link, new() { Name = "1", Exact = true }).ClickAsync();
        await page.WaitForURLAsync(address => address.Contains("categoryPage=1"));
        Assert.Equal(20, await categories.Locator("tbody tr").CountAsync());
        Assert.Contains("projectGroup=demo", page.Url);
        var category = marker + "-C00";
        await categories.Locator("select[name=categoryType]").SelectOptionAsync(category);
        await categories.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm", Exact = true }).ClickAsync();
        await Assertions.Expect(categories.Locator(".table-pagination")).ToContainTextAsync("tổng 1 mục");
        Assert.Contains(category, await categories.Locator("tbody").InnerTextAsync());
        await page.GetByRole(AriaRole.Tab, new() { Name = "Theo tháng tải lên", Exact = true }).ClickAsync();
        var months = page.Locator("#statistics-month");
        await months.Locator("select[name=monthYear]").SelectOptionAsync("2026");
        await months.Locator("select[name=monthQuarter]").SelectOptionAsync("2");
        await months.Locator("select[name=monthCount]").SelectOptionAsync("5");
        await months.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm", Exact = true }).ClickAsync();
        await page.WaitForURLAsync(address => address.Contains("monthQuarter=2"));
        Assert.Equal(1, await months.Locator("tbody tr").CountAsync());
        Assert.Contains("2026-04", await months.Locator("tbody").InnerTextAsync());
        await page.ReloadAsync();
        await Assertions.Expect(months).ToBeVisibleAsync();
        await page.GetByRole(AriaRole.Tab, new() { Name = "Theo trạng thái", Exact = true }).ClickAsync();
        var statuses = page.Locator("#statistics-status");
        await statuses.Locator("select[name=statusGroup]").SelectOptionAsync("approved");
        await statuses.Locator("select[name=statusCount]").SelectOptionAsync("10");
        await statuses.Locator("select[name=statusShare]").SelectOptionAsync("positive");
        await statuses.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm", Exact = true }).ClickAsync();
        await page.WaitForURLAsync(address => address.Contains("statusGroup=approved"));
        Assert.Equal(1, await statuses.Locator("tbody tr").CountAsync());
        Assert.Contains("Đã phê duyệt", await statuses.Locator("tbody").InnerTextAsync());
        await statuses.Locator("input[type=search]").FillAsync("not-found");
        await statuses.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm", Exact = true }).ClickAsync();
        await Assertions.Expect(statuses.Locator("tbody")).ToContainTextAsync("Không tìm thấy dữ liệu phù hợp.");
        await statuses.GetByRole(AriaRole.Link, new() { Name = "Xóa lọc", Exact = true }).ClickAsync();
        await page.WaitForURLAsync(address => !address.Contains("statusGroup="));
        await Assertions.Expect(statuses.GetByRole(AriaRole.Link, new() { Name = "Xóa lọc", Exact = true })).ToHaveCountAsync(0);
        Assert.Contains("monthQuarter=2", page.Url);
        Assert.Equal(400, (await context.APIRequest.GetAsync(url + "?projectConcentration=invalid")).Status);
        foreach (var width in new[] { 1280, 1024, 768 })
        {
            await page.SetViewportSizeAsync(width, 900);
            foreach (var id in new[] { "status", "category", "month", "project" })
            {
                await page.Locator($"[data-bs-target='#statistics-{id}']").ClickAsync();
                var panel = page.Locator("#statistics-" + id);
                await Assertions.Expect(panel.Locator("select:visible")).ToHaveCountAsync(3);
                Assert.True(await panel.Locator(".table-search-bar").EvaluateAsync<bool>("bar => bar.scrollWidth <= bar.clientWidth + 1"));
                Assert.Equal("none", await panel.EvaluateAsync<string>("panel => getComputedStyle(panel).outlineStyle"));
            }
        }
        foreach (var (label, contentType, signature) in new[]
        {
            ("Xuất Excel", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "PK"),
            ("Xuất PDF", "application/pdf", "%PDF")
        })
        {
            var href = await page.GetByRole(AriaRole.Link, new() { Name = label, Exact = true }).GetAttributeAsync("href");
            var response = await context.APIRequest.GetAsync(fixture.BaseUrl + href);
            Assert.Equal(200, response.Status);
            Assert.Contains(contentType, response.Headers["content-type"]);
            Assert.StartsWith(signature, System.Text.Encoding.ASCII.GetString(await response.BodyAsync()));
        }
        await page.RouteAsync("**/Documents/Statistics?*", route => route.AbortAsync());
        var active = page.Locator("#statistics-project");
        await active.Locator("input[type=search]").FillAsync("failed-request");
        await active.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm", Exact = true }).ClickAsync();
        await Assertions.Expect(page.Locator(".document-table-error")).ToContainTextAsync("Không thể tải dữ liệu.");
        Assert.True(await active.IsVisibleAsync());
    }

    [Fact]
    public async Task ContractHistory_SubtabsKeepIndependentSearchAndPagination()
    {
        var marker = "HISTORY-" + Guid.NewGuid().ToString("N")[..8];
        int contractId;
        await using (var db = fixture.OpenDb())
        {
            var admin = await db.Users.SingleAsync(user => user.Email == fixture.Emails[RoleNames.Admin]);
            var contract = new Contract
            {
                ContractNumber = marker, Title = marker,
#pragma warning disable CS0618
                ProjectId = fixture.ActiveId,
#pragma warning restore CS0618
                ContractProjects = [new ContractProject { ProjectId = fixture.ActiveId }]
            };
            for (var index = 0; index < 25; index++)
            {
                contract.ValueHistories.Add(new ContractValueHistory { RecordedById = admin.Id, Note = marker + "-value" });
                contract.AuditLogs.Add(new ContractAuditLog { PerformedById = admin.Id, Action = "Update", Comment = marker + "-audit" });
            }
            db.Contracts.Add(contract);
            await db.SaveChangesAsync();
            contractId = contract.Id;
        }

        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, RoleNames.Admin);
        await page.GotoAsync($"{fixture.BaseUrl}/Contracts/Details/{contractId}?valueHistoryKeyword={marker}&valueHistoryPage=2&auditKeyword={marker}&auditPage=2#history-audits");
        var valuePanel = page.Locator("#history-values");
        var auditPanel = page.Locator("#history-audits");
        await auditPanel.WaitForAsync(new() { State = WaitForSelectorState.Visible });
        Assert.False(await valuePanel.IsVisibleAsync());
        Assert.Contains("Hiển thị 21–25 trên tổng 25 mục", await auditPanel.Locator(".table-pagination").InnerTextAsync());

        var auditSearch = auditPanel.Locator("input[type=search]");
        await auditSearch.FillAsync(marker + "-audit");
        await auditSearch.PressAsync("Enter");
        await auditPanel.WaitForAsync(new() { State = WaitForSelectorState.Visible });
        Assert.EndsWith("#history-audits", page.Url);
        Assert.DoesNotContain("auditPage=2", page.Url);
        Assert.Contains("valueHistoryPage=2", page.Url);
        Assert.Contains("valueHistoryKeyword=" + marker, page.Url);
        await auditPanel.Locator(".table-pagination").GetByRole(AriaRole.Link, new() { Name = "2", Exact = true }).ClickAsync();
        await auditPanel.WaitForAsync(new() { State = WaitForSelectorState.Visible });
        Assert.Contains("Hiển thị 21–25 trên tổng 25 mục", await auditPanel.Locator(".table-pagination").InnerTextAsync());
        Assert.Contains("valueHistoryPage=2", page.Url);

        await page.GetByRole(AriaRole.Tab, new() { Name = "Lịch sử biến động giá trị" }).ClickAsync();
        Assert.Contains("Hiển thị 21–25 trên tổng 25 mục", await valuePanel.Locator(".table-pagination").InnerTextAsync());
        await valuePanel.Locator("input[type=search]").FillAsync("not-found");
        await valuePanel.Locator("input[type=search]").PressAsync("Enter");
        await valuePanel.WaitForAsync(new() { State = WaitForSelectorState.Visible });
        Assert.EndsWith("#history-values", page.Url);
        Assert.Contains("auditPage=2", page.Url);
        Assert.Contains("auditKeyword=" + marker, page.Url);
        Assert.DoesNotContain("valueHistoryPage=2", page.Url);
        Assert.Contains("Không tìm thấy dữ liệu phù hợp.", await valuePanel.Locator("tbody").InnerTextAsync());
        await page.ReloadAsync();
        Assert.True(await valuePanel.IsVisibleAsync());
        Assert.False(await auditPanel.IsVisibleAsync());
        await page.GetByRole(AriaRole.Tab, new() { Name = "Nhật ký kiểm toán (Audit)" }).ClickAsync();
        await auditPanel.Locator("input[type=search]").FillAsync("not-found-audit");
        await auditPanel.Locator("input[type=search]").PressAsync("Enter");
        await auditPanel.WaitForAsync(new() { State = WaitForSelectorState.Visible });
        Assert.EndsWith("#history-audits", page.Url);
        Assert.Contains("valueHistoryKeyword=not-found", page.Url);
        Assert.Contains("Không tìm thấy dữ liệu phù hợp.", await auditPanel.Locator("tbody").InnerTextAsync());
    }

    [Fact]
    public async Task ContractDetails_FiltersApplyBeforePaginationAndResetIndependently()
    {
        int contractId;
        string actorId;
        var marker = "FILTER-" + Guid.NewGuid().ToString("N")[..8];
        await using (var db = fixture.OpenDb())
        {
            var admin = await db.Users.SingleAsync(user => user.Email == fixture.Emails[RoleNames.Admin]);
            actorId = admin.Id;
            var contract = new Contract
            {
                ContractNumber = marker,
#pragma warning disable CS0618
                ProjectId = fixture.ActiveId,
#pragma warning restore CS0618
                ContractProjects = [new ContractProject { ProjectId = fixture.ActiveId }]
            };
            for (var index = 0; index < 25; index++)
            {
                contract.Amendments.Add(new ContractAmendment
                {
                    AmendmentNumber = $"{marker}-{index}", Title = marker, ChangeDescription = "Existing draft",
                    CreatedById = admin.Id, ValueAdjustment = 10, EffectiveDate = DateTime.UtcNow
                });
                contract.ValueHistories.Add(new ContractValueHistory
                {
                    RecordedById = admin.Id, AdjustmentAmount = 10, RecordedAt = DateTime.UtcNow.AddDays(-100), Note = "Older increase"
                });
                contract.AuditLogs.Add(new ContractAuditLog
                {
                    PerformedById = admin.Id, Action = "Update", PerformedAt = DateTime.UtcNow.AddDays(-100)
                });
            }
            contract.Amendments.Add(new ContractAmendment
            {
                AmendmentNumber = marker + "-approved", Title = "Approved decrease", ChangeDescription = "Approved change",
                CreatedById = admin.Id, ApprovalStatus = AmendmentApprovalStatus.Approved,
                ValueAdjustment = -10, EffectiveDate = DateTime.UtcNow, NewExpirationDate = DateTime.UtcNow.AddMonths(1)
            });
            contract.ValueHistories.Add(new ContractValueHistory
            {
                RecordedById = admin.Id, AdjustmentAmount = -10, Note = "Recent decrease"
            });
            contract.AuditLogs.Add(new ContractAuditLog
            {
                PerformedById = admin.Id, Action = "Approve", Comment = "Recent approval"
            });
            contract.Documents.Add(new ProjectDocument
            {
                DocumentCode = marker, Title = "Approved evidence", FileName = marker + ".pdf",
                StoredFileName = marker + ".pdf", ContentType = "application/pdf", Category = "Evidence",
                ApprovalStatus = DocumentApprovalStatus.Approved, UploadedById = admin.Id, CreatedByUserId = admin.Id
            });
            contract.Documents.Add(new ProjectDocument
            {
                DocumentCode = marker + "-old", Title = "Archived draft", FileName = marker + "-old.pdf",
                StoredFileName = marker + "-old.pdf", ContentType = "application/pdf", Category = "Other",
                IsArchived = true, UploadedById = admin.Id, CreatedByUserId = admin.Id
            });
            db.Contracts.Add(contract);
            await db.SaveChangesAsync();
            contractId = contract.Id;
        }
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, RoleNames.Admin);
        var url = $"{fixture.BaseUrl}/Contracts/Details/{contractId}";
        foreach (var fragment in new[] { "amendments", "documents", "history-values", "history-audits" })
        {
            await page.GotoAsync(url + "#" + fragment);
            var panel = page.Locator("#" + fragment);
            await Assertions.Expect(panel).ToBeVisibleAsync();
            var advanced = panel.Locator("[data-contract-advanced]");
            var search = panel.Locator("input[type=search]");
            var reset = panel.GetByRole(AriaRole.Link, new() { Name = "Xóa lọc", Exact = true });
            await Assertions.Expect(advanced).ToBeVisibleAsync();
            await Assertions.Expect(advanced.Locator("select:visible")).ToHaveCountAsync(3);
            Assert.False(await reset.IsVisibleAsync());
            await search.FillAsync(marker);
            await Assertions.Expect(reset).ToBeVisibleAsync();
            await panel.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm", Exact = true }).ClickAsync();
            await Assertions.Expect(advanced).ToBeVisibleAsync();
            await Assertions.Expect(advanced.Locator("select:visible")).ToHaveCountAsync(3);
            Assert.True(await advanced.Locator("select").EvaluateAllAsync<bool>(
                "filters => filters.every(filter => filter.options[0].textContent.trim() === 'Tất cả')"));
            await page.ReloadAsync();
            await Assertions.Expect(advanced).ToBeVisibleAsync();
            foreach (var width in new[] { 1280, 1024, 768 })
            {
                await page.SetViewportSizeAsync(width, 900);
                var advancedBox = await advanced.BoundingBoxAsync();
                var inputBox = await search.BoundingBoxAsync();
                var submitBox = await panel.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm", Exact = true }).BoundingBoxAsync();
                var resetBox = await reset.BoundingBoxAsync();
                Assert.True(advancedBox!.Y + advancedBox.Height <= inputBox!.Y);
                Assert.Equal(inputBox.Y, submitBox!.Y, 1);
                Assert.Equal(submitBox.Y, resetBox!.Y, 1);
                Assert.True(resetBox.X + resetBox.Width <= width);
                Assert.True(await panel.Locator(".table-search-bar .btn").EvaluateAllAsync<bool>(
                    "buttons => buttons.every(button => button.scrollWidth <= button.clientWidth)"));
                Assert.True(await panel.Locator(".table-search-bar").EvaluateAsync<bool>(
                    "form => form.scrollWidth <= form.clientWidth + 1"));
                Assert.True(await advanced.Locator("select").EvaluateAllAsync<bool>(@"filters => {
                    const form = filters[0].closest('form').getBoundingClientRect();
                    const boxes = filters.map(filter => filter.getBoundingClientRect());
                    return boxes.every(box => box.left >= form.left && box.right <= form.right + 1) &&
                        Math.max(...boxes.map(box => box.width)) - Math.min(...boxes.map(box => box.width)) <= 1;
                }"));
                var clippedOptions = await advanced.Locator("select").EvaluateAllAsync<string[]>(@"filters => {
                    const context = document.createElement('canvas').getContext('2d');
                    return filters.flatMap(filter => {
                        const style = getComputedStyle(filter);
                        context.font = style.font;
                        const available = filter.clientWidth - parseFloat(style.paddingLeft) - parseFloat(style.paddingRight);
                        return [...filter.options].map(option => option.textContent.trim())
                            .filter(text => context.measureText(text).width > available)
                            .map(text => `${filter.name}: ${text} (${context.measureText(text).width} > ${available})`);
                    });
                }");
                Assert.True(clippedOptions.Length == 0, $"{fragment} at {width}px: {string.Join("; ", clippedOptions)}");
            }
            await page.SetViewportSizeAsync(1280, 900);
            await reset.ClickAsync();
            await Assertions.Expect(panel).ToBeVisibleAsync();
            await Assertions.Expect(advanced).ToBeVisibleAsync();
            await Assertions.Expect(advanced.Locator("select:visible")).ToHaveCountAsync(3);
            Assert.True(await advanced.Locator("select").EvaluateAllAsync<bool>("filters => filters.every(filter => filter.value === '')"));
            Assert.Equal("", await search.InputValueAsync());
            Assert.False(await reset.IsVisibleAsync());
        }
        await page.GotoAsync(url + "?amendmentStatus=Approved&amendmentAdjustment=decrease&amendmentExpiration=yes&amendmentPage=2&documentKeyword=" + marker + "#amendments");
        var amendments = page.Locator("#amendments");
        await Assertions.Expect(amendments).ToBeVisibleAsync();
        Assert.Contains("Approved decrease", await amendments.Locator("tbody").InnerTextAsync());
        Assert.Contains("tổng 1 mục", await amendments.Locator(".table-pagination").InnerTextAsync());
        await amendments.GetByRole(AriaRole.Link, new() { Name = "Xóa lọc", Exact = true }).ClickAsync();
        await Assertions.Expect(amendments).ToBeVisibleAsync();
        Assert.DoesNotContain("amendmentStatus=", page.Url);
        Assert.DoesNotContain("amendmentPage=", page.Url);
        Assert.Contains("documentKeyword=" + marker, page.Url);
        Assert.Contains("tổng 26 mục", await amendments.Locator(".table-pagination").InnerTextAsync());
        await Assertions.Expect(amendments.Locator("[data-contract-advanced]")).ToBeVisibleAsync();
        Assert.False(await amendments.GetByRole(AriaRole.Link, new() { Name = "Xóa lọc", Exact = true }).IsVisibleAsync());
        await amendments.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm", Exact = true }).ClickAsync();
        await Assertions.Expect(amendments.Locator("[data-contract-advanced]")).ToBeVisibleAsync();
        await amendments.Locator("select[name=amendmentAdjustment]").SelectOptionAsync("increase");
        await amendments.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm", Exact = true }).ClickAsync();
        await Assertions.Expect(amendments).ToBeVisibleAsync();
        Assert.Contains("tổng 25 mục", await amendments.Locator(".table-pagination").InnerTextAsync());
        await amendments.Locator(".table-pagination").GetByRole(AriaRole.Link, new() { Name = "2", Exact = true }).ClickAsync();
        await Assertions.Expect(amendments).ToBeVisibleAsync();
        Assert.Contains("amendmentAdjustment=increase", page.Url);
        Assert.Contains("Hiển thị 21–25", await amendments.Locator(".table-pagination").InnerTextAsync());

        await page.GotoAsync(url + "?documentKeyword=" + marker + "&documentCategory=Evidence&documentStatus=Approved&documentEffect=current#documents");
        var documents = page.Locator("#documents");
        await Assertions.Expect(documents).ToBeVisibleAsync();
        Assert.Contains("Approved evidence", await documents.Locator("tbody").InnerTextAsync());
        Assert.DoesNotContain("Archived draft", await documents.Locator("tbody").InnerTextAsync());
        await page.GotoAsync(url + "?valueHistoryAdjustment=decrease&valueHistoryRange=7&valueHistoryActor=" + actorId + "#history-values");
        var values = page.Locator("#history-values");
        await Assertions.Expect(values).ToBeVisibleAsync();
        Assert.Contains("Recent decrease", await values.Locator("tbody").InnerTextAsync());
        Assert.Contains("tổng 1 mục", await values.Locator(".table-pagination").InnerTextAsync());
        await page.GotoAsync(url + "?auditAction=Approve&auditRange=7&auditActor=" + actorId + "#history-audits");
        var audits = page.Locator("#history-audits");
        await Assertions.Expect(audits).ToBeVisibleAsync();
        Assert.Contains("Recent approval", await audits.Locator("tbody").InnerTextAsync());
        Assert.Contains("tổng 1 mục", await audits.Locator(".table-pagination").InnerTextAsync());
        Assert.Equal(400, (await context.APIRequest.GetAsync(url + "?auditRange=invalid")).Status);
    }

    [Theory]
    [InlineData("/Projects")]
    [InlineData("/Tasks")]
    [InlineData("/Contracts")]
    [InlineData("/Documents")]
    [InlineData("/Documents/Categories")]
    [InlineData("/Progress")]
    [InlineData("/ConstructionLogs")]
    [InlineData("/Employees")]
    [InlineData("/Departments")]
    [InlineData("/Equipment/Groups")]
    [InlineData("/Teams")]
    [InlineData("/Wbs")]
    [InlineData("/Cost")]
    [InlineData("/Budget")]
    [InlineData("/Handover")]
    [InlineData("/ProgressSnapshot")]
    [InlineData("/QualitySnapshot")]
    [InlineData("/ResourceSnapshot")]
    [InlineData("/CostSnapshot")]
    public async Task ListPages_RenderSearchAboveDataAndPaginationBelow(string path)
    {
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, RoleNames.Admin);
        var response = await page.GotoAsync(fixture.BaseUrl + path);
        Assert.Equal(200, response!.Status);
        Assert.Equal(1, await page.Locator(".table-search-bar input[type=search]").CountAsync());
        Assert.Equal(1, await page.Locator(".table-pagination .pagination .active").CountAsync());
        Assert.True(await page.Locator("main").EvaluateAsync<bool>(@"main => {
            const search = main.querySelector('.table-search-bar');
            const pagination = main.querySelector('.table-pagination');
            const data = main.querySelector('table, section[data-team-id], section.card');
            const before = (a, b) => !!(a.compareDocumentPosition(b) & Node.DOCUMENT_POSITION_FOLLOWING);
            return before(search, pagination) && (!data || (before(search, data) && before(data, pagination)));
        }"));
    }

    [Theory]
    [InlineData("/Tasks", "select[name=ProjectId]")]
    [InlineData("/Progress", "select[name=Status]")]
    [InlineData("/ConstructionLogs", "select[name='Filter.ProjectId']")]
    [InlineData("/Documents", "select[name=ApprovalStatus]")]
    [InlineData("/Employees", "select[name=isActive]")]
    [InlineData("/Teams", "select[name=isActive]")]
    [InlineData("/Quality#quality-rfi", "#quality-rfi select[name=ProjectId]")]
    public async Task CustomFilters_AreInSearchBarAndApplyOnlyOnSubmit(string path, string selector)
    {
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, RoleNames.Admin);
        await page.SetViewportSizeAsync(375, 900);
        await page.GotoAsync(fixture.BaseUrl + path);
        var filter = page.Locator(selector);
        var bar = filter.Locator("xpath=ancestor::div[contains(concat(' ', normalize-space(@class), ' '), ' table-search-bar ')]");
        Assert.Equal(1, await bar.CountAsync());
        var value = await filter.Locator("option").EvaluateAllAsync<string>(
            "options => options.find(option => option.value && !option.disabled).value");
        var originalUrl = page.Url;
        await filter.SelectOptionAsync(value);
        await page.WaitForTimeoutAsync(250);
        Assert.Equal(originalUrl, page.Url);
        await bar.Locator("input[type=search]").FillAsync("no-such-item");
        await bar.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await page.Locator(selector).Locator("xpath=ancestor::div[contains(concat(' ', normalize-space(@class), ' '), ' table-search-bar ')]")
            .Locator(".table-search-reset").WaitForAsync();
        Assert.Equal(value, await page.Locator(selector).InputValueAsync());
        bar = page.Locator(selector).Locator("xpath=ancestor::div[contains(concat(' ', normalize-space(@class), ' '), ' table-search-bar ')]");
        Assert.True(await bar.EvaluateAsync<bool>(@"bar => {
            const search = bar.querySelector('input[type=search]').getBoundingClientRect();
            const filter = bar.querySelector('select').getBoundingClientRect();
            const submit = bar.querySelector('button[type=submit]').getBoundingClientRect();
            const reset = bar.querySelector('.table-search-reset').getBoundingClientRect();
            if (bar.classList.contains('table-search-bar-multifilter') || bar.classList.contains('quality-search-bar'))
                return search.right <= submit.left && submit.right <= reset.left &&
                    Math.abs(search.top - submit.top) < 2 && Math.abs(search.top - reset.top) < 2 &&
                    filter.top <= search.top && bar.scrollWidth <= bar.clientWidth + 1;
            return search.right <= filter.left && filter.right <= submit.left && submit.right <= reset.left &&
                Math.abs(search.top - filter.top) < 2 && Math.abs(search.top - submit.top) < 2 &&
                Math.abs(search.top - reset.top) < 2;
        }"));
        await bar.GetByRole(AriaRole.Link, new() { Name = "Xóa lọc" }).ClickAsync();
        await page.WaitForFunctionAsync("selector => document.querySelector(selector)?.value === ''", selector);
        Assert.Equal("", await page.Locator(selector).InputValueAsync());
        Assert.Equal("", await page.Locator(selector).Locator("xpath=ancestor::div[contains(concat(' ', normalize-space(@class), ' '), ' table-search-bar ')]")
            .Locator("input[type=search]").InputValueAsync());
        if (path.Contains('#')) Assert.EndsWith("#quality-rfi", page.Url);
    }

    [Fact]
    public async Task SearchAndPaging_KeepFiltersAndResetPage()
    {
        await using (var db = fixture.OpenDb())
        {
            for (var i = 0; i < 25; i++)
                db.Projects.Add(new Project { ProjectCode = $"PAG-UI-{i:00}", Name = "DỰ ÁN phân trang" });
            await db.SaveChangesAsync();
        }

        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, RoleNames.Admin);
        await page.GotoAsync(fixture.BaseUrl + "/Projects?keyword=d%E1%BB%B1%20%C3%A1n%20ph%C3%A2n%20trang&page=2");
        Assert.Contains("Hiển thị 21–25 trên tổng 25", await page.Locator(".table-pagination").InnerTextAsync());
        await page.Locator(".table-search-bar input[type=search]").FillAsync("không khớp");
        await page.Locator(".table-search-bar button[type=submit]").ClickAsync();
        Assert.Contains("Không tìm thấy dữ liệu phù hợp", await page.Locator("tbody").InnerTextAsync());
        Assert.DoesNotContain("page=2", page.Url);
        await page.Locator(".table-search-bar a").Filter(new() { HasText = "Xóa lọc" }).ClickAsync();
        Assert.True(await page.Locator("tbody tr").CountAsync() > 0);

        await page.GotoAsync(fixture.BaseUrl + $"/ConstructionLogs?ProjectId={fixture.ActiveId}&Search=abc");
        var search = page.Locator(".table-search-bar");
        Assert.Equal(fixture.ActiveId.ToString(), await page.Locator("select[name='Filter.ProjectId']").InputValueAsync());
        Assert.Equal("abc", await search.Locator("input[name='Filter.Search']").InputValueAsync());
        await search.Locator("button[type=submit]").ClickAsync();
        Assert.Contains("Filter.ProjectId=", page.Url);
        Assert.Contains("Filter.Search=abc", page.Url);
    }

    [Fact]
    public async Task ProjectFilters_CombineSearchStatusAndManager_PreservePagingAndScope()
    {
        var marker = "FILTER-" + Guid.NewGuid().ToString("N")[..8];
        string managerId;
        string otherManagerId;
        await using (var db = fixture.OpenDb())
        {
            managerId = (await db.Users.SingleAsync(user => user.Email == fixture.Emails["Project Manager"])).Id;
            otherManagerId = (await db.Users.SingleAsync(user => user.Email == fixture.Emails["Project Director"])).Id;
            var workerId = (await db.Users.SingleAsync(user => user.Email == fixture.Emails["Worker"])).Id;
            for (var index = 0; index < 23; index++)
            {
                var project = new Project { ProjectCode = $"{marker}-{index:D2}", Name = marker,
                    Status = ProjectStatus.InProgress, ProjectManagerId = managerId };
                if (index == 0) project.Members.Add(new ProjectMember { UserId = workerId, IsActive = true });
                db.Projects.Add(project);
            }
            db.Projects.AddRange(
                new Project { ProjectCode = marker + "-done", Name = marker, Status = ProjectStatus.Completed, ProjectManagerId = managerId },
                new Project { ProjectCode = marker + "-unassigned", Name = marker, Status = ProjectStatus.Completed },
                new Project { ProjectCode = marker + "-other", Name = marker, Status = ProjectStatus.Completed, ProjectManagerId = otherManagerId });
            await db.SaveChangesAsync();
        }

        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, RoleNames.Admin);
        await page.GotoAsync($"{fixture.BaseUrl}/Projects?keyword={marker}&page=2");
        var search = page.Locator(".table-search-bar input[type=search]");
        var status = page.Locator(".table-search-bar select[name=status]");
        var manager = page.Locator(".table-search-bar select[name=manager]");
        foreach (var width in new[] { 375, 1440 })
        {
            await page.SetViewportSizeAsync(width, 900);
            Assert.True(await page.Locator(".table-search-bar").EvaluateAsync<bool>(@"bar => {
                const controls = [...bar.querySelectorAll('.table-search-actions input[type=search], .table-search-actions button[type=submit], .table-search-actions .table-search-reset')];
                const rects = controls.map(control => control.getBoundingClientRect());
                const reset = getComputedStyle(controls.at(-1));
                return rects.every(rect => Math.abs(rect.top - rects[0].top) < 2) &&
                    rects.every((rect, index) => !index || rect.left >= rects[index - 1].right) &&
                    controls.length === 3 && bar.scrollWidth <= bar.clientWidth + 1 &&
                    reset.color === 'rgb(255, 255, 255)' && reset.backgroundColor !== 'rgba(0, 0, 0, 0)';
            }"));
        }
        Assert.Equal("Tìm theo mã dự án, tên dự án, quản lý dự án...", await search.GetAttributeAsync("placeholder"));
        await status.SelectOptionAsync("InProgress");
        await page.WaitForTimeoutAsync(250);
        Assert.Contains("page=2", page.Url);
        await page.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("status=InProgress"));
        Assert.DoesNotContain("page=2", page.Url);
        Assert.Contains("trên tổng 23 mục", await page.Locator(".table-pagination").InnerTextAsync());
        await manager.SelectOptionAsync("id:" + managerId);
        await page.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("manager="));
        Assert.Equal("id:" + managerId, await manager.InputValueAsync());
        await page.Locator(".table-pagination").GetByRole(AriaRole.Link, new() { Name = "2", Exact = true }).ClickAsync();
        Assert.Contains("Hiển thị 21–23 trên tổng 23 mục", await page.Locator(".table-pagination").InnerTextAsync());
        Assert.Equal("InProgress", await status.InputValueAsync());
        Assert.Equal("id:" + managerId, await manager.InputValueAsync());
        Assert.Equal(marker, await search.InputValueAsync());
        await search.FillAsync(marker + "-00");
        await search.PressAsync("Enter");
        Assert.DoesNotContain("page=2", page.Url);
        Assert.Contains("trên tổng 1 mục", await page.Locator(".table-pagination").InnerTextAsync());
        await status.SelectOptionAsync("Completed");
        await page.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("status=Completed"));
        Assert.Contains("Không tìm thấy dữ liệu phù hợp", await page.Locator("tbody").InnerTextAsync());
        await manager.SelectOptionAsync("unassigned");
        await page.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("manager=unassigned"));
        await search.FillAsync(marker);
        await search.PressAsync("Enter");
        Assert.Contains(marker + "-unassigned", await page.Locator("tbody").InnerTextAsync());
        Assert.Contains("trên tổng 1 mục", await page.Locator(".table-pagination").InnerTextAsync());
        await page.GetByRole(AriaRole.Link, new() { Name = "Xóa lọc", Exact = true }).ClickAsync();
        Assert.Equal("", await search.InputValueAsync());
        Assert.Equal("", await status.InputValueAsync());
        Assert.Equal("", await manager.InputValueAsync());
        Assert.Equal(0, await page.GetByRole(AriaRole.Link, new() { Name = "Xóa lọc", Exact = true }).CountAsync());

        await using var workerContext = await fixture.Browser.NewContextAsync();
        var worker = await fixture.LoginAsync(workerContext, RoleNames.Worker);
        await worker.GotoAsync(fixture.BaseUrl + "/Projects");
        var options = worker.Locator(".table-search-bar select[name=manager]");
        Assert.Equal(1, await options.Locator($"option[value='id:{managerId}']").CountAsync());
        Assert.Equal(0, await options.Locator($"option[value='id:{otherManagerId}']").CountAsync());
    }

    [Fact]
    public async Task ContractFilters_CombineAndPersistAcrossPagesAndReset()
    {
        var marker = "CF-" + Guid.NewGuid().ToString("N")[..8];
        await using (var db = fixture.OpenDb())
        {
            for (var index = 0; index < 23; index++)
                db.Contracts.Add(new Contract
                {
                    ContractNumber = $"{marker}-{index:D2}", Title = marker, ClientName = marker,
#pragma warning disable CS0618
                    ProjectId = fixture.ActiveId,
#pragma warning restore CS0618
                    ContractProjects = [new ContractProject { ProjectId = fixture.ActiveId }],
                    Status = ContractStatus.InProgress, ContractType = ContractType.Construction,
                    CurrentValue = 500_000_000m, EffectiveDate = new DateTime(2023, 1, 1),
                    IsArchived = index == 22
                });
            await db.SaveChangesAsync();
        }

        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, RoleNames.Admin);
        await page.GotoAsync($"{fixture.BaseUrl}/Contracts?keyword={marker}&projectId={fixture.ActiveId}&status=2&contractType=0&valueRange=From500MillionTo2Billion&effectiveYear=2023&page=2");
        var bar = page.Locator(".table-search-bar");
        Assert.Equal(1, await bar.Locator("input[type=search]").CountAsync());
        Assert.Equal("Tìm theo số hợp đồng, tên/mã dự án, đối tác...", await bar.Locator("input[type=search]").GetAttributeAsync("placeholder"));
        Assert.Equal(5, await bar.Locator("select").CountAsync());
        Assert.Contains("Hiển thị 21–22 trên tổng 22 mục", await page.Locator(".table-pagination").InnerTextAsync());
        Assert.True(await bar.Locator("select[name=contractType]").EvaluateAsync<bool>("el => el.getBoundingClientRect().width >= 185"));
        await bar.Locator("input[name=showArchived]").CheckAsync();
        Assert.Contains("page=2", page.Url);
        await bar.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("showArchived=true"));
        Assert.DoesNotContain("page=2", page.Url);
        Assert.Contains("trên tổng 23 mục", await page.Locator(".table-pagination").InnerTextAsync());
        await page.Locator(".table-pagination").GetByRole(AriaRole.Link, new() { Name = "2", Exact = true }).ClickAsync();
        Assert.Contains("Hiển thị 21–23 trên tổng 23 mục", await page.Locator(".table-pagination").InnerTextAsync());
        Assert.Equal(marker, await bar.Locator("input[type=search]").InputValueAsync());
        Assert.Equal(fixture.ActiveId.ToString(), await bar.Locator("select[name=projectId]").InputValueAsync());
        Assert.Equal("2", await bar.Locator("select[name=status]").InputValueAsync());
        Assert.Equal("0", await bar.Locator("select[name=contractType]").InputValueAsync());
        Assert.Equal("From500MillionTo2Billion", await bar.Locator("select[name=valueRange]").InputValueAsync());
        Assert.Equal("2023", await bar.Locator("select[name=effectiveYear]").InputValueAsync());
        Assert.True(await bar.Locator("input[name=showArchived]").IsCheckedAsync());
        await bar.Locator("select[name=status]").SelectOptionAsync("4");
        await bar.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("status=4"));
        Assert.DoesNotContain("page=2", page.Url);
        Assert.Contains("Không tìm thấy dữ liệu phù hợp", await page.Locator("tbody").InnerTextAsync());
        await bar.GetByRole(AriaRole.Link, new() { Name = "Xóa lọc" }).ClickAsync();
        Assert.Equal("", await bar.Locator("input[type=search]").InputValueAsync());
        Assert.Equal("", await bar.Locator("select[name=projectId]").InputValueAsync());
        Assert.False(await bar.Locator("input[name=showArchived]").IsCheckedAsync());
        Assert.Equal(0, await bar.GetByRole(AriaRole.Link, new() { Name = "Xóa lọc" }).CountAsync());

        await using var managerContext = await fixture.Browser.NewContextAsync();
        var manager = await fixture.LoginAsync(managerContext, RoleNames.ProjectManager);
        await manager.GotoAsync(fixture.BaseUrl + "/Contracts");
        var projectOptions = manager.Locator(".table-search-bar select[name=projectId]");
        Assert.Equal(1, await projectOptions.Locator($"option[value='{fixture.ActiveId}']").CountAsync());
        Assert.Equal(0, await projectOptions.Locator($"option[value='{fixture.OutsideId}']").CountAsync());
        var forbiddenStatus = await manager.EvaluateAsync<int>(
            "async url => (await fetch(url)).status", $"/Contracts?projectId={fixture.OutsideId}");
        Assert.Equal(404, forbiddenStatus);
    }

    [Fact]
    public async Task SearchBars_WrapFiltersAndKeepSearchActionsTogether()
    {
        await using var context = await fixture.Browser.NewContextAsync(new() { ViewportSize = new() { Width = 1440, Height = 900 } });
        var page = await fixture.LoginAsync(context, RoleNames.Admin);
        await page.GotoAsync(fixture.BaseUrl + "/Projects");
        var search = page.Locator(".table-search-bar input[type=search]");
        var desktop = await search.BoundingBoxAsync();
        Assert.NotNull(desktop);
        Assert.True(desktop.Width >= 300);
        await page.SetViewportSizeAsync(375, 800);
        await page.GotoAsync(fixture.BaseUrl + "/Materials?catalogKeyword=not-found&requestKeyword=not-found");
        foreach (var (button, panel) in new[] {
            ("#material-catalog-button", "#material-catalog-tab"),
            ("#material-requests-button", "#material-requests-tab") })
        {
            await page.Locator(button).ClickAsync();
            Assert.True(await page.Locator($"{panel} .table-search-bar").EvaluateAsync<bool>(@"bar => {
                const controls = [...bar.querySelectorAll('.table-search-actions input[type=search], .table-search-actions button[type=submit], .table-search-actions .table-search-reset')];
                const rects = controls.map(control => control.getBoundingClientRect());
                const filters = [...bar.querySelectorAll('select')];
                return controls.length === 3 && filters.length >= 2 &&
                    bar.scrollWidth <= bar.clientWidth + 1 &&
                    rects.every(rect => Math.abs(rect.top - rects[0].top) < 2) &&
                    rects.every((rect, index) => !index || rect.left >= rects[index - 1].right) &&
                    filters.every(filter => filter.getBoundingClientRect().top <= rects[0].top);
            }"));
        }
    }

    [Theory]
    [InlineData("/Tasks", "#task-filters")]
    [InlineData("/Contracts", "#table-search-form-page")]
    [InlineData("/Documents", "#document-filters")]
    [InlineData("/Progress", "#progress-filters")]
    [InlineData("/ConstructionLogs", "#log-filters")]
    [InlineData("/Employees", "#employee-filters")]
    [InlineData("/Teams", "#team-filters")]
    public async Task FilteredList_UsesOneSearchAndSubmitsCurrentFilters(string path, string form)
    {
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, RoleNames.Admin);
        await page.GotoAsync(fixture.BaseUrl + path);
        Assert.Equal(1, await page.Locator("main input[type=search]").CountAsync());
        var search = page.Locator(".table-search-bar input[type=search]");
        Assert.True(await search.EvaluateAsync<bool>("(input, selector) => input.form === document.querySelector(selector)", form));
        await search.FillAsync("không khớp");
        await page.Locator(".table-search-bar button[type=submit]").ClickAsync();
        Assert.Contains("kh%C3%B4ng", page.Url, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task MaterialCatalog_PagesFilteredRowsWithoutChangingRequestSearch()
    {
        var marker = "PAG-MAT-" + Guid.NewGuid().ToString("N")[..8];
        await using (var db = fixture.OpenDb())
        {
            for (var index = 0; index < 25; index++)
            {
                var name = $"{marker}-{index:D2}";
                db.Materials.Add(new Material { MaterialCode = name, Name = name, NormalizedName = name, Unit = "kg" });
            }
            await db.SaveChangesAsync();
        }
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, RoleNames.Admin);
        await page.GotoAsync($"{fixture.BaseUrl}/Materials?catalogKeyword={marker}&requestKeyword=not-found");
        var pagination = page.Locator(".table-pagination").First;
        Assert.Contains("Hiển thị 1–20 trên tổng 25 mục", await pagination.InnerTextAsync());
        await pagination.GetByRole(Microsoft.Playwright.AriaRole.Link, new() { Name = "2", Exact = true }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("catalogPage=2", StringComparison.Ordinal));
        Assert.Contains("Hiển thị 21–25 trên tổng 25 mục", await pagination.InnerTextAsync());
        Assert.Contains("requestKeyword=not-found", page.Url);
        Assert.Equal("not-found", await page.Locator("#table-search-requestPage").InputValueAsync());
        await page.Locator("#table-search-catalogPage").FillAsync(marker + "-00");
        await page.Locator("#table-search-catalogPage").PressAsync("Enter");
        await page.WaitForURLAsync(url => url.Contains(marker + "-00", StringComparison.Ordinal));
        await page.WaitForLoadStateAsync(LoadState.Load);
        Assert.Contains("trên tổng 1 mục", await pagination.InnerTextAsync());
        Assert.DoesNotContain("catalogPage=2", page.Url);
        Assert.Contains("requestKeyword=not-found", page.Url);
    }

    [Fact]
    public async Task QualitySearch_KeepsSelectedTabAndResetsAllPages()
    {
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, RoleNames.Admin);
        await page.GotoAsync(fixture.BaseUrl + $"/Quality?ProjectId={fixture.ActiveId}&IncidentPage=2&RfiPage=2&InspectionPage=2#quality-rfi");
        var search = page.Locator("#quality-rfi .table-search-bar");
        Assert.True(await page.Locator("#quality-rfi").EvaluateAsync<bool>(@"panel => {
            const search = panel.querySelector('.table-search-bar');
            const table = panel.querySelector('table');
            const pagination = panel.querySelector('.table-pagination');
            return !!(search.compareDocumentPosition(table) & Node.DOCUMENT_POSITION_FOLLOWING) &&
                   !!(table.compareDocumentPosition(pagination) & Node.DOCUMENT_POSITION_FOLLOWING);
        }"));
        await search.Locator("input[type=search]").FillAsync("không khớp");
        await search.Locator("button[type=submit]").ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("keyword=", StringComparison.OrdinalIgnoreCase));
        Assert.EndsWith("#quality-rfi", page.Url);
        Assert.Contains("ProjectId=", page.Url);
        Assert.DoesNotContain("IncidentPage=", page.Url);
        Assert.DoesNotContain("RfiPage=", page.Url);
        Assert.DoesNotContain("InspectionPage=", page.Url);
        Assert.Contains("Không tìm thấy dữ liệu phù hợp", await page.Locator("#quality-rfi tbody").InnerTextAsync());
    }
}
