using Microsoft.Extensions.Logging;

namespace ConstructionProjectManagement.Helpers;

public static class IdentityUiDisplay
{
    public const string UnavailableMessage = "Không thể hiển thị thông báo tài khoản. Vui lòng thử lại hoặc liên hệ quản trị viên.";
    private static readonly IReadOnlyDictionary<string, string> Messages = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["Invalid login attempt."] = "Thông tin đăng nhập không hợp lệ.",
        ["Incorrect password."] = "Mật khẩu không đúng.",
        ["Invalid authenticator code."] = "Mã xác thực không hợp lệ.",
        ["Invalid authenticator code entered."] = "Mã xác thực đã nhập không hợp lệ.",
        ["Invalid recovery code entered."] = "Mã khôi phục đã nhập không hợp lệ.",
        ["Verification code is invalid."] = "Mã xác minh không hợp lệ.",
        ["Verification email sent. Please check your email."] = "Đã gửi thư xác minh. Vui lòng kiểm tra hộp thư.",
        ["Your profile has been updated"] = "Đã cập nhật hồ sơ.",
        ["Your profile has been updated."] = "Đã cập nhật hồ sơ.",
        ["Your password has been changed."] = "Đã đổi mật khẩu.",
        ["Your password has been set."] = "Đã thiết lập mật khẩu.",
        ["Your email is unchanged."] = "Địa chỉ thư điện tử không thay đổi.",
        ["Thank you for confirming your email."] = "Đã xác nhận địa chỉ thư điện tử.",
        ["Thank you for confirming your email change."] = "Đã xác nhận thay đổi địa chỉ thư điện tử.",
        ["Your authenticator app has been verified."] = "Đã xác minh ứng dụng xác thực.",
        ["Your authenticator app key has been reset, you will need to configure your authenticator app using the new key."] = "Đã đặt lại khóa xác thực. Vui lòng cấu hình ứng dụng xác thực bằng khóa mới.",
        ["You have generated new recovery codes."] = "Đã tạo mã khôi phục mới.",
        ["Two-factor authentication has been disabled."] = "Đã tắt xác thực hai bước.",
        ["2fa has been disabled."] = "Đã tắt xác thực hai bước.",
        ["The current browser has been forgotten. When you login again from this browser you will be prompted for your 2fa code."] = "Đã bỏ ghi nhớ trình duyệt này. Lần đăng nhập tiếp theo sẽ yêu cầu mã xác thực hai bước.",
        ["The external login was added."] = "Đã liên kết dịch vụ đăng nhập.",
        ["The external login was not added. External logins can only be associated with one account."] = "Không thể liên kết dịch vụ đăng nhập. Mỗi thông tin đăng nhập chỉ được liên kết với một tài khoản.",
        ["The external login was removed."] = "Đã gỡ liên kết dịch vụ đăng nhập.",
        ["The external login was not removed."] = "Không thể gỡ liên kết dịch vụ đăng nhập.",
        ["Error changing email."] = "Không thể thay đổi địa chỉ thư điện tử.",
        ["Error changing user name."] = "Không thể thay đổi tên đăng nhập.",
        ["Error confirming your email."] = "Không thể xác nhận địa chỉ thư điện tử.",
        ["Error loading external login information."] = "Không thể tải thông tin đăng nhập bên ngoài.",
        ["Error loading external login information during confirmation."] = "Không thể tải thông tin đăng nhập bên ngoài để xác nhận.",
        ["Unexpected error occurred loading external login info."] = "Đã xảy ra lỗi khi tải thông tin đăng nhập bên ngoài.",
        ["Unexpected error occurred deleting user."] = "Đã xảy ra lỗi khi xóa tài khoản.",
        ["Unexpected error occurred disabling 2FA."] = "Đã xảy ra lỗi khi tắt xác thực hai bước.",
        ["Unexpected error when trying to set phone number."] = "Đã xảy ra lỗi khi cập nhật số điện thoại.",
        ["Cannot disable 2FA for user as it's not currently enabled."] = "Không thể tắt xác thực hai bước vì tài khoản chưa bật chức năng này.",
        ["Cannot generate recovery codes for user because they do not have 2FA enabled."] = "Không thể tạo mã khôi phục vì tài khoản chưa bật xác thực hai bước.",
        ["Cannot generate recovery codes for user as they do not have 2FA enabled."] = "Không thể tạo mã khôi phục vì tài khoản chưa bật xác thực hai bước.",
        ["You must accept the policy before you can enable two factor authentication."] = "Vui lòng chấp nhận chính sách trước khi bật xác thực hai bước.",
        ["The password and confirmation password do not match."] = "Mật khẩu và mật khẩu xác nhận không khớp.",
        ["Please enter your email."] = "Vui lòng nhập địa chỉ thư điện tử.",
        ["Please enter your password."] = "Vui lòng nhập mật khẩu.",
        ["Please confirm your password."] = "Vui lòng xác nhận mật khẩu.",
        ["Please enter the code."] = "Vui lòng nhập mã xác minh."
    };

    public static string Message(string? value, ILogger logger)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        var error = value.StartsWith("Error:", StringComparison.Ordinal);
        var text = error ? value["Error:".Length..].Trim() : value;
        if (Messages.TryGetValue(text, out var translated))
            return error ? "Lỗi: " + translated : translated;
        if (text.StartsWith("Error from external provider:", StringComparison.Ordinal))
        {
            logger.LogWarning("Dịch vụ đăng nhập bên ngoài trả về lỗi.");
            return "Dịch vụ đăng nhập bên ngoài gặp lỗi. Vui lòng thử lại.";
        }
        if (UiDisplay.HasVietnamese(text))
            return error ? "Lỗi: " + text : text;
        logger.LogWarning("Thông báo Identity chưa có bản dịch (độ dài {Length}).", text.Length);
        return UnavailableMessage;
    }

    public static string? ValidationTemplate(string? value) => value switch
    {
        "The {0} must be at least {2} and at max {1} characters long." => "{0} phải có từ {2} đến {1} ký tự.",
        "The password and confirmation password do not match." => "Mật khẩu và mật khẩu xác nhận không khớp.",
        _ => null
    };
}
