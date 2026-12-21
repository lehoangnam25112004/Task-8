using ConstructionProjectManagement.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using TaskEntity = ConstructionProjectManagement.Models.Task;
using TaskStatus = ConstructionProjectManagement.Models.TaskStatus;
using Task = System.Threading.Tasks.Task;

namespace WbsUi.Tests;

public sealed class Task11UiTests(WbsUiFixture fixture) : IClassFixture<WbsUiFixture>
{
    private static async Task SelectQualityView(IPage page, string value)
    {
        await page.Locator($"[data-quality-tab=quality-{value.ToLowerInvariant()}]").ClickAsync();
        await page.WaitForURLAsync(url => url.EndsWith("#quality-" + value.ToLowerInvariant(), StringComparison.Ordinal));
    }

    private static async Task AssertQualityRowSpacing(ILocator panel)
    {
        Assert.True(await panel.EvaluateAsync<bool>(@"panel => {
            const cells = [...panel.querySelectorAll('thead th, tbody tr:first-child td')];
            const expected = parseFloat(getComputedStyle(document.documentElement).fontSize);
            return cells.length > 0 && cells.every(cell => {
                const style = getComputedStyle(cell);
                return Math.abs(parseFloat(style.paddingTop) - expected) < 0.1 &&
                    Math.abs(parseFloat(style.paddingBottom) - expected) < 0.1 &&
                    Math.abs(parseFloat(style.paddingLeft) - expected * 0.25) < 0.1 &&
                    Math.abs(parseFloat(style.paddingRight) - expected * 0.25) < 0.1;
            });
        }"));
    }

    private static async Task AssertTwoRowSearchLayout(ILocator bar, int expectedFilters, bool hasReset)
    {
        var result = await bar.EvaluateAsync<string>(@"(bar, args) => {
            const filters = [...bar.querySelectorAll('.quality-search-filters select')];
            const input = bar.querySelector('input[type=search]');
            const submit = bar.querySelector('button[type=submit]');
            const reset = bar.querySelector('a.table-search-reset');
            const row = bar.querySelector('.quality-search-controls');
            const bounds = bar.getBoundingClientRect();
            const search = input.getBoundingClientRect(), button = submit.getBoundingClientRect();
            const resetBox = reset?.getBoundingClientRect();
            const within = rect => rect.left >= bounds.left - 1 && rect.right <= bounds.right + 1;
            const fitsText = element => {
                const style = getComputedStyle(element), range = document.createRange();
                range.selectNodeContents(element);
                return style.color === 'rgb(255, 255, 255)' && style.backgroundColor !== 'rgba(0, 0, 0, 0)' &&
                    Math.abs(element.getBoundingClientRect().width - range.getBoundingClientRect().width -
                        parseFloat(style.paddingLeft) - parseFloat(style.paddingRight) -
                        parseFloat(style.borderLeftWidth) - parseFloat(style.borderRightWidth)) < 2;
            };
            const ok = filters.length === args.filters && !!reset === args.reset &&
                filters.every(element => within(element.getBoundingClientRect()) &&
                    element.getBoundingClientRect().bottom <= search.top + 1 &&
                    !!(element.compareDocumentPosition(input) & Node.DOCUMENT_POSITION_FOLLOWING)) &&
                within(search) && within(button) && search.width > 20 &&
                Math.abs(search.top - button.top) < 2 && button.left >= search.right &&
                (!reset || within(resetBox) && Math.abs(resetBox.top - button.top) < 2 &&
                    resetBox.left >= button.right && fitsText(reset)) &&
                fitsText(submit) && bar.scrollWidth <= bar.clientWidth + 1 &&
                row.scrollWidth <= row.clientWidth + 1;
            return ok ? '' : JSON.stringify({ width: bounds.width, scroll: bar.scrollWidth,
                filters: filters.map(element => element.getBoundingClientRect().toJSON()),
                search: search.toJSON(), button: button.toJSON(), reset: resetBox?.toJSON() });
        }", new { filters = expectedFilters, reset = hasReset });
        Assert.True(string.IsNullOrEmpty(result), result);
    }

    [Fact]
    public async Task QualitySearch_TwoRowsFitAllTabsAtDesktopAndMobileWidths()
    {
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Admin");
        await page.GotoAsync(fixture.BaseUrl + "/Quality#quality-incident");
        await page.SetViewportSizeAsync(320, 900);
        await AssertTwoRowSearchLayout(page.Locator("#quality-incident .table-search-bar"), 3, hasReset: false);
        await page.GotoAsync(fixture.BaseUrl + $"/Quality?ProjectId={fixture.ActiveId}&keyword=test#quality-incident");
        await page.WaitForFunctionAsync("() => location.hash === '#quality-incident'");
        Assert.Equal("Quản lý sự cố", await page.Locator("h1").InnerTextAsync());
        Assert.StartsWith("Quản lý sự cố", await page.TitleAsync());
        Assert.Equal(1, await page.Locator(".sidebar").GetByRole(AriaRole.Link, new() { Name = "Sự cố, RFI & Nghiệm thu", Exact = true }).CountAsync());
        Assert.Equal(3, await page.Locator(".module-tabs [data-quality-tab]").CountAsync());
        Assert.Equal(0, await page.Locator("select[name=QualityView]").CountAsync());
        Assert.Equal(0, await page.Locator("[data-quality-panel] h2").CountAsync());
        await page.EvaluateAsync("window.qualityLayoutSentinel = 1");
        foreach (var (label, id, filters, title, create) in new[] {
            ("Incident", "quality-incident", 3, "Quản lý sự cố", "Tạo sự cố"),
            ("Rfi", "quality-rfi", 2, "Quản lý RFI", "Tạo RFI"),
            ("Inspection", "quality-inspection", 2, "Quản lý nghiệm thu", "Tạo nghiệm thu") })
        {
            await SelectQualityView(page, label);
            Assert.Equal("page", await page.Locator($"[data-quality-tab={id}]").GetAttributeAsync("aria-current"));
            Assert.Equal(title, await page.Locator("main h1").InnerTextAsync());
            Assert.StartsWith(title, await page.TitleAsync());
            var createButtons = page.Locator("[data-quality-create]:visible");
            Assert.Equal(1, await createButtons.CountAsync());
            Assert.Equal(create, await createButtons.InnerTextAsync());
            Assert.Contains("btn-success", await createButtons.GetAttributeAsync("class"));
            Assert.Contains("text-nowrap", await createButtons.GetAttributeAsync("class"));
            Assert.Contains("%23" + id, await createButtons.GetAttributeAsync("href"), StringComparison.OrdinalIgnoreCase);
            var bar = page.Locator($"#{id} .table-search-bar");
            foreach (var width in new[] { 320, 375, 768, 1440 })
            {
                await page.SetViewportSizeAsync(width, 900);
                await AssertTwoRowSearchLayout(bar, filters, hasReset: true);
                var overflow = await page.EvaluateAsync<string>(@"() => {
                    const width = document.documentElement.clientWidth;
                    return document.documentElement.scrollWidth <= width ? '' : JSON.stringify({
                        width, scroll: document.documentElement.scrollWidth, scrollX: window.scrollX,
                        overflowing: [...document.querySelectorAll('body *')].filter(el => el.clientWidth && el.scrollWidth > el.clientWidth + 1)
                            .slice(0, 20).map(el => [el.tagName, el.id, el.className, el.clientWidth, el.scrollWidth, getComputedStyle(el).overflowX]),
                        offenders: [...document.querySelectorAll('body *')]
                            .filter(element => element.getBoundingClientRect().right + window.scrollX > width + 1)
                            .slice(0, 12).map(element => [element.tagName, element.id, element.className, Math.round(element.getBoundingClientRect().right + window.scrollX)])
                    });
                }");
                Assert.True(string.IsNullOrEmpty(overflow), overflow);
                if (width >= 768)
                    Assert.True(await createButtons.EvaluateAsync<bool>(@"button => {
                        const heading = document.querySelector('[data-quality-heading]').getBoundingClientRect();
                        const rect = button.getBoundingClientRect(), style = getComputedStyle(button);
                        return rect.top < heading.bottom && rect.bottom > heading.top &&
                            rect.left >= heading.right && style.color === 'rgb(255, 255, 255)' &&
                            style.whiteSpace === 'nowrap' && !button.className.includes('btn-outline-');
                    }"));
            }
            Assert.EndsWith("#" + id, page.Url);
        }
        Assert.Equal(1, await page.EvaluateAsync<int>("window.qualityLayoutSentinel"));
    }

    [Fact]
    public async Task InspectionHistory_DisplaysVietnameseResultsAndFilters()
    {
        int id;
        await using (var db = fixture.OpenDb())
        {
            var user = await db.Users.SingleAsync(item => item.Email == fixture.Emails["Admin"]);
            var task = new TaskEntity { ProjectId = fixture.ActiveId,
                Title = "T11-HISTORY-" + Guid.NewGuid().ToString("N"), Status = TaskStatus.PendingInspection };
            var now = DateTime.UtcNow;
            var inspection = new InspectionRequest
            {
                ProjectId = fixture.ActiveId, Task = task, RequestedById = user.Id,
                History =
                [
                    new InspectionHistory { Result = InspectionResult.Pending, ToResult = InspectionResult.Pending,
                        InspectedById = user.Id, InspectedAt = now.AddMinutes(-2), SummaryVietnamese = "Tạo yêu cầu" },
                    new InspectionHistory { Result = InspectionResult.Passed, FromResult = InspectionResult.Pending,
                        ToResult = InspectionResult.Passed, InspectedById = user.Id, InspectedAt = now.AddMinutes(-1),
                        SummaryVietnamese = "Kiểm tra đạt" },
                    new InspectionHistory { Result = InspectionResult.Failed, FromResult = InspectionResult.Passed,
                        InspectedById = user.Id, InspectedAt = now, SummaryVietnamese = "Kiểm tra không đạt" }
                ]
            };
            db.InspectionRequests.Add(inspection);
            await db.SaveChangesAsync();
            id = inspection.Id;
        }

        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Admin");
        await page.GotoAsync($"{fixture.BaseUrl}/Quality/Details/{id}?kind=Inspection#quality-detail-history");
        var panel = page.Locator("#quality-detail-history");
        await panel.WaitForAsync(new() { State = WaitForSelectorState.Visible });
        var results = panel.Locator("#inspection-history td[data-label='Kết quả']");
        Assert.Equal(new[] { "Đạt → Không đạt", "Chờ nghiệm thu → Đạt", "Chờ nghiệm thu" },
            await results.AllInnerTextsAsync());
        var filter = panel.Locator("select[name=inspectionHistoryResult]");
        Assert.Equal(new[] { "Tất cả kết quả", "Chờ nghiệm thu", "Đạt", "Không đạt" },
            await filter.Locator("option").AllInnerTextsAsync());
        Assert.DoesNotContain(".DisplayName()", await panel.InnerTextAsync());
        await page.EvaluateAsync("window.inspectionHistorySentinel = true");
        await filter.SelectOptionAsync("Passed");
        await panel.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("inspectionHistoryResult=Passed", StringComparison.Ordinal));
        Assert.Equal(new[] { "Chờ nghiệm thu → Đạt" }, await results.AllInnerTextsAsync());
        Assert.True(await page.EvaluateAsync<bool>("window.inspectionHistorySentinel === true"));
    }

    [Fact]
    public async Task QualityIndex_HeaderTracksQueryHashReloadAndHistory()
    {
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Admin");
        await page.GotoAsync(fixture.BaseUrl + "/Quality?QualityView=Rfi");
        Assert.Equal("Quản lý RFI", await page.Locator("main h1").InnerTextAsync());
        Assert.True(await page.GetByRole(AriaRole.Link, new() { Name = "Tạo RFI", Exact = true }).IsVisibleAsync());
        await page.GotoAsync(fixture.BaseUrl + "/Quality?QualityView=Rfi#quality-inspection");
        await page.WaitForURLAsync(url => url.EndsWith("#quality-inspection", StringComparison.Ordinal));
        Assert.Equal("Quản lý nghiệm thu", await page.Locator("main h1").InnerTextAsync());
        Assert.True(await page.GetByRole(AriaRole.Link, new() { Name = "Tạo nghiệm thu", Exact = true }).IsVisibleAsync());
        await page.ReloadAsync();
        await page.WaitForURLAsync(url => url.EndsWith("#quality-inspection", StringComparison.Ordinal));
        Assert.Equal("Quản lý nghiệm thu", await page.Locator("main h1").InnerTextAsync());
        await SelectQualityView(page, "Incident");
        Assert.Equal("Quản lý sự cố", await page.Locator("main h1").InnerTextAsync());
        await page.GoBackAsync();
        await page.WaitForURLAsync(url => url.EndsWith("#quality-inspection", StringComparison.Ordinal));
        await page.Locator("[data-quality-create=quality-inspection]").WaitForAsync(new() { State = WaitForSelectorState.Visible });
        Assert.Equal("Quản lý nghiệm thu", await page.Locator("main h1").InnerTextAsync());
    }

    [Fact]
    public async Task QualityFilters_ApplyOnlyOnSearchKeepTabsAndPaginateWithoutReload()
    {
        var marker = "T11-FILTER-" + Guid.NewGuid().ToString("N")[..10];
        await using (var db = fixture.OpenDb())
        {
            var user = await db.Users.SingleAsync(item => item.Email == fixture.Emails["Admin"]);
            for (var index = 0; index < 21; index++)
                db.Incidents.Add(new Incident { ProjectId = fixture.ActiveId, Title = $"{marker}-MATCH-{index:D2}",
                    Description = "Kiểm thử", ReportedById = user.Id, Status = IncidentStatus.Open, Severity = IncidentSeverity.High });
            db.Incidents.Add(new Incident { ProjectId = fixture.ActiveId, Title = $"{marker}-OTHER",
                Description = "Kiểm thử", ReportedById = user.Id, Status = IncidentStatus.Closed, Severity = IncidentSeverity.Low });
            db.Incidents.Add(new Incident { ProjectId = fixture.OutsideId, Title = $"{marker}-OUTSIDE",
                Description = "Kiểm thử", ReportedById = user.Id, Status = IncidentStatus.Open, Severity = IncidentSeverity.High });
            db.RfiRequests.AddRange(
                new RfiRequest { ProjectId = fixture.ActiveId, Subject = $"{marker}-RFI-OPEN", Question = "Q", CreatedById = user.Id, Status = RfiStatus.Open },
                new RfiRequest { ProjectId = fixture.ActiveId, Subject = $"{marker}-RFI-CLOSED", Question = "Q", CreatedById = user.Id, Status = RfiStatus.Closed });
            var task = new TaskEntity { ProjectId = fixture.ActiveId, Title = marker + "-TASK", Status = TaskStatus.InProgress };
            db.Tasks.Add(task);
            db.InspectionRequests.AddRange(
                new InspectionRequest { ProjectId = fixture.ActiveId, Task = task, RequestedById = user.Id, Result = InspectionResult.Pending },
                new InspectionRequest { ProjectId = fixture.ActiveId, Task = task, RequestedById = user.Id, Result = InspectionResult.Failed });
            await db.SaveChangesAsync();
        }
        await using var context = await fixture.Browser.NewContextAsync(new() { ViewportSize = new() { Width = 1600, Height = 900 } });
        var page = await fixture.LoginAsync(context, "Admin");
        await page.GotoAsync(fixture.BaseUrl + "/Quality#quality-incident");
        await page.WaitForFunctionAsync("() => location.hash === '#quality-incident'");
        Assert.Equal(0, await page.EvaluateAsync<int>("Math.round(window.scrollY)"));
        await page.EvaluateAsync("window.qualitySentinel = 1");
        var panel = page.Locator("#quality-incident");
        var bar = panel.Locator(".table-search-bar");
        await bar.Locator("input[type=search]").FillAsync(marker);
        await bar.Locator("select[name=ProjectId]").SelectOptionAsync(fixture.ActiveId.ToString());
        await bar.Locator("select[name=IncidentStatus]").SelectOptionAsync("Open");
        await bar.Locator("select[name=IncidentSeverity]").SelectOptionAsync("High");
        Assert.DoesNotContain("IncidentStatus=", page.Url);
        await bar.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("IncidentSeverity=High", StringComparison.Ordinal));
        Assert.Equal(1, await page.EvaluateAsync<int>("window.qualitySentinel"));
        Assert.EndsWith("#quality-incident", page.Url);
        Assert.Contains("trên tổng 21 mục", await panel.Locator(".table-pagination").InnerTextAsync());
        Assert.DoesNotContain(marker + "-OTHER", await panel.Locator("tbody").InnerTextAsync());
        Assert.DoesNotContain(marker + "-OUTSIDE", await panel.Locator("tbody").InnerTextAsync());
        var incidentRow = panel.Locator("tbody tr").Filter(new() { HasText = marker }).First;
        Assert.Equal(0, await incidentRow.Locator("td").First.Locator("a").CountAsync());
        Assert.Equal(1, await incidentRow.Locator("td").Last.GetByRole(AriaRole.Link, new() { Name = "Chi tiết", Exact = true }).CountAsync());
        await AssertQualityRowSpacing(panel);
        await AssertTwoRowSearchLayout(bar, 3, hasReset: true);
        await page.SetViewportSizeAsync(375, 900);
        await AssertTwoRowSearchLayout(bar, 3, hasReset: true);
        await page.SetViewportSizeAsync(1600, 900);
        await panel.Locator(".table-pagination").GetByRole(AriaRole.Link, new() { Name = "2", Exact = true }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("IncidentPage=2", StringComparison.OrdinalIgnoreCase));
        Assert.Contains("Hiển thị 21–21", await panel.Locator(".table-pagination").InnerTextAsync());
        Assert.Contains("IncidentSeverity=High", page.Url);
        await SelectQualityView(page, "Rfi");
        var rfi = page.Locator("#quality-rfi");
        await rfi.Locator("select[name=RfiStatus]").SelectOptionAsync("Closed");
        await rfi.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("RfiStatus=Closed", StringComparison.Ordinal));
        Assert.Contains(marker + "-RFI-CLOSED", await rfi.Locator("tbody").InnerTextAsync());
        Assert.DoesNotContain(marker + "-RFI-OPEN", await rfi.Locator("tbody").InnerTextAsync());
        Assert.Equal(1, await rfi.Locator("tbody tr").First.Locator("td").Last.GetByRole(AriaRole.Link, new() { Name = "Chi tiết", Exact = true }).CountAsync());
        await AssertQualityRowSpacing(rfi);
        Assert.Contains("IncidentSeverity=High", page.Url);
        await SelectQualityView(page, "Inspection");
        var inspection = page.Locator("#quality-inspection");
        await inspection.Locator("select[name=InspectionResult]").SelectOptionAsync("Failed");
        await inspection.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("InspectionResult=Failed", StringComparison.Ordinal));
        Assert.Contains("Không đạt", await inspection.Locator("tbody").InnerTextAsync());
        Assert.DoesNotContain("Chờ nghiệm thu", await inspection.Locator("tbody").InnerTextAsync());
        Assert.Equal(1, await inspection.Locator("tbody tr").First.Locator("td").Last.GetByRole(AriaRole.Link, new() { Name = "Chi tiết", Exact = true }).CountAsync());
        await AssertQualityRowSpacing(inspection);
        Assert.Equal(1, await page.EvaluateAsync<int>("window.qualitySentinel"));
        await inspection.GetByRole(AriaRole.Link, new() { Name = "Xóa lọc" }).ClickAsync();
        await page.WaitForFunctionAsync("() => !location.search.includes('InspectionResult=')");
        Assert.EndsWith("#quality-inspection", page.Url);
        Assert.Contains("RfiStatus=Closed", page.Url);
        Assert.Equal(400, (await context.APIRequest.GetAsync(fixture.BaseUrl + "/Quality?IncidentStatus=999")).Status);
    }

    [Fact]
    public async Task DetailInformation_HasOwnTabAndTaskLinksStayPlainAndClickable()
    {
        var marker = "T11-INFO-" + Guid.NewGuid().ToString("N")[..8];
        int taskId, incidentId, rfiId, inspectionId;
        await using (var db = fixture.OpenDb())
        {
            var user = await db.Users.SingleAsync(item => item.Email == fixture.Emails["Admin"]);
            var task = new TaskEntity { ProjectId = fixture.ActiveId, Title = marker + "-TASK",
                Status = TaskStatus.PendingInspection };
            var incident = new Incident { ProjectId = fixture.ActiveId, Task = task, Title = marker + "-INCIDENT",
                Description = marker + "-DESCRIPTION", ReportedById = user.Id };
            var rfi = new RfiRequest { ProjectId = fixture.ActiveId, Task = task, Subject = marker + "-RFI",
                Question = marker + "-QUESTION", CreatedById = user.Id,
                TaskLinks = [new RfiTaskLink { Task = task, Note = "Công việc liên quan" }] };
            var inspection = new InspectionRequest { ProjectId = fixture.ActiveId, Task = task,
                RequestedById = user.Id, ChecklistSummary = marker + "-CHECKLIST",
                AssignedAcceptanceToId = user.Id, AcceptedById = user.Id, AcceptedAt = DateTime.UtcNow,
                AcceptanceNote = marker + "-ACCEPTANCE" };
            db.AddRange(incident, rfi, inspection);
            await db.SaveChangesAsync();
            taskId = task.Id; incidentId = incident.Id; rfiId = rfi.Id; inspectionId = inspection.Id;
        }
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Admin");
        foreach (var (kind, id, summary, count) in new[] {
            ("Incident", incidentId, marker + "-DESCRIPTION", 1),
            ("Rfi", rfiId, marker + "-QUESTION", 2),
            ("Inspection", inspectionId, marker + "-CHECKLIST", 1) })
        {
            await page.GotoAsync($"{fixture.BaseUrl}/Quality/Details/{id}?kind={kind}");
            Assert.Equal(0, await page.Locator("main > .module-tabs").CountAsync());
            var info = page.Locator("#quality-detail-info");
            var tablist = page.GetByRole(AriaRole.Tablist, new() { Name = "Các mục chi tiết hồ sơ" });
            Assert.Contains("nav-tabs", await tablist.GetAttributeAsync("class"));
            Assert.DoesNotContain("nav-pills", await tablist.GetAttributeAsync("class"));
            var infoTab = tablist.GetByRole(AriaRole.Tab, new() { Name = "Chi tiết hồ sơ" });
            Assert.Equal("true", await infoTab.GetAttributeAsync("aria-selected"));
            Assert.Equal("quality-detail-info", await infoTab.GetAttributeAsync("aria-controls"));
            Assert.Equal("quality-detail-info-tab", await info.GetAttributeAsync("aria-labelledby"));
            Assert.Equal(1, await info.Locator(".card > .card-body").CountAsync());
            Assert.True(await info.IsVisibleAsync());
            Assert.Contains(summary, await info.InnerTextAsync());
            if (kind == "Inspection")
            {
                foreach (var width in new[] { 320, 768, 1280 })
                {
                    await page.SetViewportSizeAsync(width, 900);
                    Assert.True(await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth <= document.documentElement.clientWidth"));
                }
            }
            var labels = kind switch
            {
                "Incident" => new[] { "Mã hồ sơ:", "Dự án:", "Trạng thái:", "Phân loại:", "Mức độ ảnh hưởng:",
                    "Độ ưu tiên:", "Vị trí / khu vực:", "Thời điểm xảy ra:", "Hạn xử lý:", "Người lập:",
                    "Người xử lý:", "Công việc:", "Phạm vi hồ sơ:", "Mô tả:", "Nguyên nhân:", "Khắc phục:", "Thời điểm khắc phục:" },
                "Rfi" => new[] { "Mã hồ sơ:", "Dự án:", "Trạng thái:", "Câu hỏi:", "Người lập:",
                    "Thời điểm tạo:", "Người trả lời:", "Hạn phản hồi:", "Thời điểm đóng:",
                    "Công việc chính:", "Công việc liên quan:", "Ghi chú công việc:" },
                _ => new[] { "Mã hồ sơ:", "Dự án:", "Trạng thái:", "Công việc:", "WBS:",
                    "Vị trí / khu vực:", "Lịch kiểm tra:", "Người yêu cầu:", "Thời điểm yêu cầu:",
                    "Nội dung kiểm tra:", "Kết quả:", "Khắc phục:" }
            };
            var rows = kind == "Inspection"
                ? await info.Locator(".card-body > dl.row > dt").AllInnerTextsAsync()
                : await info.Locator(".card-body > p").AllInnerTextsAsync();
            if (kind == "Inspection")
                Assert.Equal(1, await info.Locator(".card-body > dl.row").CountAsync());
            foreach (var label in labels)
                Assert.Single(rows, row => kind == "Inspection" ? row == label.TrimEnd(':') : row.StartsWith(label, StringComparison.Ordinal));
            Assert.All(rows, row => Assert.DoesNotContain("·", row));
            Assert.False(await page.Locator("#quality-detail-overview").IsVisibleAsync());
            Assert.Equal(0, await page.Locator("main > h2").CountAsync());
            var links = info.Locator($"a[href='/Tasks/Details/{taskId}']");
            Assert.Equal(count, await links.CountAsync());
            foreach (var link in await links.AllAsync())
            {
                Assert.Equal(marker + "-TASK", await link.InnerTextAsync());
                Assert.True(await link.EvaluateAsync<bool>(@"link => {
                    const style = getComputedStyle(link), parent = getComputedStyle(link.parentElement);
                    return style.color === parent.color && Number(style.fontWeight) === 400 &&
                        style.textDecorationLine === 'none';
                }"));
                await link.HoverAsync();
                Assert.Equal(await link.EvaluateAsync<string>("el => getComputedStyle(el.parentElement).color"),
                    await link.EvaluateAsync<string>("el => getComputedStyle(el).color"));
            }
            await infoTab.FocusAsync();
            await infoTab.PressAsync("ArrowRight");
            Assert.False(await info.IsVisibleAsync());
            Assert.EndsWith(kind == "Rfi" ? "#quality-detail-rfi-assign" : "#quality-detail-overview", page.Url);
            Assert.Equal("false", await infoTab.GetAttributeAsync("aria-selected"));
            Assert.Equal("true", await page.Locator("[data-quality-detail-tab=quality-detail-overview]").GetAttributeAsync("aria-selected"));
            Assert.True(await page.Locator("[data-quality-detail-tab=quality-detail-overview]").EvaluateAsync<bool>("el => document.activeElement === el"));
            if (kind == "Inspection")
            {
                var acceptance = page.Locator("#quality-detail-overview .card-body > dl.row");
                Assert.Equal(new[] { "Người được giao", "Người xác nhận", "Thời điểm xác nhận", "Ghi chú nghiệm thu" },
                    await acceptance.Locator("dt").AllInnerTextsAsync());
                Assert.Contains(marker + "-ACCEPTANCE", await acceptance.InnerTextAsync());
                Assert.False(string.IsNullOrWhiteSpace(await acceptance.Locator("dd").Nth(0).InnerTextAsync()));
                Assert.False(string.IsNullOrWhiteSpace(await acceptance.Locator("dd").Nth(1).InnerTextAsync()));
            }
            await page.Locator("[data-quality-detail-tab=quality-detail-overview]").PressAsync("End");
            var lastTab = tablist.GetByRole(AriaRole.Tab).Last;
            Assert.Equal("true", await lastTab.GetAttributeAsync("aria-selected"));
            await lastTab.PressAsync("Home");
            Assert.Equal("true", await infoTab.GetAttributeAsync("aria-selected"));
            await page.ReloadAsync();
            await info.WaitForAsync(new() { State = WaitForSelectorState.Visible });
            await page.WaitForURLAsync(url => url.EndsWith("#quality-detail-info", StringComparison.Ordinal));
            Assert.Equal("page", await page.Locator("[data-quality-detail-tab=quality-detail-info]").GetAttributeAsync("aria-current"));
        }
        Assert.Equal(200, (await context.APIRequest.GetAsync($"{fixture.BaseUrl}/Tasks/Details/{taskId}")).Status);
    }

    [Fact]
    public async Task RfiActionTabs_AssignAndRespondInlinePreserveValidationAndSelection()
    {
        var marker = "T11-RFI-ACTION-" + Guid.NewGuid().ToString("N")[..8];
        int id;
        string assigneeId;
        await using (var db = fixture.OpenDb())
        {
            var admin = await db.Users.SingleAsync(item => item.Email == fixture.Emails["Admin"]);
            assigneeId = (await db.Users.SingleAsync(item => item.Email == fixture.Emails["Project Manager"])).Id;
            var rfi = new RfiRequest { ProjectId = fixture.ActiveId, Subject = marker, Question = "Cần làm rõ",
                CreatedById = admin.Id };
            db.RfiRequests.Add(rfi);
            await db.SaveChangesAsync();
            id = rfi.Id;
        }
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Admin");
        var url = $"{fixture.BaseUrl}/Quality/Details/{id}?kind=Rfi&responseAccepted=no";
        await page.GotoAsync(url + "#quality-detail-overview");
        var overview = page.Locator("#quality-detail-overview");
        var tabs = overview.GetByRole(AriaRole.Tablist, new() { Name = "Các mục xử lý RFI" });
        var assignTab = tabs.GetByRole(AriaRole.Tab, new() { Name = "Phân công phản hồi" });
        var replyTab = tabs.GetByRole(AriaRole.Tab, new() { Name = "Phản hồi phiên bản mới" });
        var assign = overview.Locator("form[action$='/UpdateRfi']").Filter(new() { Has = page.Locator("input[name=Action][value=Assign]") });
        var reply = overview.Locator("form[data-quality-rfi-response-form]");
        Assert.Equal(2, await tabs.GetByRole(AriaRole.Tab).CountAsync());
        Assert.Equal("true", await assignTab.GetAttributeAsync("aria-selected"));
        Assert.True(await assign.IsVisibleAsync());
        Assert.False(await reply.IsVisibleAsync());
        Assert.Equal(0, await overview.GetByRole(AriaRole.Link, new() { Name = "Phản hồi phiên bản mới", Exact = true }).CountAsync());
        await assign.Locator("select[name=AssignedToId]").SelectOptionAsync(assigneeId);
        await assign.Locator("input[name=DueAt]").FillAsync(DateTime.UtcNow.AddHours(7).AddDays(2).ToString("yyyy-MM-ddTHH:mm"));
        await assign.Locator("input[name=Note]").FillAsync("Giao phản hồi");
        await assign.GetByRole(AriaRole.Button, new() { Name = "Phân công phản hồi" }).ClickAsync();
        await page.Locator(".alert-success").WaitForAsync();
        await page.WaitForURLAsync(url => url.EndsWith("#quality-detail-rfi-assign", StringComparison.Ordinal));
        Assert.EndsWith("#quality-detail-rfi-assign", page.Url);
        Assert.Equal("true", await assignTab.GetAttributeAsync("aria-selected"));
        Assert.Contains("responseAccepted=no", page.Url);
        await replyTab.ClickAsync();
        Assert.True(await reply.IsVisibleAsync());
        Assert.False(await assign.IsVisibleAsync());
        Assert.Equal(1, await reply.Locator("input[name=__RequestVerificationToken]").CountAsync());
        foreach (var width in new[] { 320, 1440 })
        {
            await page.SetViewportSizeAsync(width, 900);
            Assert.True(await page.EvaluateAsync<bool>("document.documentElement.scrollWidth <= document.documentElement.clientWidth"));
        }
        await page.Locator("[data-quality-detail-tab=quality-detail-history]").ClickAsync();
        await page.Locator("[data-quality-detail-tab=quality-detail-overview]").ClickAsync();
        Assert.Equal("true", await replyTab.GetAttributeAsync("aria-selected"));
        await page.ReloadAsync();
        await reply.WaitForAsync(new() { State = WaitForSelectorState.Visible });
        Assert.Equal("true", await replyTab.GetAttributeAsync("aria-selected"));
        var stalePage = await context.NewPageAsync();
        await stalePage.GotoAsync(url + "#quality-detail-rfi-reply");
        await stalePage.Locator("#quality-rfi-reply-panel #Response").FillAsync("Phản hồi cũ");
        await reply.Locator("#Response").FillAsync("   ");
        await reply.GetByRole(AriaRole.Button, new() { Name = "Lưu phản hồi" }).ClickAsync();
        var error = reply.Locator("[data-quality-rfi-response-errors]");
        await error.WaitForAsync(new() { State = WaitForSelectorState.Visible });
        Assert.False(string.IsNullOrWhiteSpace(await error.InnerTextAsync()));
        Assert.Equal("   ", await reply.Locator("#Response").InputValueAsync());
        Assert.EndsWith("#quality-detail-rfi-reply", page.Url);
        await reply.GetByRole(AriaRole.Link, new() { Name = "Hủy", Exact = true }).ClickAsync();
        Assert.False(await error.IsVisibleAsync());
        Assert.Equal("", await reply.Locator("#Response").InputValueAsync());
        var noToken = context.APIRequest.CreateFormData();
        noToken.Append("Response", "Không có token");
        var rejected = await context.APIRequest.PostAsync($"{fixture.BaseUrl}/Quality/RespondRfi/{id}", new() { Form = noToken, MaxRedirects = 0 });
        Assert.Equal(400, rejected.Status);
        await reply.Locator("#Response").FillAsync("Phản hồi phiên bản mới");
        var saved = await page.RunAndWaitForResponseAsync(
            () => reply.GetByRole(AriaRole.Button, new() { Name = "Lưu phản hồi" }).ClickAsync(),
            response => response.Request.Method == "POST" && response.Url.Contains("/Quality/RespondRfi/", StringComparison.Ordinal));
        Assert.True(saved.Ok, $"HTTP {saved.Status}");
        var resultMessage = page.Locator("main > .alert-success, main > .alert-danger");
        await resultMessage.WaitForAsync();
        Assert.Contains("Đã ghi nhận phản hồi RFI.", await resultMessage.InnerTextAsync());
        await page.WaitForURLAsync(url => url.EndsWith("#quality-detail-rfi-reply", StringComparison.Ordinal));
        Assert.EndsWith("#quality-detail-rfi-reply", page.Url);
        Assert.Contains("responseAccepted=no", page.Url);
        Assert.Equal("true", await replyTab.GetAttributeAsync("aria-selected"));
        Assert.True(await overview.GetByRole(AriaRole.Button, new() { Name = "Chấp nhận phản hồi mới nhất và đóng" }).IsVisibleAsync());
        await stalePage.Locator("#quality-rfi-reply-panel").GetByRole(AriaRole.Button, new() { Name = "Lưu phản hồi" }).ClickAsync();
        var conflict = stalePage.Locator("main > .alert-danger");
        await conflict.WaitForAsync();
        Assert.Contains("cập nhật", await conflict.InnerTextAsync());
        await stalePage.WaitForURLAsync(current => current.EndsWith("#quality-detail-rfi-reply", StringComparison.Ordinal));
        await stalePage.CloseAsync();
        await using var check = fixture.OpenDb();
        Assert.Equal(assigneeId, (await check.RfiRequests.SingleAsync(item => item.Id == id)).AssignedToId);
        Assert.Equal("Phản hồi phiên bản mới", (await check.RfiResponses.SingleAsync(item => item.RfiRequestId == id)).ResponseText);
    }

    [Fact]
    public async Task DetailTabs_FilterIndependentlyAndKeepStateAcrossActions()
    {
        var marker = "T11-DETAIL-" + Guid.NewGuid().ToString("N")[..8];
        int id;
        await using (var db = fixture.OpenDb())
        {
            var user = await db.Users.SingleAsync(item => item.Email == fixture.Emails["Admin"]);
            var incident = new Incident { ProjectId = fixture.ActiveId, Title = marker, Description = marker,
                ReportedById = user.Id, Status = IncidentStatus.InProgress };
            for (var index = 0; index < 21; index++)
                incident.History.Add(new IncidentHistory { ActionType = "Assign", ActorDisplayName = "Test",
                    ChangedById = user.Id, FromStatus = IncidentStatus.Open, ToStatus = IncidentStatus.InProgress,
                    Note = marker + "-MATCH" });
            incident.History.Add(new IncidentHistory { ActionType = "Close", ActorDisplayName = "Test",
                ChangedById = user.Id, FromStatus = IncidentStatus.InProgress, ToStatus = IncidentStatus.Closed,
                Note = marker + "-OTHER" });
            db.Incidents.Add(incident);
            db.PunchListItems.AddRange(
                new PunchListItem { Incident = incident, Description = marker + "-OPEN", Status = PunchListStatus.Open },
                new PunchListItem { Incident = incident, Description = marker + "-VERIFIED", Status = PunchListStatus.Verified });
            for (var index = 0; index < 21; index++)
                db.PunchListItems.Add(new PunchListItem { Incident = incident, Description = marker + "-PAGE-" + index,
                    Status = PunchListStatus.InProgress });
            var document = new ProjectDocument
            {
                ProjectId = fixture.ActiveId, DocumentCode = marker, Title = "Tài liệu kiểm tra",
                Category = "Other", FileName = "evidence.pdf", StoredFileName = "evidence.pdf",
                ContentType = "application/pdf", UploadedById = user.Id, CreatedByUserId = user.Id,
                ApprovalStatus = DocumentApprovalStatus.Approved
            };
            for (var index = 1; index <= 21; index++)
            {
                var version = new DocumentVersion
                {
                    Document = document, VersionNumber = index, OriginalFileName = "evidence.pdf",
                    StoredFileName = "evidence.pdf", RelativeStoragePath = "Documents/evidence.pdf",
                    ContentType = "application/pdf", UploadedById = user.Id, CreatedByUserId = user.Id,
                    ApprovalStatus = DocumentApprovalStatus.Approved
                };
                db.QualityDocumentLinks.Add(new QualityDocumentLink
                {
                    Incident = incident, ProjectDocument = document, DocumentVersion = version, LinkedById = user.Id
                });
            }
            await db.SaveChangesAsync();
            id = incident.Id;
        }
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Admin");
        await page.GotoAsync($"{fixture.BaseUrl}/Quality/Details/{id}?kind=Incident&returnUrl=%2FQuality%3Fkeyword%3Dtest");
        await page.EvaluateAsync("window.detailSentinel = 1");
        Assert.Equal(5, await page.Locator("[data-quality-detail-tab]").CountAsync());
        Assert.Equal(0, await page.Locator("main .module-tabs").CountAsync());
        var back = page.GetByRole(AriaRole.Link, new() { Name = "Quay lại", Exact = true });
        var punchToggle = page.Locator("[data-quality-punch-toggle]");
        var evidenceToggle = page.Locator("[data-quality-evidence-toggle]");
        Assert.False(await punchToggle.IsVisibleAsync());
        Assert.False(await evidenceToggle.IsVisibleAsync());
        Assert.Contains("btn-secondary", await back.GetAttributeAsync("class"));
        Assert.Contains("w-auto", await back.GetAttributeAsync("class"));
        await page.Locator("[data-quality-detail-tab=quality-detail-history]").ClickAsync();
        var history = page.Locator("#quality-detail-history");
        await history.Locator("select[name=incidentHistoryStatus]").SelectOptionAsync("InProgress");
        await history.Locator("input[type=search]").FillAsync(marker);
        Assert.DoesNotContain("incidentHistoryStatus", page.Url);
        await history.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("incidentHistoryStatus=InProgress", StringComparison.Ordinal));
        Assert.Contains("trên tổng 21 mục", await history.Locator(".table-pagination").InnerTextAsync());
        Assert.DoesNotContain(marker + "-OTHER", await history.Locator("#incident-history").InnerTextAsync());
        await page.SetViewportSizeAsync(320, 900);
        await AssertTwoRowSearchLayout(history.Locator(".table-search-bar"), 1, hasReset: true);
        Assert.True(await history.Locator("#incident-history").EvaluateAsync<bool>("el => el.scrollWidth <= el.clientWidth"));
        await history.Locator(".table-pagination").GetByRole(AriaRole.Link, new() { Name = "2", Exact = true }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("incidentHistoryPage=2", StringComparison.OrdinalIgnoreCase));
        await page.Locator("[data-quality-detail-tab=quality-detail-punch]").ClickAsync();
        var punch = page.Locator("#quality-detail-punch");
        var add = punch.Locator("form[action$='/SavePunchItem']").Filter(new() { Has = page.Locator("textarea[name=Description]") });
        Assert.True(await punchToggle.IsVisibleAsync());
        Assert.False(await add.IsVisibleAsync());
        Assert.Equal("false", await punchToggle.GetAttributeAsync("aria-expanded"));
        Assert.Equal(1, await add.Locator("input[name=__RequestVerificationToken]").CountAsync());
        await page.ReloadAsync();
        await punchToggle.WaitForAsync(new() { State = WaitForSelectorState.Visible });
        Assert.False(await add.IsVisibleAsync());
        foreach (var panel in new[] { "quality-detail-info", "quality-detail-overview", "quality-detail-history", "quality-detail-evidence" })
        {
            await page.Locator($"[data-quality-detail-tab={panel}]").ClickAsync();
            Assert.False(await punchToggle.IsVisibleAsync());
        }
        await page.Locator("[data-quality-detail-tab=quality-detail-punch]").ClickAsync();
        Assert.True(await punchToggle.IsVisibleAsync());
        Assert.True(await punchToggle.EvaluateAsync<bool>(@"button => {
            const back = button.parentElement.querySelector('a');
            const a = button.getBoundingClientRect(), b = back.getBoundingClientRect();
            return back.textContent.trim() === 'Quay lại' && Math.abs(a.top - b.top) < 1 &&
                b.left - a.right >= 7 && b.left - a.right <= 9;
        }"));
        await punchToggle.ClickAsync();
        Assert.True(await add.IsVisibleAsync());
        Assert.Equal("true", await punchToggle.GetAttributeAsync("aria-expanded"));
        await add.Locator("textarea[name=Description]").FillAsync("Không lưu");
        await punch.Locator("select[name=punchStatus]").SelectOptionAsync("InProgress");
        await punch.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("punchStatus=InProgress", StringComparison.Ordinal));
        await punch.Locator(".table-pagination").GetByRole(AriaRole.Link, new() { Name = "2", Exact = true }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("punchPage=2", StringComparison.OrdinalIgnoreCase));
        Assert.Equal("Không lưu", await add.Locator("textarea[name=Description]").InputValueAsync());
        Assert.True(await punch.EvaluateAsync<bool>("panel => panel.lastElementChild.matches('.table-pagination')"));
        await punch.Locator("select[name=punchStatus]").SelectOptionAsync("Open");
        await punch.Locator("input[type=search]").FillAsync(marker);
        await punch.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("punchStatus=Open", StringComparison.Ordinal));
        Assert.Contains("incidentHistoryPage=2", page.Url, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(marker + "-OPEN", await punch.Locator("#punch-list").InnerTextAsync());
        Assert.DoesNotContain(marker + "-VERIFIED", await punch.Locator("#punch-list").InnerTextAsync());
        Assert.Equal("Không lưu", await add.Locator("textarea[name=Description]").InputValueAsync());
        Assert.True(await punch.EvaluateAsync<bool>(@"panel => {
            const form = panel.querySelector('form:has(textarea[name=Description])');
            const pagination = panel.querySelector('.table-pagination');
            return panel.lastElementChild === pagination &&
                !!(form.compareDocumentPosition(pagination) & Node.DOCUMENT_POSITION_FOLLOWING);
        }"));
        foreach (var width in new[] { 320, 375, 1440 })
        {
            await page.SetViewportSizeAsync(width, 900);
            await AssertTwoRowSearchLayout(punch.Locator(".table-search-bar"), 1, hasReset: true);
            var overflow = await page.EvaluateAsync<string>(@"() => {
                const width = document.documentElement.clientWidth;
                return document.documentElement.scrollWidth <= width ? '' : JSON.stringify({ width, scroll: document.documentElement.scrollWidth, body: document.body.scrollWidth, scrollX: window.scrollX, offenders: [...document.querySelectorAll('body *')]
                    .filter(element => element.getBoundingClientRect().right + window.scrollX > width + 1)
                    .slice(0, 15).map(element => [element.tagName, element.className, Math.round(element.getBoundingClientRect().right),
                        element.parentElement.className, getComputedStyle(element.parentElement).overflowX,
                        element.parentElement.clientWidth, element.parentElement.scrollWidth]) });
            }");
            Assert.True(string.IsNullOrEmpty(overflow), overflow);
        }
        await add.GetByRole(AriaRole.Button, new() { Name = "Hủy", Exact = true }).ClickAsync();
        Assert.False(await add.IsVisibleAsync());
        Assert.Equal("false", await punchToggle.GetAttributeAsync("aria-expanded"));
        Assert.Equal("", await add.Locator("textarea[name=Description]").InputValueAsync());
        await punchToggle.ClickAsync();
        await add.Locator("textarea[name=Description]").FillAsync(marker + "-NEW");
        await add.GetByRole(AriaRole.Button, new() { Name = "Thêm đầu việc" }).ClickAsync();
        await page.WaitForLoadStateAsync(LoadState.Load);
        await page.WaitForURLAsync(url => url.EndsWith("#quality-detail-punch", StringComparison.Ordinal));
        Assert.Contains("punchStatus=Open", page.Url);
        Assert.Contains("incidentHistoryPage=2", page.Url, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(marker + "-NEW", await page.Locator("#punch-list").InnerTextAsync());
        await page.SetViewportSizeAsync(320, 900);
        await page.Locator("[data-quality-detail-tab=quality-detail-evidence]").ClickAsync();
        var evidence = page.Locator("#quality-detail-evidence");
        Assert.Equal(1, await evidence.Locator("select[name=evidenceStatus]").CountAsync());
        var evidenceForm = evidence.Locator("form[action$='/LinkDocument']");
        Assert.True(await evidenceToggle.IsVisibleAsync());
        Assert.Equal(0, await evidence.Locator("[data-quality-evidence-toggle]").CountAsync());
        Assert.True(await evidenceToggle.EvaluateAsync<bool>(@"button => {
            const back = button.nextElementSibling;
            const a = button.getBoundingClientRect(), b = back.getBoundingClientRect();
            return back.textContent.trim() === 'Quay lại' && Math.abs(a.top - b.top) < 1 &&
                b.left - a.right >= 7 && b.left - a.right <= 9;
        }"));
        await page.ReloadAsync();
        await evidenceToggle.WaitForAsync(new() { State = WaitForSelectorState.Visible });
        foreach (var panel in new[] { "quality-detail-info", "quality-detail-overview", "quality-detail-history", "quality-detail-punch" })
        {
            await page.Locator($"[data-quality-detail-tab={panel}]").ClickAsync();
            Assert.False(await evidenceToggle.IsVisibleAsync());
        }
        await page.Locator("[data-quality-detail-tab=quality-detail-evidence]").ClickAsync();
        Assert.True(await evidenceToggle.IsVisibleAsync());
        Assert.False(await evidenceForm.IsVisibleAsync());
        Assert.Equal("false", await evidenceToggle.GetAttributeAsync("aria-expanded"));
        Assert.Equal(1, await evidenceForm.Locator("input[name=__RequestVerificationToken]").CountAsync());
        await evidenceToggle.ClickAsync();
        Assert.True(await evidenceForm.IsVisibleAsync());
        Assert.Equal("true", await evidenceToggle.GetAttributeAsync("aria-expanded"));
        await evidenceForm.Locator("input[name=Note]").FillAsync("Không lưu");
        await evidenceForm.GetByRole(AriaRole.Button, new() { Name = "Hủy", Exact = true }).ClickAsync();
        Assert.False(await evidenceForm.IsVisibleAsync());
        Assert.Equal("", await evidenceForm.Locator("input[name=Note]").InputValueAsync());
        await evidenceToggle.ClickAsync();
        await evidenceToggle.ClickAsync();
        Assert.False(await evidenceForm.IsVisibleAsync());
        await evidenceToggle.ClickAsync();
        Assert.True(await evidence.EvaluateAsync<bool>(@"panel => {
            const form = panel.querySelector('form[action$=""/LinkDocument""]');
            const pagination = panel.querySelector('.table-pagination');
            return panel.lastElementChild === pagination &&
                !!(form.compareDocumentPosition(pagination) & Node.DOCUMENT_POSITION_FOLLOWING);
        }"));
        await evidenceForm.Locator("input[name=Note]").FillAsync("Ghi chú chưa lưu");
        await evidence.Locator("select[name=evidenceStatus]").SelectOptionAsync("Approved");
        await evidence.Locator("input[type=search]").FillAsync(marker);
        await evidence.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("evidenceStatus=Approved", StringComparison.Ordinal));
        Assert.Contains("trên tổng 21 mục", await evidence.Locator(".table-pagination").InnerTextAsync());
        await evidence.Locator(".table-pagination").GetByRole(AriaRole.Link, new() { Name = "2", Exact = true }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("evidencePage=2", StringComparison.OrdinalIgnoreCase));
        Assert.Single(await evidence.Locator("#quality-evidence tbody tr").AllAsync());
        Assert.Equal("Ghi chú chưa lưu", await evidenceForm.Locator("input[name=Note]").InputValueAsync());
        await evidence.Locator("input[type=search]").FillAsync("không tìm thấy");
        await evidence.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("kh%C3%B4ng", StringComparison.OrdinalIgnoreCase));
        await AssertTwoRowSearchLayout(evidence.Locator(".table-search-bar"), 1, hasReset: true);
        Assert.Contains("punchStatus=Open", page.Url);
        Assert.Contains("Không tìm thấy dữ liệu", await evidence.InnerTextAsync());
        Assert.Equal(1, await evidence.Locator("#quality-evidence table tbody tr td[colspan='5']").CountAsync());
        Assert.True(await evidenceForm.IsVisibleAsync());
        Assert.Equal("Ghi chú chưa lưu", await evidenceForm.Locator("input[name=Note]").InputValueAsync());
        Assert.True(await evidence.EvaluateAsync<bool>("panel => panel.lastElementChild.matches('.table-pagination')"));
        await evidence.GetByRole(AriaRole.Link, new() { Name = "Xóa lọc" }).ClickAsync();
        await page.WaitForURLAsync(url => !url.Contains("evidenceKeyword=", StringComparison.Ordinal));
        Assert.Contains("punchStatus=Open", page.Url);
        await page.ReloadAsync();
        await page.Locator("#quality-detail-evidence").WaitForAsync(new() { State = WaitForSelectorState.Visible });
        Assert.EndsWith("#quality-detail-evidence", page.Url);
        Assert.False(await evidenceForm.IsVisibleAsync());
    }

    [Fact]
    public async Task RespondRfi_HidesModuleTabsAndKeepsResponseForm()
    {
        var marker = "T11-RESPOND-" + Guid.NewGuid().ToString("N")[..8];
        int id;
        await using (var db = fixture.OpenDb())
        {
            var user = await db.Users.SingleAsync(item => item.Email == fixture.Emails["Admin"]);
            var rfi = new RfiRequest { ProjectId = fixture.ActiveId, CreatedById = user.Id,
                Subject = marker, Question = marker + "-question" };
            db.RfiRequests.Add(rfi);
            await db.SaveChangesAsync();
            id = rfi.Id;
        }
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Admin");
        await page.GotoAsync($"{fixture.BaseUrl}/Quality/RespondRfi/{id}?returnUrl=%2FQuality%23quality-rfi");
        Assert.Equal(0, await page.Locator("main .module-tabs").CountAsync());
        Assert.Equal("Phản hồi RFI", await page.Locator("main h1").InnerTextAsync());
        Assert.Contains(marker + "-question", await page.Locator("main").InnerTextAsync());
        var form = page.Locator("main form[method=post]");
        Assert.Equal(1, await form.Locator("input[name=__RequestVerificationToken]").CountAsync());
        Assert.Equal(1, await form.Locator("textarea[name=Response]").CountAsync());
        var save = form.GetByRole(AriaRole.Button, new() { Name = "Lưu phản hồi" });
        var cancel = form.GetByRole(AriaRole.Link, new() { Name = "Hủy" });
        Assert.Contains("btn-primary", await save.GetAttributeAsync("class"));
        Assert.Contains("text-nowrap", await save.GetAttributeAsync("class"));
        Assert.Contains("btn-secondary", await cancel.GetAttributeAsync("class"));
        Assert.Contains("text-nowrap", await cancel.GetAttributeAsync("class"));
        Assert.Equal("/Quality#quality-rfi", await cancel.GetAttributeAsync("href"));
    }

    [Fact]
    public async Task RfiDetail_HistoryAndResponsesHaveIndependentFilters()
    {
        var marker = "T11-RFI-TABS-" + Guid.NewGuid().ToString("N")[..8];
        int id;
        await using (var db = fixture.OpenDb())
        {
            var user = await db.Users.SingleAsync(item => item.Email == fixture.Emails["Admin"]);
            var rfi = new RfiRequest { ProjectId = fixture.ActiveId, CreatedById = user.Id,
                Subject = marker, Question = marker };
            rfi.Responses.Add(new RfiResponse { RevisionNo = 1, ResponseText = marker + "-ACCEPTED",
                ActorDisplayName = "Test", IsAccepted = true });
            rfi.Responses.Add(new RfiResponse { RevisionNo = 2, ResponseText = marker + "-PENDING",
                ActorDisplayName = "Test", IsAccepted = false });
            rfi.History.Add(new RfiHistory { ActionType = "Close", ActorDisplayName = "Test", ChangedById = user.Id,
                FromStatus = RfiStatus.Answered, ToStatus = RfiStatus.Closed, Note = marker + "-CLOSED" });
            rfi.History.Add(new RfiHistory { ActionType = "Assign", ActorDisplayName = "Test", ChangedById = user.Id,
                FromStatus = RfiStatus.Open, ToStatus = RfiStatus.Open, Note = marker + "-OPEN" });
            for (var index = 3; index <= 22; index++)
            {
                rfi.Responses.Add(new RfiResponse { RevisionNo = index, ResponseText = marker + "-PENDING-" + index,
                    ActorDisplayName = "Test", IsAccepted = false });
                rfi.History.Add(new RfiHistory { ActionType = "Close", ActorDisplayName = "Test", ChangedById = user.Id,
                    FromStatus = RfiStatus.Answered, ToStatus = RfiStatus.Closed, Note = marker + "-CLOSED-" + index });
            }
            db.RfiRequests.Add(rfi);
            await db.SaveChangesAsync();
            id = rfi.Id;
        }
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Admin");
        await page.GotoAsync($"{fixture.BaseUrl}/Quality/Details/{id}?kind=Rfi#quality-detail-history");
        var panel = page.Locator("#quality-detail-history");
        await panel.WaitForAsync(new() { State = WaitForSelectorState.Visible });
        await page.EvaluateAsync("window.rfiHistorySentinel = true");
        var responsesPanel = panel.Locator("#quality-rfi-responses-panel");
        var historyPanel = panel.Locator("#quality-rfi-history-panel");
        var responsesTab = panel.GetByRole(AriaRole.Tab, new() { Name = "Các phiên bản phản hồi" });
        var historyTab = panel.GetByRole(AriaRole.Tab, new() { Name = "Lịch sử RFI" });
        Assert.Equal(2, await panel.Locator("[data-quality-rfi-tab]").CountAsync());
        Assert.True(await responsesPanel.IsVisibleAsync());
        Assert.False(await historyPanel.IsVisibleAsync());
        Assert.Equal("true", await responsesTab.GetAttributeAsync("aria-selected"));
        foreach (var child in new[] { responsesPanel, historyPanel })
            Assert.True(await child.EvaluateAsync<bool>("el => el.lastElementChild.matches('.table-pagination')"));
        Assert.Equal(0, await page.Locator("[data-quality-detail-tab=quality-detail-punch]").CountAsync());
        Assert.Equal(0, await page.Locator("[data-quality-punch-toggle]").CountAsync());
        var responses = responsesPanel.Locator(".table-search-bar");
        await responses.Locator("select[name=responseAccepted]").SelectOptionAsync("no");
        Assert.DoesNotContain("responseAccepted=", page.Url);
        await responses.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("responseAccepted=no", StringComparison.Ordinal));
        Assert.EndsWith("#quality-detail-rfi-responses", page.Url);
        Assert.Contains(marker + "-PENDING", await panel.Locator("#rfi-responses").InnerTextAsync());
        Assert.DoesNotContain(marker + "-ACCEPTED", await panel.Locator("#rfi-responses").InnerTextAsync());
        await page.SetViewportSizeAsync(320, 900);
        await AssertTwoRowSearchLayout(responses, 3, hasReset: true);
        await responsesPanel.Locator(".table-pagination").GetByRole(AriaRole.Link, new() { Name = "2", Exact = true }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("responsePage=2", StringComparison.OrdinalIgnoreCase));
        Assert.Contains("responseAccepted=no", page.Url);
        Assert.Equal("2", await responsesPanel.Locator(".table-pagination [aria-current=page]").InnerTextAsync());
        await historyTab.ClickAsync();
        Assert.EndsWith("#quality-detail-rfi-history", page.Url);
        Assert.True(await historyPanel.IsVisibleAsync());
        Assert.False(await responsesPanel.IsVisibleAsync());
        Assert.Equal("true", await historyTab.GetAttributeAsync("aria-selected"));
        var history = historyPanel.Locator(".table-search-bar");
        await history.Locator("select[name=rfiHistoryStatus]").SelectOptionAsync("Closed");
        Assert.DoesNotContain("rfiHistoryStatus=", page.Url);
        await history.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("rfiHistoryStatus=Closed", StringComparison.Ordinal));
        Assert.EndsWith("#quality-detail-rfi-history", page.Url);
        await AssertTwoRowSearchLayout(history, 3, hasReset: true);
        Assert.True(await page.EvaluateAsync<bool>("document.documentElement.scrollWidth <= document.documentElement.clientWidth"));
        Assert.Contains(marker + "-CLOSED", await panel.Locator("#rfi-history").InnerTextAsync());
        Assert.DoesNotContain(marker + "-OPEN", await panel.Locator("#rfi-history").InnerTextAsync());
        Assert.Contains("responseAccepted=no", page.Url);
        Assert.Contains("responsePage=2", page.Url, StringComparison.OrdinalIgnoreCase);
        await historyPanel.Locator(".table-pagination").GetByRole(AriaRole.Link, new() { Name = "2", Exact = true }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("rfiHistoryPage=2", StringComparison.OrdinalIgnoreCase));
        Assert.Contains("responsePage=2", page.Url, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("2", await historyPanel.Locator(".table-pagination [aria-current=page]").InnerTextAsync());
        Assert.EndsWith("#quality-detail-rfi-history", page.Url);
        Assert.True(await page.EvaluateAsync<bool>("window.rfiHistorySentinel === true"));
        await page.ReloadAsync();
        Assert.True(await historyPanel.IsVisibleAsync());
        Assert.False(await responsesPanel.IsVisibleAsync());
        Assert.Equal("2", await historyPanel.Locator(".table-pagination [aria-current=page]").InnerTextAsync());
        await page.Locator("[data-quality-detail-tab=quality-detail-info]").ClickAsync();
        await page.Locator("[data-quality-detail-tab=quality-detail-history]").ClickAsync();
        Assert.True(await historyPanel.IsVisibleAsync());
        await historyTab.FocusAsync();
        await historyTab.PressAsync("ArrowLeft");
        Assert.True(await responsesPanel.IsVisibleAsync());
        Assert.Contains("responsePage=2", page.Url, StringComparison.OrdinalIgnoreCase);
        await page.EvaluateAsync("history.back()");
        await page.WaitForFunctionAsync("() => location.hash === '#quality-detail-rfi-history'");
        await historyPanel.WaitForAsync(new() { State = WaitForSelectorState.Visible });
        await page.EvaluateAsync("history.forward()");
        await page.WaitForFunctionAsync("() => location.hash === '#quality-detail-rfi-responses'", null, new() { Timeout = 8000 });
        await responsesPanel.WaitForAsync(new() { State = WaitForSelectorState.Visible });
        Assert.EndsWith("#quality-detail-rfi-responses", page.Url);
        await historyTab.ClickAsync();
        await history.GetByRole(AriaRole.Link, new() { Name = "Xóa lọc" }).ClickAsync();
        await page.WaitForURLAsync(url => !url.Contains("rfiHistoryStatus=", StringComparison.Ordinal));
        Assert.Contains("responseAccepted=no", page.Url);
        Assert.EndsWith("#quality-detail-rfi-history", page.Url);
        Assert.Equal("", await history.Locator("select[name=rfiHistoryStatus]").InputValueAsync());
        Assert.Contains("trên tổng 22 mục", await historyPanel.Locator(".table-pagination").InnerTextAsync());
        await page.GotoAsync($"{fixture.BaseUrl}/Quality/Details/{id}?kind=Rfi#rfi-history");
        Assert.True(await historyPanel.IsVisibleAsync());
    }

    [Fact]
    public async Task RfiDetail_HistoryTablesFilterActorsEventsAndSortIndependently()
    {
        var marker = "T11-RFI-FILTER-" + Guid.NewGuid().ToString("N")[..8];
        var longResponse = marker + new string('x', 500);
        int id;
        await using (var db = fixture.OpenDb())
        {
            var user = await db.Users.SingleAsync(item => item.Email == fixture.Emails["Admin"]);
            var rfi = new RfiRequest { ProjectId = fixture.ActiveId, CreatedById = user.Id,
                Subject = marker, Question = marker };
            rfi.Responses.Add(new RfiResponse { RevisionNo = 1, ResponseText = longResponse,
                ActorDisplayName = "Lan", IsLegacy = true, RespondedAt = null });
            rfi.Responses.Add(new RfiResponse { RevisionNo = 2, ResponseText = marker + "-MINH",
                ActorDisplayName = "Minh", IsAccepted = true });
            rfi.Responses.Add(new RfiResponse { RevisionNo = 3, ResponseText = marker + "-LAN",
                ActorDisplayName = "Lan" });
            rfi.History.Add(new RfiHistory { ActionType = "Created", ActorDisplayName = "Lan", ChangedById = user.Id,
                FromStatus = RfiStatus.Open, ToStatus = RfiStatus.Open, Note = marker + "-CREATED" });
            rfi.History.Add(new RfiHistory { ActionType = "DocumentLinked", ActorDisplayName = "Minh", ChangedById = user.Id,
                FromStatus = RfiStatus.Answered, ToStatus = RfiStatus.Closed, Note = marker + "-LINKED" });
            rfi.History.Add(new RfiHistory { ActionType = "OldCustomEvent", ActorDisplayName = "Lan", ChangedById = user.Id,
                FromStatus = RfiStatus.Open, ToStatus = RfiStatus.Open, Note = marker + "-CUSTOM" });
            db.RfiRequests.Add(rfi);
            await db.SaveChangesAsync();
            id = rfi.Id;
        }
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Admin");
        await page.GotoAsync($"{fixture.BaseUrl}/Quality/Details/{id}?kind=Rfi#quality-detail-history");
        var responsesPanel = page.Locator("#quality-rfi-responses-panel");
        var historyPanel = page.Locator("#quality-rfi-history-panel");
        var responses = responsesPanel.Locator(".table-search-bar");
        var responseRows = responsesPanel.Locator("#rfi-responses tbody tr");
        Assert.Equal(0, await responses.Locator(".table-search-reset").CountAsync());
        Assert.Contains("Phiên bản 3", await responseRows.First.InnerTextAsync());
        Assert.Equal(3, await responseRows.CountAsync());

        await responses.Locator("[name=responseAccepted]").SelectOptionAsync("no");
        await responses.Locator("[name=responseActor]").SelectOptionAsync("Lan");
        await responses.Locator("[name=responseSort]").SelectOptionAsync("oldest");
        await responses.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("responseSort=oldest", StringComparison.Ordinal));
        Assert.Equal(2, await responseRows.CountAsync());
        Assert.Contains("Phiên bản 1", await responseRows.First.InnerTextAsync());
        Assert.Contains("Dữ liệu cũ", await responseRows.First.InnerTextAsync());
        Assert.Equal(longResponse, await responseRows.First.Locator("[title]").GetAttributeAsync("title"));
        Assert.DoesNotContain(marker + "-MINH", await responsesPanel.Locator("#rfi-responses").InnerTextAsync());
        Assert.True(await page.EvaluateAsync<bool>("document.documentElement.scrollWidth <= document.documentElement.clientWidth"));
        await page.SetViewportSizeAsync(320, 900);
        Assert.True(await page.EvaluateAsync<bool>("document.documentElement.scrollWidth <= document.documentElement.clientWidth"));
        await page.SetViewportSizeAsync(1280, 900);

        await page.GetByRole(AriaRole.Tab, new() { Name = "Lịch sử RFI" }).ClickAsync();
        var history = historyPanel.Locator(".table-search-bar");
        await history.Locator("[name=rfiHistoryStatus]").SelectOptionAsync("Closed");
        await history.Locator("[name=rfiHistoryActor]").SelectOptionAsync("Minh");
        await history.Locator("[name=rfiHistoryEvent]").SelectOptionAsync("DocumentLinked");
        await history.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("rfiHistoryEvent=DocumentLinked", StringComparison.Ordinal));
        Assert.Contains("responseSort=oldest", page.Url);
        Assert.Contains("responseActor=Lan", page.Url);
        Assert.Single(await historyPanel.Locator("#rfi-history tbody tr").AllAsync());
        Assert.Contains(marker + "-LINKED", await historyPanel.Locator("#rfi-history").InnerTextAsync());
        Assert.DoesNotContain(marker + "-CREATED", await historyPanel.Locator("#rfi-history").InnerTextAsync());

        await history.Locator("[name=rfiHistoryStatus]").SelectOptionAsync("");
        await history.Locator("[name=rfiHistoryActor]").SelectOptionAsync("Lan");
        Assert.Equal("OldCustomEvent", await history.Locator("[name=rfiHistoryEvent] option[value=OldCustomEvent]").InnerTextAsync());
        await history.Locator("[name=rfiHistoryEvent]").SelectOptionAsync("OldCustomEvent");
        await history.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("rfiHistoryEvent=OldCustomEvent", StringComparison.Ordinal));
        Assert.Contains(marker + "-CUSTOM", await historyPanel.Locator("#rfi-history").InnerTextAsync());
        await history.Locator("input[type=search]").FillAsync("không tìm thấy");
        await history.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
        await page.WaitForURLAsync(url => url.Contains("rfiHistoryKeyword=kh", StringComparison.Ordinal));
        Assert.Contains("Không tìm thấy dữ liệu phù hợp", await historyPanel.Locator("#rfi-history").InnerTextAsync());
        await history.Locator(".table-search-reset").ClickAsync();
        await page.WaitForURLAsync(url => !url.Contains("rfiHistoryEvent=", StringComparison.Ordinal));
        Assert.Contains("responseSort=oldest", page.Url);
        Assert.Equal(3, await historyPanel.Locator("#rfi-history tbody tr").CountAsync());
        await page.SetViewportSizeAsync(320, 900);
        Assert.True(await page.EvaluateAsync<bool>("document.documentElement.scrollWidth <= document.documentElement.clientWidth"));
    }

    [Fact]
    public async Task CreateForms_HideModuleTabsAndKeepValidationAndButtons()
    {
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Project Manager");
        foreach (var (path, title, submitLabel) in new[] {
            ("/Quality/CreateIncident", "Tạo sự cố", "Lưu"),
            ("/Quality/CreateRfi", "Tạo yêu cầu làm rõ (RFI)", "Lưu RFI"),
            ("/Quality/CreateInspection", "Tạo yêu cầu nghiệm thu", "Tạo yêu cầu"),
            ("/Cost/Create", "Lập chi phí", "Lưu nháp"),
            ("/Budget/Create", "Đề xuất dự toán", "Lưu nháp") })
        {
            await page.GotoAsync(fixture.BaseUrl + path);
            Assert.Equal(0, await page.Locator("main .module-tabs").CountAsync());
            Assert.Equal(title, await page.Locator("main h1").InnerTextAsync());
            var form = page.Locator("main form[method=post]");
            Assert.Equal(1, await form.Locator("input[name=__RequestVerificationToken]").CountAsync());
            var submit = form.GetByRole(AriaRole.Button, new() { Name = submitLabel, Exact = true });
            var cancel = form.GetByRole(AriaRole.Link, new() { Name = "Hủy", Exact = true });
            foreach (var action in new[] { submit, cancel })
                Assert.True(await action.EvaluateAsync<bool>(@"el => {
                    const style = getComputedStyle(el);
                    return el.classList.contains('text-white') && el.classList.contains('text-nowrap') &&
                        el.classList.contains('w-auto') && !el.className.includes('btn-outline-') &&
                        style.color === 'rgb(255, 255, 255)' && style.backgroundColor !== 'rgba(0, 0, 0, 0)';
                }"));
            Assert.Contains("btn-secondary", await cancel.GetAttributeAsync("class"));
            var submitClass = await submit.GetAttributeAsync("class");
            Assert.True(submitClass!.Contains("btn-primary", StringComparison.Ordinal) ||
                submitClass.Contains("btn-success", StringComparison.Ordinal));
            await page.SetViewportSizeAsync(320, 900);
            var overflow = await page.EvaluateAsync<string>(@"() => {
                const width = document.documentElement.clientWidth;
                return document.documentElement.scrollWidth <= width ? '' : JSON.stringify({
                    width, scroll: document.documentElement.scrollWidth,
                    offenders: [...document.querySelectorAll('body *')].filter(el =>
                        el.getBoundingClientRect().right + window.scrollX > width + 1)
                        .slice(0, 12).map(el => [el.tagName, el.className, Math.round(el.getBoundingClientRect().right + window.scrollX)])
                });
            }");
            Assert.True(string.IsNullOrEmpty(overflow), path + " " + overflow);
            if (path == "/Budget/Create")
            {
                await page.Locator("#add-allocation").ClickAsync();
                Assert.Equal(1, await page.Locator("#budget-allocations .allocation-row").CountAsync());
                Assert.True(await page.EvaluateAsync<bool>("document.documentElement.scrollWidth <= document.documentElement.clientWidth"));
                await page.Locator("#budget-allocations .remove-row").ClickAsync();
                Assert.Equal(0, await page.Locator("#budget-allocations .allocation-row").CountAsync());
            }
            var actionUrl = new Uri(new Uri(fixture.BaseUrl), (await form.GetAttributeAsync("action"))!).ToString();
            Assert.Equal(400, (await context.APIRequest.PostAsync(actionUrl, new() { MaxRedirects = 0 })).Status);
            await form.EvaluateAsync("form => form.noValidate = true");
            await page.RunAndWaitForResponseAsync(() => submit.ClickAsync(),
                response => response.Request.Method == "POST" && response.Url == actionUrl);
            await page.Locator(".validation-summary-errors").WaitForAsync();
            Assert.Equal(0, await page.Locator("main .module-tabs").CountAsync());
            Assert.Equal(1, await page.Locator("main form[method=post] input[name=__RequestVerificationToken]").CountAsync());
        }
    }

    [Fact]
    public async Task QualityForms_CancelWithoutSavingAndKeepListState()
    {
        var marker = "T11-CANCEL-" + Guid.NewGuid().ToString("N")[..8];
        int incidentId, rfiId, inspectionId;
        await using (var db = fixture.OpenDb())
        {
            var user = await db.Users.SingleAsync(item => item.Email == fixture.Emails["Site Manager"]);
            var incident = new Incident { ProjectId = fixture.ActiveId, Title = marker, Description = marker,
                ReportedById = user.Id, Status = IncidentStatus.InProgress };
            var rfi = new RfiRequest { ProjectId = fixture.ActiveId, Subject = marker, Question = marker, CreatedById = user.Id };
            var task = new TaskEntity { ProjectId = fixture.ActiveId, Title = marker, Status = TaskStatus.PendingInspection };
            var inspection = new InspectionRequest { ProjectId = fixture.ActiveId, Task = task, RequestedById = user.Id };
            db.AddRange(incident, rfi, inspection);
            await db.SaveChangesAsync();
            incidentId = incident.Id; rfiId = rfi.Id; inspectionId = inspection.Id;
        }
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Admin");
        var posts = 0;
        page.Request += (_, request) => {
            if (request.Method == "POST" && new Uri(request.Url).AbsolutePath.StartsWith("/Quality", StringComparison.OrdinalIgnoreCase))
                Interlocked.Increment(ref posts);
        };
        var list = $"/Quality?keyword={marker}&ProjectId={fixture.ActiveId}#quality-incident";
        foreach (var (link, field, tab) in new[] { ("Tạo sự cố", "#Title", "incident"), ("Tạo RFI", "#Subject", "rfi"), ("Tạo nghiệm thu", "#ChecklistSummary", "inspection") })
        {
            await page.GotoAsync(fixture.BaseUrl + list.Replace("#quality-incident", "#quality-" + tab, StringComparison.Ordinal));
            await page.GetByRole(AriaRole.Link, new() { Name = link, Exact = true }).ClickAsync();
            await page.Locator(field).FillAsync("Không lưu");
            var form = page.Locator("main form[method=post]");
            Assert.True(await form.EvaluateAsync<bool>(@"form => {
                const button = form.querySelector('button[type=submit]'), cancel = button?.nextElementSibling;
                const valid = element => {
                    const style = getComputedStyle(element), range = document.createRange();
                    range.selectNodeContents(element);
                    return style.color === 'rgb(255, 255, 255)' && style.backgroundColor !== 'rgba(0, 0, 0, 0)' &&
                        Math.abs(element.getBoundingClientRect().width - range.getBoundingClientRect().width -
                            parseFloat(style.paddingLeft) - parseFloat(style.paddingRight) -
                            parseFloat(style.borderLeftWidth) - parseFloat(style.borderRightWidth)) < 2;
                };
                return cancel?.textContent.trim() === 'Hủy' && valid(button) && valid(cancel) &&
                    Math.abs(button.getBoundingClientRect().top - cancel.getBoundingClientRect().top) < 1;
            }"));
            await form.GetByRole(AriaRole.Link, new() { Name = "Hủy", Exact = true }).ClickAsync();
            await page.WaitForLoadStateAsync(LoadState.Load);
            await page.WaitForURLAsync(url => url.Contains("keyword=" + marker, StringComparison.Ordinal) &&
                url.EndsWith("#quality-" + tab, StringComparison.Ordinal));
        }
        foreach (var (kind, id) in new[] { ("Incident", incidentId), ("Rfi", rfiId), ("Inspection", inspectionId) })
        {
            var detail = $"/Quality/Details/{id}?kind={kind}&returnUrl={Uri.EscapeDataString(list)}";
            await page.GotoAsync(fixture.BaseUrl + detail);
            await page.Locator("[data-quality-detail-tab=quality-detail-overview]").ClickAsync();
            Assert.True(await page.Locator("main form[method=post]").EvaluateAllAsync<bool>(@"forms =>
                forms.length > 0 && forms.every(form => [...form.querySelectorAll('button[type=submit], button:not([type])')]
                    .every(button => button.nextElementSibling?.textContent.trim() === 'Hủy' &&
                        getComputedStyle(button).color === 'rgb(255, 255, 255)' &&
                        !button.className.includes('outline')))"));
            var firstForm = page.Locator("main form[method=post]").First;
            await firstForm.GetByRole(AriaRole.Link, new() { Name = "Hủy", Exact = true }).First.ClickAsync();
            Assert.Contains("returnUrl=", page.Url);
        }
        await page.GotoAsync(fixture.BaseUrl + "/Quality/CreateIncident?returnUrl=https%3A%2F%2Fexample.com");
        Assert.Equal("/Quality", await page.GetByRole(AriaRole.Link, new() { Name = "Hủy", Exact = true }).GetAttributeAsync("href"));
        Assert.Equal(0, posts);
    }

    [Fact]
    public async Task InspectionPrint_RequiresVisibleLinkedMinutesForDirector()
    {
        const string email = "pd.demo@example.invalid";
        var password = "Test1-" + Guid.NewGuid().ToString("N");
        int repairId, missingId, documentId, versionId;
        string directorId;
        await using (var db = fixture.OpenDb())
        {
            var director = new ApplicationUser
            {
                UserName = email, NormalizedUserName = email.ToUpperInvariant(),
                Email = email, NormalizedEmail = email.ToUpperInvariant(),
                EmailConfirmed = true, SecurityStamp = Guid.NewGuid().ToString(), IsActive = true
            };
            director.PasswordHash = new PasswordHasher<ApplicationUser>().HashPassword(director, password);
            var roleId = await db.Roles.Where(role => role.Name == RoleNames.ProjectDirector).Select(role => role.Id).SingleAsync();
            var manager = await db.Users.SingleAsync(user => user.Email == fixture.Emails["Project Manager"]);
            var verifier = await db.Users.SingleAsync(user => user.Email == fixture.Emails["Supervising Engineer"]);
            db.Users.Add(director);
            db.UserRoles.Add(new IdentityUserRole<string> { UserId = director.Id, RoleId = roleId });
            db.ProjectMembers.Add(new ProjectMember { ProjectId = fixture.ActiveId, UserId = director.Id });
            var document = new ProjectDocument
            {
                ProjectId = fixture.ActiveId, DocumentCode = "PRINT-" + Guid.NewGuid().ToString("N"),
                Title = "Biên bản mẫu", Category = "Other", FileName = "minutes.pdf",
                StoredFileName = "minutes.pdf", ContentType = "application/pdf",
                UploadedById = manager.Id, CreatedByUserId = manager.Id, ApprovalStatus = DocumentApprovalStatus.Approved,
                Versions = [new DocumentVersion { OriginalFileName = "minutes.pdf", StoredFileName = "minutes.pdf",
                    RelativeStoragePath = "Documents/minutes.pdf", ContentType = "application/pdf", FileExtension = ".pdf",
                    UploadedById = manager.Id, CreatedByUserId = manager.Id, ApprovalStatus = DocumentApprovalStatus.Approved,
                    VersionNumber = 1 }]
            };
            db.ProjectDocuments.Add(document);
            await db.SaveChangesAsync();
            InspectionRequest Inspection(string suffix) => new()
            {
                ProjectId = fixture.ActiveId,
                Task = new TaskEntity { ProjectId = fixture.ActiveId, Title = "PRINT-" + suffix + Guid.NewGuid().ToString("N"),
                    Status = TaskStatus.Completed },
                RequestedById = manager.Id, InspectedById = verifier.Id, AcceptedById = verifier.Id,
                Result = InspectionResult.Passed, AcceptedAt = DateTime.UtcNow,
                AcceptanceDocumentVersionId = document.Versions.Single().Id
            };
            var repair = Inspection("repair");
            var missing = Inspection("missing");
            db.InspectionRequests.AddRange(repair, missing);
            await db.SaveChangesAsync();
            repairId = repair.Id;
            missingId = missing.Id;
            directorId = director.Id;
            documentId = document.Id;
            versionId = document.Versions.Single().Id;
        }

        await using var context = await fixture.Browser.NewContextAsync();
        var page = await context.NewPageAsync();
        await page.GotoAsync(fixture.BaseUrl + "/Identity/Account/Login");
        await page.Locator("#Input_Email").FillAsync(email);
        await page.Locator("#Input_Password").FillAsync(password);
        await page.Locator("form").Filter(new() { Has = page.Locator("#Input_Password") })
            .Locator("button[type=submit]").ClickAsync();
        await page.WaitForURLAsync(url => !url.Contains("/Account/Login", StringComparison.OrdinalIgnoreCase));
        var printUrl = $"{fixture.BaseUrl}/Quality/Print/{repairId}";
        var deniedBefore = await context.APIRequest.GetAsync(printUrl, new() { MaxRedirects = 0 });
        Assert.Equal(302, deniedBefore.Status);
        Assert.Contains("AccessDenied", deniedBefore.Headers["location"], StringComparison.OrdinalIgnoreCase);
        await page.GotoAsync($"{fixture.BaseUrl}/Quality/Details/{repairId}?kind=Inspection#quality-detail-overview");
        var overview = page.Locator("#quality-detail-overview");
        await overview.WaitForAsync(new() { State = WaitForSelectorState.Visible });
        Assert.Equal(0, await overview.GetByRole(AriaRole.Link, new() { Name = "In / Xuất PDF biên bản A4" }).CountAsync());
        Assert.Contains("biên bản chưa được liên kết", await overview.InnerTextAsync());

        await using (var db = fixture.OpenDb())
        {
            db.QualityDocumentLinks.Add(new QualityDocumentLink { InspectionRequestId = repairId,
                ProjectDocumentId = documentId, DocumentVersionId = versionId, LinkedById = directorId });
            await db.SaveChangesAsync();
        }
        await page.ReloadAsync();
        await overview.WaitForAsync(new() { State = WaitForSelectorState.Visible });
        var printLink = overview.GetByRole(AriaRole.Link, new() { Name = "In / Xuất PDF biên bản A4" });
        Assert.True(await printLink.IsVisibleAsync());
        var popup = await page.RunAndWaitForPopupAsync(async () => await printLink.ClickAsync());
        await popup.WaitForLoadStateAsync();
        Assert.Equal(printUrl, popup.Url);
        Assert.Contains("BIÊN BẢN NGHIỆM THU CÔNG VIỆC", await popup.Locator("body").InnerTextAsync());
        Assert.Contains("Không có đầu việc khắc phục.", await popup.Locator("body").InnerTextAsync());
        Assert.Equal(0, await popup.Locator("#print-punches, button, input, form, .table-pagination").CountAsync());
        Assert.Contains("size: A4; margin: 15mm", await popup.Locator("style").InnerTextAsync());
        await using (var db = fixture.OpenDb())
        {
            for (var index = 0; index < 21; index++)
                db.PunchListItems.Add(new PunchListItem { InspectionRequestId = repairId,
                    Description = $"Đầu việc {index}", Resolution = "Đã khắc phục",
                    VerificationNote = "Đã xác minh", Status = PunchListStatus.Verified });
            await db.SaveChangesAsync();
        }
        await popup.GotoAsync(printUrl + "?printPunchKeyword=khong-khop&printPunchPage=2");
        Assert.Equal(21, await popup.Locator("#print-punches tbody tr").CountAsync());
        Assert.Contains("Đầu việc 20", await popup.Locator("#print-punches").InnerTextAsync());
        Assert.Equal(0, await popup.Locator("button, input, form, .table-pagination, .table-search-bar").CountAsync());
        await popup.EmulateMediaAsync(new() { Media = Media.Print });
        Assert.Equal(21, await popup.Locator("#print-punches tbody tr:visible").CountAsync());
        var pdf = await popup.PdfAsync(new() { PreferCSSPageSize = true });
        Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(pdf, 0, 4));
        Assert.Equal(200, (await context.APIRequest.GetAsync(printUrl, new() { MaxRedirects = 0 })).Status);
        Assert.Equal(302, (await context.APIRequest.GetAsync(
            $"{fixture.BaseUrl}/Quality/Print/{missingId}", new() { MaxRedirects = 0 })).Status);
        await page.GotoAsync($"{fixture.BaseUrl}/Quality/Details/{missingId}?kind=Inspection#quality-detail-overview");
        await overview.WaitForAsync(new() { State = WaitForSelectorState.Visible });
        Assert.Equal(0, await overview.GetByRole(AriaRole.Link, new() { Name = "In / Xuất PDF biên bản A4" }).CountAsync());
        Assert.Contains("biên bản chưa được liên kết", await overview.InnerTextAsync());
    }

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
        var directory = Path.Combine(fixture.StorageRoot, "App_Data", "Documents");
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
            foreach (var (tab, title, button, allowed) in new[] {
                ("Incident", "Quản lý sự cố", "Tạo sự cố", createIncident),
                ("Rfi", "Quản lý RFI", "Tạo RFI", createRfi),
                ("Inspection", "Quản lý nghiệm thu", "Tạo nghiệm thu", recordInspection) })
            {
                if (tab == "Rfi" && !viewRfi) continue;
                await SelectQualityView(page, tab);
                Assert.Equal(title, await page.Locator("main h1").InnerTextAsync());
                Assert.Equal(allowed ? 1 : 0, await page.GetByRole(AriaRole.Link, new() { Name = button, Exact = true }).CountAsync());
                Assert.Equal(allowed ? 1 : 0, await page.Locator("[data-quality-create]:visible").CountAsync());
            }
            Assert.Equal(1, await page.Locator("[data-quality-tab=quality-incident]").CountAsync());
            Assert.Equal(viewRfi ? 1 : 0, await page.Locator("[data-quality-tab=quality-rfi]").CountAsync());
            Assert.Equal(1, await page.Locator("[data-quality-tab=quality-inspection]").CountAsync());
            Assert.True(await page.Locator("h1").EvaluateAsync<bool>(@"heading => {
                const buttons = [...heading.parentElement.querySelectorAll('a.btn')].filter(button => !button.hidden);
                return buttons.every((button, index) => {
                    const style = getComputedStyle(button), rect = button.getBoundingClientRect();
                    const range = document.createRange();
                    range.selectNodeContents(button);
                    return style.color === 'rgb(255, 255, 255)' && style.backgroundColor !== 'rgba(0, 0, 0, 0)' &&
                        Math.abs(rect.width - range.getBoundingClientRect().width - parseFloat(style.paddingLeft) -
                            parseFloat(style.paddingRight) - parseFloat(style.borderLeftWidth) - parseFloat(style.borderRightWidth)) < 2 &&
                        (!index || rect.left - buttons[index - 1].getBoundingClientRect().right >= 7);
                });
            }"));
            var matching = await context.APIRequest.GetAsync($"{fixture.BaseUrl}/Quality?Keyword={marker}&IncidentStatus=Open&IncidentSeverity=Medium");
            var matchingHtml = await matching.TextAsync();
            Assert.Equal(role != "Client Representative", matchingHtml.Contains($"{marker}-INCIDENT", StringComparison.Ordinal));
            Assert.Equal(role == "Admin", matchingHtml.Contains($"{marker}-OUTSIDE", StringComparison.Ordinal));
            var excluded = await context.APIRequest.GetAsync($"{fixture.BaseUrl}/Quality?Keyword={marker}&IncidentStatus=Open&IncidentSeverity=High");
            Assert.DoesNotContain($"{marker}-INCIDENT", await excluded.TextAsync());
            var html = await page.Locator("main").TextContentAsync() ?? "";
            Assert.Equal(role != "Client Representative", html.Contains($"{marker}-INCIDENT", StringComparison.Ordinal));
            Assert.Equal(viewRfi, html.Contains($"{marker}-RFI", StringComparison.Ordinal));
            Assert.Contains($"{marker}-TASK", html);
            Assert.Equal(role == "Client Representative" ? 404 : 200,
                (await context.APIRequest.GetAsync($"{fixture.BaseUrl}/Quality/Details/{incidentId}?kind=Incident", new() { MaxRedirects = 0 })).Status);
            Assert.Equal(viewRfi ? 200 : 404,
                (await context.APIRequest.GetAsync($"{fixture.BaseUrl}/Quality/Details/{rfiId}?kind=Rfi", new() { MaxRedirects = 0 })).Status);
            Assert.Equal(role == "Admin" ? 200 : 404,
                (await context.APIRequest.GetAsync($"{fixture.BaseUrl}/Quality/Details/{outsideId}?kind=Incident", new() { MaxRedirects = 0 })).Status);
            if (viewRfi)
            {
                await page.GotoAsync($"{fixture.BaseUrl}/Quality/Details/{rfiId}?kind=Rfi#quality-detail-history");
                Assert.Equal(2, await page.Locator("[data-quality-rfi-tab]").CountAsync());
                await page.Locator("[data-quality-rfi-tab=quality-detail-rfi-history]").ClickAsync();
                Assert.True(await page.Locator("#quality-rfi-history-panel").IsVisibleAsync());
                await page.Locator("[data-quality-detail-tab=quality-detail-overview]").ClickAsync();
                Assert.Equal(recordInspection ? 1 : 0, await page.Locator("#quality-rfi-assign-panel form[action$='/UpdateRfi']").CountAsync());
                Assert.Equal(1, await page.Locator("#quality-rfi-reply-panel form[data-quality-rfi-response-form]").CountAsync());
            }
            await page.GotoAsync($"{fixture.BaseUrl}/Quality/Details/{pendingId}?kind=Inspection");
            Assert.Equal(5, await page.Locator("[data-quality-detail-tab]").CountAsync());
            Assert.Equal(recordInspection ? 1 : 0, await page.Locator("[data-quality-punch-toggle]").CountAsync());
            Assert.Equal(recordInspection ? 1 : 0, await page.Locator("#quality-punch-form").CountAsync());
            Assert.Equal(recordInspection ? 1 : 0, await page.Locator("form[action$='/RecordInspection']").CountAsync());
            Assert.Equal(0, await page.GetByRole(AriaRole.Link, new() { Name = "In / Xuất PDF biên bản A4" }).CountAsync());
            foreach (var panelId in new[] { "quality-detail-evidence", "quality-detail-punch" })
            {
                var detailPanel = page.Locator($"#{panelId}");
                Assert.True(await detailPanel.EvaluateAsync<bool>(@"panel => {
                    const pagination = panel.querySelector('.table-pagination');
                    const form = panel.querySelector('form.card');
                    return panel.lastElementChild === pagination &&
                        (!form || !!(form.compareDocumentPosition(pagination) & Node.DOCUMENT_POSITION_FOLLOWING));
                }"));
            }
            await page.Locator("[data-quality-detail-tab=quality-detail-evidence]").ClickAsync();
            await page.EvaluateAsync("window.qualityPaginationCheck = true");
            var evidencePanel = page.Locator("#quality-detail-evidence");
            await evidencePanel.Locator("input[type=search]").FillAsync(marker);
            await evidencePanel.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
            await page.WaitForURLAsync($"**/*evidenceKeyword={marker}*");
            Assert.True(await page.EvaluateAsync<bool>("window.qualityPaginationCheck === true"));
            Assert.True(await evidencePanel.EvaluateAsync<bool>("panel => panel.lastElementChild.matches('.table-pagination')"));
            await page.GotoAsync($"{fixture.BaseUrl}/Quality/Details/{acceptedId}?kind=Inspection");
            Assert.Equal(0, await page.Locator("[data-quality-evidence-toggle]").CountAsync());
            Assert.Equal(0, await page.Locator("#quality-evidence-form").CountAsync());
            Assert.Equal(0, await page.Locator("[data-quality-punch-toggle]").CountAsync());
            await page.Locator("[data-quality-detail-tab=quality-detail-overview]").ClickAsync();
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
        await page.Locator("[data-quality-detail-tab=quality-detail-overview]").ClickAsync();
        Assert.Contains("UTC+07", await page.Locator("main").InnerTextAsync());
        var assign = page.Locator("form[action$='/UpdateIncident']:has(input[name=Action][value=Assign])");
        string workerId;
        await using (var db = fixture.OpenDb()) workerId = (await db.Users.SingleAsync(item => item.Email == fixture.Emails["Worker"])).Id;
        await assign.Locator("select[name=AssignedToId]").SelectOptionAsync(workerId);
        await assign.Locator("input[name=DueAt]").FillAsync(DateTime.UtcNow.AddHours(7).AddDays(1).ToString("yyyy-MM-ddTHH:mm"));
        await assign.GetByRole(AriaRole.Button, new() { Name = "Phân công xử lý" }).ClickAsync();
        await page.Locator(".alert-success").WaitForAsync();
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
        await page.Locator("[data-quality-detail-tab=quality-detail-history]").ClickAsync();
        Assert.Contains("Đã làm rõ thông số", await page.Locator("main").InnerTextAsync());
        await page.Locator("[data-quality-detail-tab=quality-detail-overview]").ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Chấp nhận phản hồi mới nhất và đóng" }).ClickAsync();
        await page.Locator(".alert-success").WaitForAsync();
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
        await page.Locator("[data-quality-detail-tab=quality-detail-overview]").ClickAsync();
        var record = page.Locator("form[action$='/RecordInspection']");
        await record.Locator("select[name=Result]").SelectOptionAsync("Passed");
        await record.Locator("input[name=Notes]").FillAsync("Đạt yêu cầu kỹ thuật");
        await record.GetByRole(AriaRole.Button, new() { Name = "Lưu kết quả kiểm tra" }).ClickAsync();
        await page.GotoAsync(url);
        int versionId, documentId;
        var fileName = $"{marker}.pdf";
        var directory = Path.Combine(fixture.StorageRoot, "App_Data", "Documents");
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
                documentId = document.Id;
                versionId = document.Versions.Single().Id;
            }
            await page.ReloadAsync();
            await page.Locator("[data-quality-detail-tab=quality-detail-evidence]").ClickAsync();
            var evidence = page.Locator("form[action$='/LinkDocument']");
            await page.Locator("[data-quality-evidence-toggle]").ClickAsync();
            await evidence.Locator("select[name=DocumentVersionId]").SelectOptionAsync(versionId.ToString());
            var note = "Minh chứng kiểm tra " + new string('x', 350);
            await evidence.Locator("input[name=Note]").FillAsync(note);
            await evidence.GetByRole(AriaRole.Button, new() { Name = "Liên kết minh chứng" }).ClickAsync();
            var evidencePanel = page.Locator("#quality-detail-evidence");
            await evidencePanel.WaitForAsync(new() { State = WaitForSelectorState.Visible });
            await evidencePanel.Locator("select[name=evidenceStatus]").SelectOptionAsync("Approved");
            await evidencePanel.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
            await page.WaitForURLAsync(url => url.Contains("evidenceStatus=Approved", StringComparison.Ordinal));
            Assert.Contains(marker.ToLowerInvariant(), await evidencePanel.Locator("#quality-evidence").InnerTextAsync());
            var evidenceRow = evidencePanel.Locator($"#quality-evidence tbody tr:has(a[href='/Documents/Details/{documentId}'])");
            var documentLink = evidenceRow.Locator("td[data-label='Mã / Tài liệu'] a");
            Assert.EndsWith($"/Documents/Details/{documentId}", await documentLink.GetAttributeAsync("href"));
            Assert.Contains(marker, await documentLink.TextContentAsync());
            Assert.Equal("lowercase", await documentLink.EvaluateAsync<string>("el => getComputedStyle(el).textTransform"));
            Assert.True(await documentLink.EvaluateAsync<bool>(@"el => {
                const style = getComputedStyle(el);
                return style.color === getComputedStyle(document.body).color &&
                    style.textDecorationLine === 'none' && style.fontWeight === '400';
            }"));
            var detailsPage = await verifierContext.NewPageAsync();
            await detailsPage.GotoAsync(url + "#quality-detail-evidence");
            await detailsPage.Locator($"#quality-evidence a[href='/Documents/Details/{documentId}']").ClickAsync();
            await detailsPage.WaitForURLAsync($"**/Documents/Details/{documentId}");
            await detailsPage.CloseAsync();
            var noteCell = evidenceRow.Locator("td[data-label='Ghi chú'] .text-truncate");
            Assert.Equal(note, await noteCell.TextContentAsync());
            Assert.Equal(note, await noteCell.GetAttributeAsync("title"));
            Assert.True(await noteCell.EvaluateAsync<bool>("el => el.scrollWidth > el.clientWidth"));
            Assert.DoesNotContain("Minh chứng kiểm tra", await evidenceRow.Locator("td[data-label='Mã / Tài liệu']").InnerTextAsync());
            Assert.Contains("Đã phê duyệt", await evidenceRow.InnerTextAsync());
            Assert.Contains("version=1", await evidenceRow.GetByRole(AriaRole.Link, new() { Name = "Xem", Exact = true }).GetAttributeAsync("href"));
            Assert.Contains("version=1", await evidenceRow.GetByRole(AriaRole.Link, new() { Name = "Tải", Exact = true }).GetAttributeAsync("href"));
            foreach (var width in new[] { 320, 768, 1440 })
            {
                await page.SetViewportSizeAsync(width, 900);
                Assert.True(await page.EvaluateAsync<bool>("document.documentElement.scrollWidth <= document.documentElement.clientWidth"));
                Assert.True(await evidencePanel.Locator("#quality-evidence").EvaluateAsync<bool>("el => el.scrollWidth <= el.clientWidth"));
            }
            await page.Locator("[data-quality-detail-tab=quality-detail-punch]").ClickAsync();
            var add = page.Locator("form[action$='/SavePunchItem']").Filter(new() { Has = page.Locator("textarea[name=Description]") });
            await page.Locator("[data-quality-punch-toggle]").ClickAsync();
            await add.Locator("textarea[name=Description]").FillAsync("Hoàn thiện tồn tại");
            await add.GetByRole(AriaRole.Button, new() { Name = "Thêm đầu việc" }).ClickAsync();
            var assign = page.Locator("form[action$='/SavePunchItem']:has(input[name=Status][value=InProgress])");
            await assign.Locator("select[name=AssignedToId]").SelectOptionAsync(workerId);
            await assign.Locator("input[name=DueDate]").FillAsync(DateTime.UtcNow.AddHours(7).AddDays(1).ToString("yyyy-MM-ddTHH:mm"));
            await assign.GetByRole(AriaRole.Button, new() { Name = "Phân công / chuyển giao" }).ClickAsync();
            await page.Locator("[data-quality-detail-tab=quality-detail-overview]").ClickAsync();
            var acceptance = page.Locator("form[action$='/AcceptInspection']");
            await acceptance.Locator("select[name=DocumentVersionId]").SelectOptionAsync(versionId.ToString());
            await acceptance.GetByRole(AriaRole.Button, new() { Name = "Xác nhận nghiệm thu chính thức" }).ClickAsync();
            Assert.Contains("chưa được xác minh", await page.Locator(".alert-danger").InnerTextAsync());
            await using var workerContext = await fixture.Browser.NewContextAsync();
            var workerPage = await fixture.LoginAsync(workerContext, "Worker");
            await workerPage.GotoAsync(url);
            await workerPage.Locator("[data-quality-detail-tab=quality-detail-punch]").ClickAsync();
            var resolve = workerPage.Locator("form[action$='/SavePunchItem']:has(input[name=Status][value=Resolved])");
            await resolve.Locator("input[name=Note]").FillAsync("Đã hoàn thiện");
            await resolve.GetByRole(AriaRole.Button, new() { Name = "Báo khắc phục" }).ClickAsync();
            Assert.Equal(0, await workerPage.Locator("form[action$='/SavePunchItem']:has(input[name=Status][value=Verified])").CountAsync());
            await page.ReloadAsync();
            await page.Locator("[data-quality-detail-tab=quality-detail-punch]").ClickAsync();
            var verify = page.Locator("form[action$='/SavePunchItem']:has(input[name=Status][value=Verified])");
            await verify.Locator("input[name=Note]").FillAsync("Đã kiểm tra độc lập");
            await verify.GetByRole(AriaRole.Button, new() { Name = "Xác minh", Exact = true }).ClickAsync();
            await page.Locator("[data-quality-detail-tab=quality-detail-overview]").ClickAsync();
            acceptance = page.Locator("form[action$='/AcceptInspection']");
            await acceptance.Locator("select[name=DocumentVersionId]").SelectOptionAsync(versionId.ToString());
            await acceptance.GetByRole(AriaRole.Button, new() { Name = "Xác nhận nghiệm thu chính thức" }).ClickAsync();
            await page.Locator(".alert-success").WaitForAsync();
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
