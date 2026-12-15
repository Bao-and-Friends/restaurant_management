using Microsoft.AspNetCore.Mvc;
using RestaurantAPI.Common;
using RestaurantAPI.Services.Interface;
using RestaurantShared.DTOs;
using System.Data.Common;

namespace RestaurantAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AuthController(IAuthService authService, ILogger<AuthController> logger) : ControllerBase
    {
        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] LoginRequest request)
        {
            try
            {
                var result = await authService.LoginAsync(request.Username, request.Password);
                return result.Match(
                    loginResponse => Ok(loginResponse),
                    errors => this.Problem(errors)
                );
            }
            catch (DbException ex)
            {
                logger.LogError(ex, "Lỗi truy cập cơ sở dữ liệu trong lúc đăng nhập");
                return StatusCode(StatusCodes.Status503ServiceUnavailable,
                    new ApiResponse(false, "Không thể truy cập cơ sở dữ liệu lúc này. Vui lòng thử lại sau."));
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Lỗi hệ thống trong lúc đăng nhập");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new ApiResponse(false, "Hệ thống đăng nhập gặp lỗi. Vui lòng thử lại sau."));
            }
        }

        [HttpPost("forgot-password")]
        public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordRequest request)
        {
            var result = await authService.SendForgotPasswordOtpAsync(request.Username);
            return result.Match(
                _ => Ok(new ApiResponse(true, "Mã OTP đã được gửi về email của bạn.")),
                errors => this.Problem(errors)
            );
        }

        [HttpPost("verify-otp")]
        public IActionResult VerifyOtp([FromBody] VerifyOtpRequest request)
        {
            var result = authService.VerifyOtp(request.Username, request.Otp);
            return result.Match(
                _ => Ok(new ApiResponse(true, "Xác thực OTP thành công!")),
                errors => this.Problem(errors)
            );
        }

        // Bước cuối của luồng Quên mật khẩu: bắt buộc đã qua verify-otp trước đó
        [HttpPost("reset-password")]
        public async Task<IActionResult> ResetPassword([FromBody] ChangePasswordRequest request)
        {
            var result = await authService.ResetPasswordWithOtpAsync(request.Username, request.NewPassword);
            return result.Match(
                _ => Ok(new ApiResponse(true, "Đặt lại mật khẩu thành công!")),
                errors => this.Problem(errors)
            );
        }
    }
}
