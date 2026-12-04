using System.Security.Claims;
using ErrorOr;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantAPI.Common;
using RestaurantAPI.Services.Interface;
using RestaurantShared.DTOs;

namespace RestaurantAPI.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class AccountController(IAccountService accountService) : ControllerBase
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
            return result.Match(
                _ => Ok(new ApiResponse(true, "Đổi mật khẩu thành công!")),
                errors => this.Problem(errors)
            );
        }
    }
}
