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
                    Action = "TestAction", Reason = marker });
                db.TaskComments.Add(new TaskComment { TaskId = taskId, AuthorId = manager.Id,
                    Content = marker + "-BLOCKER", IsBlocker = true });
            }
            db.TaskComments.Add(new TaskComment { TaskId = taskId, AuthorId = worker.Id, Content = marker + "-NORMAL" });
            await db.SaveChangesAsync();
        }

        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, RoleNames.ProjectManager);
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
            await AssertSearchOrder(comments);
            Assert.True(await comments.EvaluateAsync<bool>(@"panel => {
                const search = panel.querySelector('.table-search-bar');
                const list = panel.querySelector('p');
                const pagination = panel.querySelector('.table-pagination');
                const form = panel.querySelector('form[action*=""AddComment""]');
                return !!search && !!list && !!pagination && !!form &&
                    !!(search.compareDocumentPosition(list) & Node.DOCUMENT_POSITION_FOLLOWING) &&
                    !!(list.compareDocumentPosition(form) & Node.DOCUMENT_POSITION_FOLLOWING) &&
                    !!(form.compareDocumentPosition(pagination) & Node.DOCUMENT_POSITION_FOLLOWING);
            }"));
            Assert.Contains("21–26", await comments.Locator(".table-pagination").InnerTextAsync());
            await comments.Locator("select[name=commentBlocker]").SelectOptionAsync("blocker");
            Assert.Contains("commentPage=2", page.Url);
            await comments.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
            await comments.WaitForAsync(new() { State = WaitForSelectorState.Visible });
            Assert.DoesNotContain("commentPage=2", page.Url);
            Assert.Contains("dependencyPage=2", page.Url);
            Assert.Contains("historyPage=2", page.Url);
            Assert.Contains("auditPage=2", page.Url);
            await comments.Locator("select[name=commentUser]").SelectOptionAsync(managerId);
            await comments.WaitForAsync(new() { State = WaitForSelectorState.Visible });
            await comments.Locator("input[type=search]").FillAsync(marker);
            await comments.Locator("input[type=search]").PressAsync("Enter");
            await comments.WaitForAsync(new() { State = WaitForSelectorState.Visible });
            Assert.Contains("trên tổng 25 mục", await comments.Locator(".table-pagination").InnerTextAsync());
            Assert.DoesNotContain(marker + "-NORMAL", await comments.InnerTextAsync());
            await comments.Locator(".table-pagination").GetByRole(AriaRole.Link, new() { Name = "2", Exact = true }).ClickAsync();
            await comments.WaitForAsync(new() { State = WaitForSelectorState.Visible });
            Assert.Contains("21–25", await comments.Locator(".table-pagination").InnerTextAsync());
            Assert.Equal("blocker", await comments.Locator("select[name=commentBlocker]").InputValueAsync());
            Assert.Equal(managerId, await comments.Locator("select[name=commentUser]").InputValueAsync());

            foreach (var (tab, panel, filter, value, secondFilter, secondValue) in new[] {
                ("#task-dependencies-tab", "#task-dependencies", "dependencyStatus", "InProgress", "dependencyPriority", "High"),
                ("#task-history-tab", "#task-history", "historyStatus", "InProgress", "historyUser", managerId),
                ("#task-audit-tab", "#task-audit", "auditAction", "TestAction", "auditUser", managerId) })
            {
                await page.Locator(tab).ClickAsync();
                var section = page.Locator(panel);
                Assert.Contains("21–25", await section.Locator(".table-pagination").InnerTextAsync());
                await section.Locator($"select[name={filter}]").SelectOptionAsync(value);
                await section.WaitForAsync(new() { State = WaitForSelectorState.Visible });
                await section.Locator($"select[name={secondFilter}]").SelectOptionAsync(secondValue);
                await section.WaitForAsync(new() { State = WaitForSelectorState.Visible });
                Assert.Contains("commentPage=2", page.Url);
                Assert.Contains("trên tổng 25 mục", await section.Locator(".table-pagination").InnerTextAsync());
                await AssertSearchOrder(section);
                await section.Locator("input[type=search]").FillAsync("no-such-item");
                await section.Locator("input[type=search]").PressAsync("Enter");
                await section.WaitForAsync(new() { State = WaitForSelectorState.Visible });
                Assert.Contains("Không tìm thấy dữ liệu phù hợp.", await section.InnerTextAsync());
                await section.GetByRole(AriaRole.Link, new() { Name = "Xóa lọc" }).ClickAsync();
                await section.WaitForAsync(new() { State = WaitForSelectorState.Visible });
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
        await approvals.WaitForAsync(new() { State = WaitForSelectorState.Visible });
        Assert.EndsWith("#document-approvals", page.Url);
        Assert.Contains("versionPage=2", page.Url);
        Assert.Contains("auditPage=2", page.Url);
        await approvals.Locator(".table-pagination").GetByRole(AriaRole.Link, new() { Name = "2", Exact = true }).ClickAsync();
        await approvals.WaitForAsync(new() { State = WaitForSelectorState.Visible });
        Assert.Contains("Hiển thị 21–25 trên tổng 25 mục", await approvals.Locator(".table-pagination").InnerTextAsync());

        await page.GetByRole(AriaRole.Tab, new() { Name = "Lịch sử phiên bản" }).ClickAsync();
        Assert.Contains("Hiển thị 21–25 trên tổng 25 mục", await versions.Locator(".table-pagination").InnerTextAsync());
        var download = versions.GetByRole(AriaRole.Link, new() { Name = "Tải", Exact = true }).First;
        Assert.Contains("btn-primary", await download.GetAttributeAsync("class"));
        Assert.Contains($"/Documents/Download/{documentId}", await download.GetAttributeAsync("href"));
        await versions.Locator("input[type=search]").FillAsync("not-found-version");
        await versions.Locator("input[type=search]").PressAsync("Enter");
        await versions.WaitForAsync(new() { State = WaitForSelectorState.Visible });
        Assert.EndsWith("#document-versions", page.Url);
        Assert.Contains("approvalPage=2", page.Url);
        Assert.Contains("Không tìm thấy dữ liệu phù hợp.", await versions.Locator("tbody").InnerTextAsync());

        await page.GetByRole(AriaRole.Tab, new() { Name = "Lịch sử thao tác", Exact = true }).ClickAsync();
        Assert.Contains("Hiển thị 21–25 trên tổng 25 mục", await audits.Locator(".table-pagination").InnerTextAsync());
        await audits.Locator("input[type=search]").FillAsync("not-found-audit");
        await audits.Locator("input[type=search]").PressAsync("Enter");
        await audits.WaitForAsync(new() { State = WaitForSelectorState.Visible });
        Assert.Contains("Không tìm thấy dữ liệu phù hợp.", await audits.Locator("tbody").InnerTextAsync());
        Assert.Contains("versionKeyword=not-found-version", page.Url);
        await page.ReloadAsync();
        Assert.True(await audits.IsVisibleAsync());
        Assert.False(await versions.IsVisibleAsync());
        await page.GetByRole(AriaRole.Tab, new() { Name = "Lịch sử phê duyệt" }).ClickAsync();
        await approvals.Locator("input[type=search]").FillAsync("not-found-approval");
        await approvals.Locator("input[type=search]").PressAsync("Enter");
        await approvals.WaitForAsync(new() { State = WaitForSelectorState.Visible });
        Assert.Contains("Không tìm thấy dữ liệu phù hợp.", await approvals.Locator("tbody").InnerTextAsync());
        Assert.Equal(1, await approvals.Locator(".table-pagination").CountAsync());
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
        await page.GetByRole(AriaRole.Tab, new() { Name = "Lịch sử thao tác" }).ClickAsync();
        await auditPanel.Locator("input[type=search]").FillAsync("not-found-audit");
        await auditPanel.Locator("input[type=search]").PressAsync("Enter");
        await auditPanel.WaitForAsync(new() { State = WaitForSelectorState.Visible });
        Assert.EndsWith("#history-audits", page.Url);
        Assert.Contains("valueHistoryKeyword=not-found", page.Url);
        Assert.Contains("Không tìm thấy dữ liệu phù hợp.", await auditPanel.Locator("tbody").InnerTextAsync());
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
        Assert.Equal("Tìm theo mã dự án, tên dự án, Project Manager...", await search.GetAttributeAsync("placeholder"));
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
