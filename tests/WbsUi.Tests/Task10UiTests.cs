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
        if (expected)
        {
            var print = page.GetByRole(AriaRole.Button, new() { Name = "In / Xuất PDF" });
            Assert.Contains("btn-primary", await print.GetAttributeAsync("class"));
            Assert.Contains("btn-secondary", await print.Locator("xpath=preceding-sibling::*[1]").GetAttributeAsync("class"));
            Assert.Equal("Quay lại", await print.Locator("xpath=preceding-sibling::*[1]").InnerTextAsync());
            Assert.Equal(0, await print.Locator("xpath=following-sibling::*").CountAsync());
        }
    }

    [Fact]
    public async Task DetailTabs_StayOnOneRowAndButtonsAreSolid()
    {
        var log = await SeedLogAsync(fixture.ActiveId, "Site Manager", ConstructionLogStatus.Draft);
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Site Manager");
        await page.GotoAsync($"{fixture.BaseUrl}/ConstructionLogs/Details/{log.Id}?activityKeyword=test#log-activities");

        var tabs = page.Locator("#construction-log-detail-tabs");
        Assert.Equal(new[] { "Thông tin nhật ký", "Công việc thi công", "Nhân lực & tổ đội",
            "Thiết bị thi công", "Vật tư", "Ảnh & tài liệu minh chứng", "Lịch sử kiểm toán" },
            await tabs.GetByRole(AriaRole.Tab).AllTextContentsAsync());
        foreach (var width in new[] { 1024, 1118, 1280, 1366, 1920 })
        {
            await page.SetViewportSizeAsync(width, 768);
            Assert.True(await tabs.EvaluateAsync<bool>(@"nav => {
                const bounds = nav.getBoundingClientRect();
                const buttons = [...nav.querySelectorAll('[role=tab]')];
                const tabs = buttons.map(tab => tab.getBoundingClientRect());
                return tabs.length === 7 && nav.scrollWidth <= nav.clientWidth + 1 &&
                    Math.abs(tabs[0].left - bounds.left) < 2 &&
                    Math.abs(tabs[6].right - bounds.right) < 2 &&
                    buttons.every((button, index) => parseFloat(getComputedStyle(button).fontSize) >= 16 &&
                        button.scrollWidth <= button.clientWidth + 1 &&
                        button.scrollHeight <= button.clientHeight + 1 &&
                        Math.abs(tabs[index].top - tabs[0].top) < 1 &&
                        tabs[index].left >= bounds.left - 1 && tabs[index].right <= bounds.right + 1);
            }"), $"Full-size tabs do not fit on one row at {width}px.");
        }

        foreach (var selector in new[] { "a:has-text('Quay lại')", "button:has-text('In / Xuất PDF')",
                     "button:has-text('Gửi kiểm tra')", "#log-activities .table-search-bar a:has-text('Xóa lọc')" })
        {
            Assert.True(await page.Locator(selector).EvaluateAsync<bool>(@"button => {
                const style = getComputedStyle(button);
                return style.color === 'rgb(255, 255, 255)' &&
                    style.backgroundColor !== 'rgba(0, 0, 0, 0)' && style.backgroundColor !== 'transparent';
            }"), $"Button is not solid with white text: {selector}");
        }

        await page.SetViewportSizeAsync(390, 844);
        Assert.True(await tabs.EvaluateAsync<bool>("nav => nav.scrollWidth > nav.clientWidth"));
        await page.GetByRole(AriaRole.Tab, new() { Name = "Lịch sử kiểm toán" }).ClickAsync();
        Assert.EndsWith("#log-audit", page.Url);
        Assert.True(await page.Locator("#log-audit").IsVisibleAsync());

        foreach (var path in new[] { "/ConstructionLogs/Create", $"/ConstructionLogs/Edit/{log.Id}" })
        {
            Assert.Equal(200, (await page.GotoAsync(fixture.BaseUrl + path))!.Status);
            var cancel = page.GetByRole(AriaRole.Link, new() { Name = "Hủy", Exact = true });
            Assert.Contains("btn-secondary", await cancel.GetAttributeAsync("class"));
            Assert.Contains("text-white", await cancel.GetAttributeAsync("class"));
        }
        await page.Locator("[data-evidence-files]").SetInputFilesAsync(new FilePayload
        {
            Name = "test.png", MimeType = "image/png", Buffer = new byte[] { 0x89, 0x50, 0x4e, 0x47 }
        });
        Assert.Contains("btn-danger", await page.Locator("[data-evidence-captions] button").GetAttributeAsync("class"));
    }

    [Fact]
    public async Task DetailPagination_DoesNotTruncatePrint()
    {
        var log = await SeedLogAsync(fixture.ActiveId, "Site Manager", ConstructionLogStatus.Draft);
        await using (var db = fixture.OpenDb())
        {
            for (var index = 0; index < 25; index++)
                db.Set<ConstructionLogActivity>().Add(new ConstructionLogActivity
                {
                    ConstructionLogId = log.Id, ActivityDescription = $"PAG-LOG-{index:D2}"
                });
            await db.SaveChangesAsync();
        }
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Admin");
        await page.GotoAsync($"{fixture.BaseUrl}/ConstructionLogs/Details/{log.Id}?activityPage=2#log-activities");
        await page.Locator("#log-activities").WaitForAsync(new() { State = WaitForSelectorState.Visible });
        Assert.Equal(5, await page.Locator("#log-activities tbody tr:visible").CountAsync());
        Assert.False(await page.Locator("#log-info").IsVisibleAsync());
        await page.EmulateMediaAsync(new() { Media = Media.Print });
        Assert.Equal(25, await page.Locator("#log-activities tbody tr:visible").CountAsync());
        foreach (var panel in new[] { "log-info", "log-activities", "log-workforces", "log-equipment",
                     "log-materials", "log-evidence", "log-audit" })
        {
            Assert.True(await page.Locator($"#{panel}").IsVisibleAsync());
            Assert.Equal("1", await page.Locator($"#{panel}").EvaluateAsync<string>(
                "element => getComputedStyle(element).opacity"));
        }
        Assert.False(await page.Locator(".sidebar").IsVisibleAsync());
        Assert.False(await page.Locator("#construction-log-detail-tabs").IsVisibleAsync());
        Assert.True(await page.GetByText("Trạng thái: Nháp", new() { Exact = true }).IsVisibleAsync());
        Assert.StartsWith("%PDF-", System.Text.Encoding.ASCII.GetString(await page.PdfAsync(), 0, 5));
    }

    [Fact]
    public async Task DetailTabs_PreserveSearchPaginationAndSelectedTab()
    {
        var log = await SeedLogAsync(fixture.ActiveId, "Site Manager", ConstructionLogStatus.Draft);
        await using (var db = fixture.OpenDb())
        {
            var equipment = new Equipment
            {
                EquipmentCode = "T10TAB-" + Guid.NewGuid().ToString("N")[..8],
                Name = "TAB-EQUIPMENT", Status = EquipmentStatus.Available
            };
            db.Equipment.Add(equipment);
            for (var index = 0; index < 25; index++)
            {
                db.Add(new ConstructionLogActivity { ConstructionLogId = log.Id, ActivityDescription = $"TAB-ACT-{index:D2}" });
                db.Add(new ConstructionLogWorkforce { ConstructionLogId = log.Id, RoleOrTrade = $"TAB-CREW-{index:D2}" });
                db.Add(new ConstructionLogEquipment { ConstructionLogId = log.Id, Equipment = equipment });
                db.Add(new ConstructionLogMaterial { ConstructionLogId = log.Id, MaterialNameSnapshot = $"TAB-MAT-{index:D2}", Unit = "kg" });
            }
            await db.SaveChangesAsync();
        }

        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Site Manager");
        await page.GotoAsync($"{fixture.BaseUrl}/ConstructionLogs/Details/{log.Id}?activityKeyword=TAB-ACT&activityPage=2&workforceKeyword=TAB-CREW&workforcePage=2#log-activities");
        var activities = page.Locator("#log-activities");
        var workforces = page.Locator("#log-workforces");
        await activities.WaitForAsync(new() { State = WaitForSelectorState.Visible });
        Assert.Equal(7, await page.GetByRole(AriaRole.Tab).CountAsync());
        Assert.Equal(5, await activities.Locator("tbody tr:visible").CountAsync());
        Assert.False(await workforces.IsVisibleAsync());

        await page.GetByRole(AriaRole.Tab, new() { Name = "Nhân lực & tổ đội" }).ClickAsync();
        Assert.EndsWith("#log-workforces", page.Url);
        Assert.Equal(5, await workforces.Locator("tbody tr:visible").CountAsync());
        await workforces.Locator(".table-pagination").GetByRole(AriaRole.Link, new() { Name = "1", Exact = true }).ClickAsync();
        await workforces.WaitForAsync(new() { State = WaitForSelectorState.Visible });
        Assert.Contains("activityPage=2", page.Url);
        Assert.Contains("workforcePage=1", page.Url);

        foreach (var (name, id, keyword) in new[]
                 {
                     ("Thiết bị thi công", "log-equipment", "equipmentKeyword"),
                     ("Vật tư", "log-materials", "materialKeyword")
                 })
        {
            await page.GetByRole(AriaRole.Tab, new() { Name = name, Exact = true }).ClickAsync();
            var panel = page.Locator($"#{id}");
            await panel.Locator("input[type=search]").FillAsync("NOT-FOUND");
            await panel.Locator("input[type=search]").PressAsync("Enter");
            await panel.WaitForAsync(new() { State = WaitForSelectorState.Visible });
            Assert.EndsWith($"#{id}", page.Url);
            Assert.Contains($"{keyword}=NOT-FOUND", page.Url);
            Assert.Contains("Không tìm thấy dữ liệu phù hợp.", await panel.InnerTextAsync());
        }
        Assert.Contains("activityPage=2", page.Url);
        Assert.Contains("workforceKeyword=TAB-CREW", page.Url);
        Assert.Contains("equipmentKeyword=NOT-FOUND", page.Url);
        await page.ReloadAsync();
        await page.Locator("#log-materials").WaitForAsync(new() { State = WaitForSelectorState.Visible });
        Assert.False(await activities.IsVisibleAsync());
        await page.GetByRole(AriaRole.Tab, new() { Name = "Công việc thi công" }).ClickAsync();
        Assert.Equal(5, await activities.Locator("tbody tr:visible").CountAsync());
        await activities.Locator("input[type=search]").FillAsync("NOT-FOUND");
        await activities.Locator("input[type=search]").PressAsync("Enter");
        await activities.WaitForAsync(new() { State = WaitForSelectorState.Visible });
        Assert.DoesNotContain("activityPage=2", page.Url);
        Assert.Contains("workforcePage=1", page.Url);
        var activityTab = page.GetByRole(AriaRole.Tab, new() { Name = "Công việc thi công" });
        await activityTab.FocusAsync();
        await activityTab.PressAsync("ArrowRight");
        Assert.EndsWith("#log-workforces", page.Url);
        await page.ReloadAsync();
        await workforces.WaitForAsync(new() { State = WaitForSelectorState.Visible });
    }

    [Fact]
    public async Task DetailTabs_FilterPageAndPrintAllAuthorizedItems()
    {
        var log = await SeedLogAsync(fixture.ActiveId, "Site Manager", ConstructionLogStatus.Draft);
        await using (var db = fixture.OpenDb())
        {
            var user = await db.Users.SingleAsync(item => item.Email == fixture.Emails["Site Manager"]);
            var team = new ConstructionTeam { Name = "MATCH team", ProjectId = fixture.ActiveId };
            var machine = new Equipment { EquipmentCode = "T10FILTER-" + Guid.NewGuid().ToString("N")[..8], Name = "MATCH machine" };
            var document = new ProjectDocument
            {
                ProjectId = fixture.ActiveId, DocumentCode = "T10FILTER-" + Guid.NewGuid().ToString("N")[..8],
                Title = "MATCH document", Category = "Other", FileName = "MATCH-linked.pdf",
                StoredFileName = "linked.pdf", ContentType = "application/pdf", UploadedById = user.Id,
                CreatedByUserId = user.Id, ApprovalStatus = DocumentApprovalStatus.Approved,
                Versions = [new DocumentVersion
                {
                    VersionNumber = 1, IsCurrent = true, OriginalFileName = "MATCH-linked.pdf",
                    StoredFileName = "linked.pdf", RelativeStoragePath = "Documents\\linked.pdf",
                    FileExtension = ".pdf", ContentType = "application/pdf", UploadedById = user.Id,
                    CreatedByUserId = user.Id, ApprovalStatus = DocumentApprovalStatus.Approved
                }]
            };
            db.AddRange(team, machine, document);
            for (var index = 0; index < 26; index++)
            {
                var matching = index < 25;
                db.Add(new ConstructionLogActivity { ConstructionLogId = log.Id, ActivityDescription = "MATCH",
                    ExecutionStatus = matching ? "InProgress" : "Completed" });
                db.Add(new ConstructionLogWorkforce { ConstructionLogId = log.Id, RoleOrTrade = "MATCH",
                    ConstructionTeam = matching ? team : null });
                db.Add(new ConstructionLogEquipment { ConstructionLogId = log.Id, Equipment = machine,
                    ConditionStatus = matching ? "Good" : "Stopped" });
                db.Add(new ConstructionLogMaterial { ConstructionLogId = log.Id, MaterialNameSnapshot = "MATCH",
                    Unit = "kg", UsageType = matching ? "Used" : "Other" });
                db.Add(new ConstructionLogAttachment { ConstructionLogId = log.Id, FileName = $"MATCH-{index}.pdf",
                    StorageName = $"test-{index}.pdf", ContentType = "application/pdf", UploadedById = user.Id,
                    ProjectDocument = matching ? null : document });
                db.Add(new ConstructionLogHistory { ConstructionLogId = log.Id, ActorId = user.Id,
                    ActorNameSnapshot = "MATCH actor", SummaryVietnamese = $"MATCH audit {index}",
                    Action = matching ? "Created" : "Updated", SnapshotJson = index == 0 ? "{\"check\":\"MATCH\"}" : null });
            }
            await db.SaveChangesAsync();
        }

        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Site Manager");
        var query = "?activityKeyword=MATCH&activityStatus=InProgress&activityPage=2" +
            "&workforceKeyword=MATCH&workforceKind=team&workforcePage=2" +
            "&equipmentKeyword=MATCH&equipmentCondition=Good&equipmentPage=2" +
            "&materialKeyword=MATCH&materialUsage=Used&materialPage=2" +
            "&evidenceKeyword=MATCH&evidenceType=upload&evidenceFormat=pdf&evidencePage=2" +
            "&auditKeyword=MATCH&auditAction=Created&auditPage=2";
        Assert.Equal(200, (await page.GotoAsync($"{fixture.BaseUrl}/ConstructionLogs/Details/{log.Id}{query}#log-activities"))!.Status);
        var cases = new[]
        {
            ("Công việc thi công", "log-activities", "activityStatus", "InProgress", "Completed"),
            ("Nhân lực & tổ đội", "log-workforces", "workforceKind", "team", "snapshot"),
            ("Thiết bị thi công", "log-equipment", "equipmentCondition", "Good", "Stopped"),
            ("Vật tư", "log-materials", "materialUsage", "Used", "Other"),
            ("Ảnh & tài liệu minh chứng", "log-evidence", "evidenceType", "upload", "document"),
            ("Lịch sử kiểm toán", "log-audit", "auditAction", "Created", "Updated")
        };
        foreach (var (name, id, filter, initial, changed) in cases)
        {
            await page.GetByRole(AriaRole.Tab, new() { Name = name, Exact = true }).ClickAsync();
            var panel = page.Locator($"#{id}");
            var bar = panel.Locator(".table-search-bar");
            Assert.True(await bar.EvaluateAsync<bool>(@"bar => {
                const controls = [...bar.querySelectorAll('input[type=search], select, button[type=submit]')];
                const search = bar.querySelector('input[type=search]');
                const submit = bar.querySelector('button[type=submit]');
                const filters = [...bar.querySelectorAll('select')];
                if (controls.length !== (bar.closest('#log-evidence') ? 4 : 3)) return false;
                if (bar.classList.contains('table-search-bar-multifilter'))
                    return bar.querySelector('.table-search-actions').contains(search) &&
                        filters.every(filter => !!(filter.compareDocumentPosition(search) & Node.DOCUMENT_POSITION_FOLLOWING));
                return controls[0] === search && controls.at(-1) === submit;
            }"));
            Assert.True(await panel.EvaluateAsync<bool>(@"panel =>
                panel.querySelector('input[type=search]').getBoundingClientRect().top -
                panel.querySelector('.card-header').getBoundingClientRect().bottom >= 12"));
            Assert.Equal(initial, await bar.Locator($"select[name='{filter}']").InputValueAsync());
            Assert.Contains("Hiển thị 21–25 trên tổng 25 mục", await panel.Locator(".table-pagination").InnerTextAsync());
            if (id == "log-evidence")
            {
                Assert.Equal(5, await panel.Locator("tbody tr:visible").CountAsync());
                Assert.Contains("Tệp tải trực tiếp", await panel.Locator("tbody tr:visible").First.InnerTextAsync());
                Assert.Equal("pdf", await bar.Locator("select[name='evidenceFormat']").InputValueAsync());
            }
            var paginationTop = await panel.EvaluateAsync<double>("panel => panel.querySelector('.table-pagination').getBoundingClientRect().top - panel.getBoundingClientRect().top");
            await panel.Locator(".table-pagination").GetByRole(AriaRole.Link, new() { Name = "1", Exact = true }).ClickAsync();
            await panel.WaitForAsync(new() { State = WaitForSelectorState.Visible });
            Assert.EndsWith($"#{id}", page.Url);
            await Assertions.Expect(panel.Locator(".table-pagination")).ToContainTextAsync("Hiển thị 1–20 trên tổng 25 mục",
                new() { Timeout = 30000 });
            if (id == "log-evidence")
                Assert.InRange(Math.Abs(await panel.EvaluateAsync<double>("panel => panel.querySelector('.table-pagination').getBoundingClientRect().top - panel.getBoundingClientRect().top") - paginationTop), 0, 1);
            var navigation = page.WaitForURLAsync(url => url.Contains($"{filter}={changed}", StringComparison.Ordinal));
            await bar.Locator($"select[name='{filter}']").SelectOptionAsync(changed);
            if (id == "log-evidence")
            {
                Assert.Contains("evidenceType=upload", page.Url);
                Assert.Equal(20, await panel.Locator("tbody tr:visible").CountAsync());
            }
            await bar.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
            await navigation;
            await panel.WaitForAsync(new() { State = WaitForSelectorState.Visible });
            Assert.EndsWith($"#{id}", page.Url);
            Assert.Contains("Hiển thị 1–1 trên tổng 1 mục", await panel.Locator(".table-pagination").InnerTextAsync());
            if (id == "log-evidence")
            {
                Assert.Contains("Tài liệu liên kết", await panel.Locator("tbody tr:visible").InnerTextAsync());
                var download = panel.Locator("tbody tr:visible").GetByRole(AriaRole.Link, new() { Name = "Tải xuống" });
                Assert.Contains("btn-primary", await download.GetAttributeAsync("class"));
                Assert.True(await download.EvaluateAsync<bool>(@"button => {
                    const style = getComputedStyle(button);
                    return style.color === 'rgb(255, 255, 255)' && style.backgroundColor !== 'rgba(0, 0, 0, 0)';
                }"));
            }
        }
        foreach (var (_, _, filter, _, changed) in cases)
            Assert.Contains($"{filter}={changed}", page.Url);
        Assert.Contains("activityKeyword=MATCH", page.Url);
        Assert.Contains("evidenceKeyword=MATCH", page.Url);
        Assert.Contains("evidenceFormat=pdf", page.Url);
        await page.GetByRole(AriaRole.Tab, new() { Name = "Ảnh & tài liệu minh chứng" }).ClickAsync();
        var evidencePanel = page.Locator("#log-evidence");
        await evidencePanel.Locator("input[type=search]").FillAsync("NOT-FOUND");
        var emptyNavigation = page.WaitForURLAsync(url => url.Contains("evidenceKeyword=NOT-FOUND", StringComparison.Ordinal));
        await evidencePanel.Locator("input[type=search]").PressAsync("Enter");
        await emptyNavigation;
        await evidencePanel.WaitForAsync(new() { State = WaitForSelectorState.Visible });
        Assert.Contains("Không tìm thấy dữ liệu phù hợp.", await evidencePanel.InnerTextAsync());
        Assert.Contains("auditAction=Updated", page.Url);
        await page.EmulateMediaAsync(new() { Media = Media.Print });
        foreach (var id in new[] { "log-activities", "log-workforces", "log-equipment", "log-materials" })
            Assert.Equal(26, await page.Locator($"#{id} tbody tr:visible").CountAsync());
        Assert.Equal(26, await page.Locator("#log-evidence tbody tr:visible").CountAsync());
        Assert.Equal("rgb(0, 0, 0)", await page.Locator("#log-evidence tbody tr:visible .btn").First
            .EvaluateAsync<string>("button => getComputedStyle(button).color"));
        Assert.Equal(26, await page.Locator("#log-audit .list-group-item:visible").CountAsync());
        Assert.Contains("MATCH", await page.Locator("#log-audit .d-print-block pre:visible").InnerTextAsync());
    }

    [Fact]
    public async Task EvidenceRows_HaveUniformHeightAndFilterFormats()
    {
        var log = await SeedLogAsync(fixture.ActiveId, "Site Manager", ConstructionLogStatus.Draft);
        var longName = new string('A', 180) + ".PNG";
        var longCaption = string.Concat(Enumerable.Repeat("Ghi chú dài ", 20));
        await using (var db = fixture.OpenDb())
        {
            var user = await db.Users.SingleAsync(item => item.Email == fixture.Emails["Site Manager"]);
            db.ConstructionLogAttachments.AddRange(
                new ConstructionLogAttachment { ConstructionLogId = log.Id, FileName = longName, StorageName = "image.png",
                    ContentType = "image/png", UploadedById = user.Id, Caption = longCaption },
                new ConstructionLogAttachment { ConstructionLogId = log.Id, FileName = "file.pdf", StorageName = "file.pdf",
                    ContentType = "application/pdf", UploadedById = user.Id },
                new ConstructionLogAttachment { ConstructionLogId = log.Id, FileName = "file.xlsx", StorageName = "file.xlsx",
                    ContentType = "application/octet-stream", UploadedById = user.Id },
                new ConstructionLogAttachment { ConstructionLogId = log.Id, FileName = "file.docx", StorageName = "file.docx",
                    ContentType = "application/octet-stream", UploadedById = user.Id });
            await db.SaveChangesAsync();
        }
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Site Manager");
        Assert.Equal(200, (await page.GotoAsync($"{fixture.BaseUrl}/ConstructionLogs/Details/{log.Id}#log-evidence"))!.Status);
        foreach (var width in new[] { 1024, 1366, 390 })
        {
            await page.SetViewportSizeAsync(width, 768);
            var table = page.Locator("#log-evidence table");
            Assert.True(await table.EvaluateAsync<bool>(@"table => {
                const rows = [...table.querySelectorAll('tbody tr')].filter(row => row.getClientRects().length);
                const rects = rows.map(row => row.getBoundingClientRect());
                return rows.length === 4 && rects.every(rect => Math.abs(rect.height - rects[0].height) < 1) &&
                    rows.every(row => {
                        const frame = row.querySelector('.construction-log-evidence-preview');
                        const rect = frame.getBoundingClientRect();
                        const name = row.querySelector('.evidence-file-name');
                        return rect.width === 56 && rect.height === 42 &&
                            getComputedStyle(name).textOverflow === 'ellipsis' &&
                            getComputedStyle(name).color === 'rgb(33, 37, 41)' &&
                            getComputedStyle(name).textDecorationLine === 'none' &&
                            getComputedStyle(frame).borderColor === 'rgb(222, 226, 230)' &&
                            getComputedStyle(row.cells[0]).borderBottomColor === 'rgb(222, 226, 230)';
                    });
            }"), $"Evidence rows are not uniform at {width}px.");
            Assert.Equal(longName, await table.Locator(".evidence-file-name").First.GetAttributeAsync("title"));
            Assert.Equal(longCaption, await table.Locator("tbody tr").First.Locator("td").Nth(2).Locator("div").GetAttributeAsync("title"));
        }

        await page.SetViewportSizeAsync(1366, 768);
        var panel = page.Locator("#log-evidence");
        var format = panel.Locator("select[name='evidenceFormat']");
        await panel.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ScrollIntoViewIfNeededAsync();
        await page.EvaluateAsync("window.evidenceTestMarker = 'same-document'");
        var urlBefore = page.Url;
        var paginationBefore = await panel.EvaluateAsync<double>("panel => panel.querySelector('.table-pagination').getBoundingClientRect().top - panel.getBoundingClientRect().top");
        await panel.Locator("select[name='evidenceType']").SelectOptionAsync("upload");
        await format.SelectOptionAsync("image");
        await page.WaitForTimeoutAsync(300);
        Assert.Equal(urlBefore, page.Url);
        Assert.Equal(4, await panel.Locator("tbody tr:visible").CountAsync());
        var scrollBefore = await page.EvaluateAsync<double>("window.scrollY");
        var navigation = page.WaitForURLAsync(url => url.Contains("evidenceFormat=image"));
        await panel.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await navigation;
        await panel.WaitForAsync(new() { State = WaitForSelectorState.Visible });
        Assert.EndsWith("#log-evidence", page.Url);
        Assert.Contains("evidenceType=upload", page.Url);
        Assert.Equal(1, await panel.Locator("tbody tr:visible").CountAsync());
        Assert.Equal(longName, await panel.Locator(".evidence-file-name:visible").InnerTextAsync());
        Assert.Equal("same-document", await page.EvaluateAsync<string>("window.evidenceTestMarker"));
        Assert.Equal("Tìm kiếm", await page.EvaluateAsync<string>("document.activeElement.textContent.trim()"));
        Assert.InRange(Math.Abs(await page.EvaluateAsync<double>("window.scrollY") - scrollBefore), 0, 1);
        Assert.InRange(Math.Abs(await panel.EvaluateAsync<double>("panel => panel.querySelector('.table-pagination').getBoundingClientRect().top - panel.getBoundingClientRect().top") - paginationBefore), 0, 1);
        await panel.FocusAsync();
        Assert.NotEqual("rgb(0, 0, 0)", await panel.EvaluateAsync<string>(
            "element => getComputedStyle(element).outlineStyle === 'none' ? 'none' : getComputedStyle(element).outlineColor"));
        var reset = panel.GetByRole(AriaRole.Link, new() { Name = "Xóa lọc" });
        await reset.ScrollIntoViewIfNeededAsync();
        var scrollBeforeReset = await page.EvaluateAsync<double>("window.scrollY");
        var resetNavigation = page.WaitForURLAsync(url => !url.Contains("evidenceFormat=image"));
        await reset.ClickAsync();
        await resetNavigation;
        Assert.Equal(4, await panel.Locator("tbody tr:visible").CountAsync());
        Assert.Equal("same-document", await page.EvaluateAsync<string>("window.evidenceTestMarker"));
        Assert.InRange(Math.Abs(await page.EvaluateAsync<double>("window.scrollY") - scrollBeforeReset), 0, 1);
        await page.GoBackAsync();
        await page.WaitForURLAsync(url => url.Contains("evidenceFormat=image"));
        await page.WaitForFunctionAsync("document.querySelectorAll('#log-evidence tbody tr:not(.print-only-row)').length === 1");
        await page.GoBackAsync();
        await page.WaitForURLAsync(url => !url.Contains("evidenceFormat=image"));
        await panel.Locator(".evidence-file-name:visible").Nth(3).WaitForAsync();
        Assert.Equal(4, await panel.Locator("tbody tr:visible").CountAsync());
        Assert.Equal("same-document", await page.EvaluateAsync<string>("window.evidenceTestMarker"));
        await page.EmulateMediaAsync(new() { Media = Media.Print });
        Assert.Equal(4, await panel.Locator("tbody tr:visible").CountAsync());
        Assert.Equal("normal", await panel.Locator(".evidence-file-name").First
            .EvaluateAsync<string>("element => getComputedStyle(element).whiteSpace"));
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
        Assert.Contains("btn-danger", await se.GetByRole(AriaRole.Button, new() { Name = "Yêu cầu chỉnh sửa" }).GetAttributeAsync("class"));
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
        Assert.Contains("btn-danger", await pm.GetByRole(AriaRole.Button, new() { Name = "Mở lại" }).GetAttributeAsync("class"));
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
        var directory = Path.Combine(fixture.StorageRoot, "App_Data", "Documents");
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
            await page.GetByRole(AriaRole.Tab, new() { Name = "Ảnh & tài liệu minh chứng" }).ClickAsync();
            var downloadLink = page.Locator("#log-evidence").GetByRole(AriaRole.Link, new() { Name = "Tải xuống" });
            Assert.Contains($"attachmentId={attachmentId}", await downloadLink.GetAttributeAsync("href"));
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
        var directory = Path.Combine(fixture.StorageRoot, "App_Data", "ConstructionLogs");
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
            var allowedPage = await fixture.LoginAsync(allowedContext, "Admin");
            await allowedPage.GotoAsync($"{fixture.BaseUrl}/ConstructionLogs/Details/{log.Id}#log-evidence");
            var legacyRow = allowedPage.Locator("#log-evidence tbody tr").Filter(new() { HasText = "legacy.pdf" });
            Assert.Contains("Minh chứng cũ", await legacyRow.InnerTextAsync());
            var legacyDownload = legacyRow.GetByRole(AriaRole.Link, new() { Name = "Tải xuống" });
            Assert.Contains("btn-primary", await legacyDownload.GetAttributeAsync("class"));
            Assert.DoesNotContain("attachmentId", await legacyDownload.GetAttributeAsync("href"));
            Assert.Contains("download=true", await legacyDownload.GetAttributeAsync("href"));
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
            await page.GotoAsync($"{fixture.BaseUrl}/ConstructionLogs/Details/{log.Id}#log-evidence");
            var imageRow = page.Locator("#log-evidence tbody tr").Filter(new() { HasText = "one.png" });
            Assert.Contains("Tệp tải trực tiếp", await imageRow.InnerTextAsync());
            Assert.Contains("Ảnh một", await imageRow.InnerTextAsync());
            var image = imageRow.Locator("img");
            Assert.Equal(1, await image.CountAsync());
            var preview = image.Locator("xpath=ancestor::a");
            var previewUrl = await preview.GetAttributeAsync("href");
            Assert.Contains("attachmentId=", previewUrl);
            Assert.Equal(200, (await context.APIRequest.GetAsync(fixture.BaseUrl + previewUrl)).Status);
            var download = imageRow.GetByRole(AriaRole.Link, new() { Name = "Tải xuống" });
            Assert.Contains("btn-primary", await download.GetAttributeAsync("class"));
            Assert.Contains("download=true", await download.GetAttributeAsync("href"));
        }
        finally
        {
            await using var db = fixture.OpenDb();
            var files = await db.ConstructionLogAttachments.Where(a => a.ConstructionLog.SiteArea == marker)
                .Select(a => a.StorageName).ToListAsync();
            foreach (var file in files)
                File.Delete(Path.Combine(fixture.StorageRoot, "App_Data", "ConstructionLogs", Path.GetFileName(file)));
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
