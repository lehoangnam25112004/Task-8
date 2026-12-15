using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using Task = System.Threading.Tasks.Task;

namespace WbsUi.Tests;

public sealed class Task07UiTests(WbsUiFixture fixture) : IClassFixture<WbsUiFixture>
{
    [Theory]
    [InlineData("Admin", true, true, true, 3)]
    [InlineData("Project Director", true, true, true, 3)]
    [InlineData("Project Manager", true, false, true, 2)]
    [InlineData("Site Manager", false, false, true, 1)]
    [InlineData("Supervising Engineer", false, false, true, 1)]
    [InlineData("Worker", false, false, true, 1)]
    [InlineData("Materials Staff", false, false, false, 0)]
    [InlineData("Client Representative", false, false, false, 0)]
    public async Task EightRoles_MenuEndpointsAndTeamScope(
        string role, bool readsEmployees, bool managesHr, bool readsTeams, int visibleTeams)
    {
        var marker = "HR-ROLE-" + Guid.NewGuid().ToString("N");
        var setup = await PrepareAsync(marker);
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, role);
        await page.GotoAsync(fixture.BaseUrl);
        var personnel = page.Locator("nav[aria-label='Điều hướng chính']")
            .GetByRole(AriaRole.Link, new() { Name = "Nhân sự & Đội thi công", Exact = true });
        Assert.Equal(readsEmployees || readsTeams ? 1 : 0, await personnel.CountAsync());
        if (readsEmployees || readsTeams)
        {
            Assert.Equal(readsEmployees ? "/Employees" : "/Teams", await personnel.GetAttributeAsync("href"));
            await personnel.ClickAsync();
            Assert.Equal(readsEmployees ? 1 : 0, await page.Locator(".module-tabs a[href='/Employees']").CountAsync());
            Assert.Equal(readsTeams ? 1 : 0, await page.Locator(".module-tabs a[href='/Teams']").CountAsync());
            Assert.Equal(managesHr ? 1 : 0, await page.Locator("main a[href='/Departments']").CountAsync());
        }
        var token = await page.Locator("form[action*='/Account/Logout'] input[name='__RequestVerificationToken']").InputValueAsync();
        foreach (var (path, allowed) in new[]
        {
            ("/Employees", readsEmployees), ("/Employees/Create", managesHr),
            ("/Departments", managesHr), ("/Departments/Create", managesHr),
            ("/Teams/Create", managesHr || role == "Project Manager")
        })
            Assert.Equal(allowed ? 200 : 403,
                (await context.APIRequest.GetAsync(fixture.BaseUrl + path, new() { MaxRedirects = 0 })).Status);
        var response = await context.APIRequest.GetAsync($"{fixture.BaseUrl}/Teams?keyword={marker}",
            new() { MaxRedirects = 0 });
        Assert.Equal(readsTeams ? 200 : 403, response.Status);
        if (readsTeams)
        {
            await page.GotoAsync($"{fixture.BaseUrl}/Teams?keyword={marker}");
            Assert.Equal(visibleTeams, await page.Locator("section[data-team-id]").CountAsync());
            Assert.Equal(managesHr || role == "Project Manager" ? visibleTeams - (role == "Project Manager" ? 1 : 0) : 0,
                await page.GetByRole(AriaRole.Link, new() { Name = "Sửa đội", Exact = true }).CountAsync());
        }
        if (!managesHr)
        {
            foreach (var path in new[] { "/Employees/Create", $"/Employees/Edit/{setup.WorkerId}", "/Departments/Create" })
                Assert.Equal(403, (await PostAsync(context, path, token, new()
                    { ["EmployeeCode"] = "FORBIDDEN", ["Name"] = "FORBIDDEN" })).Status);
        }
        if (!managesHr && role != "Project Manager")
        {
            Assert.Equal(403, (await PostAsync(context, "/Teams/AddMember", token, new()
                { ["TeamId"] = setup.OwnTeam.ToString(), ["EmployeeId"] = setup.WorkerId.ToString() })).Status);
            Assert.Equal(403, (await PostAsync(context, "/Teams/RemoveMember", token, new()
                { ["teamMemberId"] = setup.MembershipId.ToString() })).Status);
        }
        if (role == "Project Manager")
        {
            Assert.Equal(403, (await context.APIRequest.GetAsync(
                $"{fixture.BaseUrl}/Teams/Edit/{setup.OutsideTeam}", new() { MaxRedirects = 0 })).Status);
            Assert.Equal(403, (await PostAsync(context, "/Teams/AddMember", token, new()
                { ["TeamId"] = setup.OutsideTeam.ToString(), ["EmployeeId"] = setup.WorkerId.ToString() })).Status);
        }
    }

    [Fact]
    public async Task Admin_DepartmentAndEmployeeForms_PreserveInactiveUserAndShowValidation()
    {
        var marker = "HR-FORM-" + Guid.NewGuid().ToString("N");
        var setup = await PrepareAsync(marker);
        string userId;
        await using (var db = fixture.OpenDb())
        {
            var user = new ApplicationUser { UserName = marker, FullName = marker, IsActive = true };
            db.Users.Add(user);
            await db.SaveChangesAsync();
            userId = user.Id;
        }
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Admin");
        await page.GotoAsync($"{fixture.BaseUrl}/Departments/Create");
        await page.Locator("#Name").FillAsync(marker);
        await page.GetByRole(AriaRole.Button, new() { Name = "Lưu", Exact = true }).ClickAsync();
        Assert.Contains("Đã lưu phòng ban", await page.Locator(".alert-success").InnerTextAsync());
        int departmentId;
        await using (var db = fixture.OpenDb())
            departmentId = (await db.Departments.SingleAsync(d => d.Name == marker)).Id;
        await page.GotoAsync($"{fixture.BaseUrl}/Departments/Create");
        await page.Locator("#Name").FillAsync(marker.ToLowerInvariant());
        await page.GetByRole(AriaRole.Button, new() { Name = "Lưu", Exact = true }).ClickAsync();
        Assert.Contains("đã tồn tại", await page.Locator(".validation-summary-errors").InnerTextAsync());
        await page.GotoAsync($"{fixture.BaseUrl}/Employees/Create");
        Assert.Contains("jquery.validate", await page.ContentAsync());
        await page.Locator("#EmployeeCode").FillAsync(marker.ToLowerInvariant());
        await page.Locator("#UserId").SelectOptionAsync(userId);
        await page.Locator("#DepartmentId").SelectOptionAsync(departmentId.ToString());
        await page.Locator("#Phone").FillAsync("0912345678");
        await page.GetByRole(AriaRole.Button, new() { Name = "Lưu", Exact = true }).ClickAsync();
        Assert.Contains("Đã tạo hồ sơ", await page.Locator(".alert-success").InnerTextAsync());
        int employeeId;
        await using (var db = fixture.OpenDb())
        {
            employeeId = (await db.Employees.SingleAsync(e => e.UserId == userId)).Id;
            (await db.Users.SingleAsync(u => u.Id == userId)).IsActive = false;
            await db.SaveChangesAsync();
        }
        await page.GotoAsync($"{fixture.BaseUrl}/Employees/Edit/{employeeId}");
        Assert.Contains("[Tài khoản đã khóa]", await page.Locator("#UserId option:checked").InnerTextAsync());
        await page.Locator("#Phone").FillAsync("0999999999");
        await page.GetByRole(AriaRole.Button, new() { Name = "Lưu", Exact = true }).ClickAsync();
        Assert.Contains("Đã cập nhật", await page.Locator(".alert-success").InnerTextAsync());
        await using var verify = fixture.OpenDb();
        var saved = await verify.Employees.SingleAsync(e => e.Id == employeeId);
        Assert.Equal(userId, saved.UserId);
        Assert.Equal("0999999999", saved.Phone);
        Assert.Equal(marker.ToUpperInvariant(), saved.EmployeeCode);
        Assert.True(await verify.TeamMembers.AnyAsync(m => m.Id == setup.MembershipId && m.IsActive));
    }

    [Fact]
    public async Task Admin_TeamMembershipLifecycle_UsesFormsAndKeepsHistoricalStages()
    {
        var marker = "HR-LIFE-" + Guid.NewGuid().ToString("N");
        var setup = await PrepareAsync(marker);
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Admin");
        await page.GotoAsync($"{fixture.BaseUrl}/Teams/Create");
        await page.Locator("#Name").FillAsync(marker + "-New");
        await page.Locator("#ProjectId").SelectOptionAsync(fixture.ActiveId.ToString());
        await page.GetByRole(AriaRole.Button, new() { Name = "Lưu", Exact = true }).ClickAsync();
        Assert.Contains("Đã lưu đội", await page.Locator(".alert-success").InnerTextAsync());
        int teamId;
        await using (var db = fixture.OpenDb())
            teamId = (await db.ConstructionTeams.SingleAsync(t => t.Name == marker + "-New")).Id;
        var team = page.Locator($"section[data-team-id='{teamId}']");
        await team.Locator("select[name=EmployeeId]").SelectOptionAsync(setup.WorkerId.ToString());
        await team.GetByRole(AriaRole.Button, new() { Name = "Thêm thành viên", Exact = true }).ClickAsync();
        Assert.Contains("Đã thêm thành viên", await page.Locator(".alert-success").InnerTextAsync());
        await page.GotoAsync($"{fixture.BaseUrl}/Teams/Edit/{teamId}");
        await page.Locator("#LeaderId").SelectOptionAsync(setup.WorkerId.ToString());
        await page.GetByRole(AriaRole.Button, new() { Name = "Lưu", Exact = true }).ClickAsync();
        await page.Locator($"section[data-team-id='{teamId}']")
            .GetByRole(AriaRole.Button, new() { Name = "Gỡ thành viên", Exact = true }).ClickAsync();
        Assert.Contains("Đã kết thúc tư cách", await page.Locator(".alert-success").InnerTextAsync());
        Assert.Contains("Chưa chỉ định", await page.Locator($"section[data-team-id='{teamId}']").InnerTextAsync());
        await page.Locator($"section[data-team-id='{teamId}'] select[name=EmployeeId]").SelectOptionAsync(setup.WorkerId.ToString());
        await page.Locator($"section[data-team-id='{teamId}']")
            .GetByRole(AriaRole.Button, new() { Name = "Thêm thành viên", Exact = true }).ClickAsync();
        await page.GotoAsync($"{fixture.BaseUrl}/Teams/Edit/{teamId}");
        await page.Locator("#IsActive").UncheckAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Lưu", Exact = true }).ClickAsync();
        await using var verify = fixture.OpenDb();
        var stages = await verify.TeamMembers.Where(m => m.TeamId == teamId).ToListAsync();
        Assert.Equal(2, stages.Count);
        Assert.All(stages, m => { Assert.False(m.IsActive); Assert.NotNull(m.LeftAt); });
        Assert.False((await verify.ConstructionTeams.SingleAsync(t => t.Id == teamId)).IsActive);
    }

    [Fact]
    public async Task ProjectManager_EmployeeFiltersPaginationAndPrivacy()
    {
        var marker = "HR-PAGE-" + Guid.NewGuid().ToString("N");
        await PrepareAsync(marker);
        await using (var db = fixture.OpenDb())
        {
            for (var index = 0; index < 25; index++)
            {
                var user = new ApplicationUser { UserName = marker + index, FullName = marker + index, IsActive = true };
                db.Users.Add(user);
                db.Employees.Add(new()
                {
                    EmployeeCode = "P-" + Guid.NewGuid().ToString("N"), UserId = user.Id,
                    Phone = "0988888888", DepartmentId = 1, IsActive = index != 24
                });
            }
            await db.SaveChangesAsync();
        }
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Project Manager");
        await page.GotoAsync($"{fixture.BaseUrl}/Employees?keyword={marker}&departmentId=1");
        Assert.Equal(20, await page.Locator("tbody tr").CountAsync());
        Assert.DoesNotContain("0988888888", await page.Locator("table").InnerTextAsync());
        Assert.DoesNotContain("Liên hệ", await page.Locator("thead").InnerTextAsync());
        Assert.Equal(0, await page.GetByRole(AriaRole.Link, new() { Name = "Tạo hồ sơ nhân viên" }).CountAsync());
        Assert.Equal(0, await page.GetByRole(AriaRole.Link, new() { Name = "Sửa", Exact = true }).CountAsync());
        await page.GetByRole(AriaRole.Link, new() { Name = "Sau »", Exact = true }).ClickAsync();
        Assert.Equal(4, await page.Locator("tbody tr").CountAsync());
        Assert.Contains("keyword=", page.Url);
        Assert.Contains("departmentId=1", page.Url);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task TeamFiltersAndPagination_KeepProjectStatusAndKeyword(bool active)
    {
        var marker = "HR-TEAM-PAGE-" + Guid.NewGuid().ToString("N");
        await using (var db = fixture.OpenDb())
        {
            for (var index = 0; index < 21; index++)
                db.ConstructionTeams.Add(new()
                {
                    Name = marker + "-" + index.ToString("D2"), ProjectId = fixture.ActiveId,
                    IsActive = active
                });
            db.ConstructionTeams.Add(new()
                { Name = marker + "-other-status", ProjectId = fixture.ActiveId, IsActive = !active });
            db.ConstructionTeams.Add(new()
                { Name = marker + "-outside", ProjectId = fixture.OutsideId, IsActive = active });
            await db.SaveChangesAsync();
        }
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Admin");
        await page.GotoAsync(fixture.BaseUrl + "/Teams");
        await page.Locator(".table-search-bar input[type=search]").FillAsync(marker);
        await page.GetByRole(AriaRole.Spinbutton, new() { Name = "Mã dự án", Exact = true })
            .FillAsync(fixture.ActiveId.ToString());
        await page.GetByRole(AriaRole.Combobox, new() { Name = "Trạng thái đội", Exact = true })
            .SelectOptionAsync(active ? "true" : "false");
        await page.Locator(".table-search-bar button[type=submit]").ClickAsync();
        Assert.Equal(20, await page.Locator("section[data-team-id]").CountAsync());
        await page.GetByRole(AriaRole.Link, new() { Name = "Sau »", Exact = true }).ClickAsync();
        Assert.Equal(1, await page.Locator("section[data-team-id]").CountAsync());
        Assert.Contains("keyword=", page.Url);
        Assert.Contains("projectId=" + fixture.ActiveId, page.Url);
        Assert.Contains("isactive=" + active.ToString().ToLowerInvariant(), page.Url.ToLowerInvariant());
        Assert.DoesNotContain(marker + "-other-status", await page.Locator("main").InnerTextAsync());
        Assert.DoesNotContain(marker + "-outside", await page.Locator("main").InnerTextAsync());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task StaleCookie_CannotBypassActorDeactivationOrRoleRevocation(bool deactivate)
    {
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, "Project Director");
        string userId;
        string roleId;
        await using (var db = fixture.OpenDb())
        {
            var user = await db.Users.SingleAsync(u => u.Email == fixture.Emails["Project Director"]);
            userId = user.Id;
            roleId = (await db.UserRoles.SingleAsync(r => r.UserId == userId)).RoleId;
            if (deactivate) user.IsActive = false;
            else db.UserRoles.Remove(await db.UserRoles.SingleAsync(r => r.UserId == userId));
            await db.SaveChangesAsync();
        }
        try
        {
            foreach (var path in new[] { "/Employees", "/Departments", "/Teams" })
                Assert.Equal(403, (await context.APIRequest.GetAsync(fixture.BaseUrl + path,
                    new() { MaxRedirects = 0 })).Status);
        }
        finally
        {
            await using var db = fixture.OpenDb();
            if (deactivate) (await db.Users.SingleAsync(u => u.Id == userId)).IsActive = true;
            else db.UserRoles.Add(new() { UserId = userId, RoleId = roleId });
            await db.SaveChangesAsync();
        }
        Assert.False(page.IsClosed);
    }

    private async Task<(int OwnTeam, int OutsideTeam, int WorkerId, int MembershipId)> PrepareAsync(string marker)
    {
        await using var db = fixture.OpenDb();
        var people = new Dictionary<string, Employee>();
        foreach (var role in RoleNames.All)
        {
            var user = await db.Users.SingleAsync(u => u.Email == fixture.Emails[role]);
            var employee = await db.Employees.SingleOrDefaultAsync(e => e.UserId == user.Id);
            if (employee is null)
            {
                employee = new Employee
                    { EmployeeCode = "HR-" + Guid.NewGuid().ToString("N"), UserId = user.Id, Phone = "0900000000" };
                db.Employees.Add(employee);
                await db.SaveChangesAsync();
            }
            people.Add(role, employee);
            var membership = await db.ProjectMembers.SingleOrDefaultAsync(m =>
                m.ProjectId == fixture.ActiveId && m.UserId == user.Id);
            if (membership is not null) membership.EmployeeId = employee.Id;
        }
        (await db.Projects.SingleAsync(p => p.Id == fixture.ActiveId)).ProjectManagerId = people["Project Manager"].UserId;
        await db.SaveChangesAsync();
        var service = new TeamService(db);
        var admin = people["Admin"].UserId;
        var own = await service.SaveTeamAsync(new() { Name = marker + "-A", ProjectId = fixture.ActiveId }, admin);
        var outside = await service.SaveTeamAsync(new() { Name = marker + "-B", ProjectId = fixture.OutsideId }, admin);
        var mobile = await service.SaveTeamAsync(new() { Name = marker + "-M" }, admin);
        Assert.True(own.Succeeded, own.Error);
        Assert.True(outside.Succeeded, outside.Error);
        Assert.True(mobile.Succeeded, mobile.Error);
        var member = await service.AddMemberAsync(new()
            { TeamId = own.Value, EmployeeId = people["Worker"].Id }, admin);
        Assert.True(member.Succeeded, member.Error);
        return (own.Value, outside.Value, people["Worker"].Id, member.Value);
    }

    private async Task<IAPIResponse> PostAsync(IBrowserContext context, string path,
        string token, Dictionary<string, string> values)
    {
        var form = context.APIRequest.CreateFormData();
        form.Append("__RequestVerificationToken", token);
        foreach (var item in values) form.Append(item.Key, item.Value);
        return await context.APIRequest.PostAsync(fixture.BaseUrl + path, new() { Form = form, MaxRedirects = 0 });
    }
}
