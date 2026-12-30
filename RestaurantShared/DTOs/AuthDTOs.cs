using RestaurantShared.Models.SQLData;

namespace RestaurantShared.DTOs
{
    // Yêu cầu đăng nhập
    public record LoginRequest(string Username, string Password);

    // Kết quả trả về khi đăng nhập / làm mới token
    public record LoginResponse(bool IsSuccess, string? AccessToken, string? RefreshToken, StaffDATA? Staff, string? Message);

    // Yêu cầu làm mới Access Token
    public record RefreshTokenRequest(string RefreshToken);

    // Yêu cầu thu hồi Refresh Token (đăng xuất)
    public record RevokeTokenRequest(string RefreshToken);

    // Yêu cầu quên mật khẩu (gửi OTP)
    public record ForgotPasswordRequest(string Username);

    // Yêu cầu xác thực OTP
    public record VerifyOtpRequest(string Username, string Otp);

    // Yêu cầu đổi mật khẩu
    public record ChangePasswordRequest(string Username, string NewPassword);

    // Kết quả phản hồi chung (Common API Response)
    public record ApiResponse(bool IsSuccess, string? Message);
}
