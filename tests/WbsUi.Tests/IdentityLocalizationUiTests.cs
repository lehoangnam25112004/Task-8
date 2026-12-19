using System.Net;
using ConstructionProjectManagement.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using Task = System.Threading.Tasks.Task;

namespace WbsUi.Tests;

public sealed class IdentityLocalizationUiTests(WbsUiFixture fixture) : IClassFixture<WbsUiFixture>
{
    [Fact]
    public async Task LocalLoginAndRegistrationReuseHandlersAndTranslateValidation()
    {
        await using var context = await fixture.Browser.NewContextAsync();
        var page = await context.NewPageAsync();
        await page.GotoAsync(fixture.BaseUrl + "/Identity/Account/Login");
        Assert.Equal("Đăng nhập", await page.Locator("h1").InnerTextAsync());
        await page.Locator("#Input_Email").FillAsync("missing-" + Guid.NewGuid().ToString("N") + "@example.test");
        await page.Locator("#Input_Password").FillAsync("Incorrect123!");
        await page.GetByRole(AriaRole.Button, new() { Name = "Đăng nhập", Exact = true }).ClickAsync();
        await Assertions.Expect(page.Locator(".validation-summary-errors")).ToContainTextAsync("Thông tin đăng nhập không hợp lệ.");
        Assert.DoesNotContain("Invalid login attempt.", await page.Locator("main").InnerTextAsync());

        await page.GotoAsync(fixture.BaseUrl + "/Identity/Account/Register");
        Assert.Equal("Đăng ký tài khoản", await page.Locator("h1").InnerTextAsync());
        var email = "validation-" + Guid.NewGuid().ToString("N") + "@example.test";
        var token = await page.Locator("input[name=__RequestVerificationToken]").First.InputValueAsync();
        var form = context.APIRequest.CreateFormData();
        form.Append("__RequestVerificationToken", token);
        form.Append("Input.Email", email);
        form.Append("Input.Password", "Password123!");
        form.Append("Input.ConfirmPassword", "Different123!");
        var response = await context.APIRequest.PostAsync(fixture.BaseUrl + "/Identity/Account/Register",
            new APIRequestContextOptions { Form = form });
        Assert.True(response.Ok);
        var html = WebUtility.HtmlDecode(await response.TextAsync());
        Assert.Contains("Mật khẩu và mật khẩu xác nhận không khớp.", html);
        Assert.DoesNotContain("The password and confirmation password do not match.", html);
        await using var db = fixture.OpenDb();
        Assert.False(await db.Users.AnyAsync(user => user.Email == email));
    }

    [Fact]
    public async Task ManageViewsRemainAuthorizedAndProfileStatusIsVietnamese()
    {
        await using var anonymous = await fixture.Browser.NewContextAsync();
        var denied = await anonymous.APIRequest.GetAsync(fixture.BaseUrl + "/Identity/Account/Manage",
            new APIRequestContextOptions { MaxRedirects = 0 });
        Assert.Equal(302, denied.Status);
        Assert.Contains("/Account/Login", denied.Headers["location"]);

        await using var context = await fixture.Browser.NewContextAsync();
        var page = await fixture.LoginAsync(context, RoleNames.Admin);
        foreach (var (path, title) in new[]
        {
            ("Index", "Hồ sơ"), ("Email", "Thư điện tử"), ("ChangePassword", "Đổi mật khẩu"),
            ("TwoFactorAuthentication", "Xác thực hai bước"), ("ExternalLogins", "Dịch vụ đăng nhập liên kết"),
            ("PersonalData", "Dữ liệu cá nhân"), ("DeletePersonalData", "Xóa tài khoản"),
            ("ResetAuthenticator", "Đặt lại ứng dụng xác thực"), ("EnableAuthenticator", "Cấu hình ứng dụng xác thực")
        })
        {
            var response = await page.GotoAsync(fixture.BaseUrl + "/Identity/Account/Manage/" + path);
            Assert.Equal(200, response!.Status);
            Assert.Equal("Quản lý tài khoản", await page.Locator("h1").InnerTextAsync());
            Assert.Equal(title, await page.Locator("h2").InnerTextAsync());
            Assert.True(await page.Locator("main .btn").EvaluateAllAsync<bool>(
                "buttons => buttons.every(button => button.classList.contains('text-white') && ![...button.classList].some(name => name.startsWith('btn-outline-')))"));
        }
        await page.GotoAsync(fixture.BaseUrl + "/Identity/Account/Manage");
        await page.Locator("#Input_PhoneNumber").FillAsync("0900000000");
        await page.GetByRole(AriaRole.Button, new() { Name = "Lưu", Exact = true }).ClickAsync();
        await Assertions.Expect(page.Locator("main .alert-success")).ToHaveTextAsync("Đã cập nhật hồ sơ.");
        await using var db = fixture.OpenDb();
        Assert.Equal("0900000000", (await db.Users.SingleAsync(user => user.Email == fixture.Emails[RoleNames.Admin])).PhoneNumber);
    }
}
