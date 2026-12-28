using System.Security.Claims;
using ErrorOr;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantAPI.Common;
using RestaurantAPI.DAO.Interface;
using RestaurantAPI.Services.Interface;
using RestaurantShared.DTOs;

namespace RestaurantAPI.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class AccountController(
        IAccountService accountService,
        IStaffRepository staffRepo,
        IActivityLogRepository activityLog) : ControllerBase
    {
        [HttpPost("change-password")]
        public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Username))
            {
                return this.Problem([Error.Validation("Account.EmptyUsername", "Tên đăng nhập không được để trống!")]);
            }

            string inputUser = request.Username.Trim();
            string? currentUsername = User.Identity?.Name;
            string? currentMaNV = User.FindFirstValue(ClaimTypes.NameIdentifier);

            // Chấp nhận cả MaNV (từ ProfileViewModel) lẫn TenDangNhap để xác định chính chủ
            bool matchedByMaNV = !string.IsNullOrWhiteSpace(currentMaNV)
                              && string.Equals(currentMaNV, inputUser, StringComparison.OrdinalIgnoreCase);
            bool isSelf = matchedByMaNV
                       || string.Equals(currentUsername, inputUser, StringComparison.OrdinalIgnoreCase);

            if (!isSelf && !User.IsInRole("Quản lý"))
            {
                return this.Problem([Error.Forbidden("Account.Forbidden", "Bạn không có quyền đổi mật khẩu cho tài khoản khác!")]);
            }

            string targetUsername = matchedByMaNV && !string.IsNullOrWhiteSpace(currentUsername)
                ? currentUsername
                : inputUser;

            var result = await accountService.ChangePasswordAsync(targetUsername, request.NewPassword);
            if (!result.IsError)
            {
                var actor = await this.ResolveStaffIdAsync(staffRepo);
                if (!actor.IsError)
                    await activityLog.WriteAsync(actor.Value, "Tài khoản", "Đổi mật khẩu", $"Tài khoản: {targetUsername}");
            }

            return result.Match(
                _ => Ok(new ApiResponse(true, "Đổi mật khẩu thành công!")),
                errors => this.Problem(errors)
            );
        }

        [HttpPost("change-own-password")]
        public async Task<IActionResult> ChangeOwnPassword([FromBody] UpdateOwnPasswordRequest request)
        {
            string? username = User.Identity?.Name;
            if (string.IsNullOrWhiteSpace(username))
                return this.Problem([Error.Unauthorized("Account.Unauthorized", "Không xác định được tài khoản đang đăng nhập.")]);

            var result = await accountService.ChangeOwnPasswordAsync(username, request.CurrentPassword, request.NewPassword);
            if (!result.IsError)
            {
                var actor = await this.ResolveStaffIdAsync(staffRepo);
                if (!actor.IsError)
                    await activityLog.WriteAsync(actor.Value, "Tài khoản", "Đổi mật khẩu cá nhân", $"Tài khoản: {username}");
            }

            return result.Match(
                _ => Ok(new ApiResponse(true, "Đổi mật khẩu thành công!")),
                errors => this.Problem(errors)
            );
        }

        [HttpGet("profile")]
        public async Task<IActionResult> GetProfile()
        {
            string? maNV = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var result = await accountService.GetProfileAsync(maNV ?? string.Empty);
            return result.Match(
                staff => Ok(new ProfileResponse(true, "Tải hồ sơ thành công!", staff)),
                errors => this.Problem(errors)
            );
        }

        [HttpPut("profile")]
        public async Task<IActionResult> UpdateProfile([FromBody] UpdateProfileRequest request)
        {
            string? maNV = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var result = await accountService.UpdateProfileAsync(maNV ?? string.Empty, request);
            if (!result.IsError)
                await activityLog.WriteAsync(result.Value.NhanVienID, "Hồ sơ", "Cập nhật hồ sơ cá nhân", result.Value.HoTen);

            return result.Match(
                staff => Ok(new ProfileResponse(true, "Cập nhật hồ sơ thành công!", staff)),
                errors => this.Problem(errors)
            );
        }
    }
}
