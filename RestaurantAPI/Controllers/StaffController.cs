using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantAPI.Common;
using RestaurantAPI.Services.Interface;
using RestaurantShared.DTOs;
using System.Security.Claims;

namespace RestaurantAPI.Controllers
{
    [Authorize(Roles = "Quản lý")]
    [ApiController]
    [Route("api/[controller]")]
    public class StaffController(IStaffService staffService, IAccountService accountService) : ControllerBase
    {
        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var staffs = await staffService.GetAllStaffAsync();
            return Ok(staffs);
        }

        [HttpPut("{nhanVienId:int}")]
        public async Task<IActionResult> Update(int nhanVienId, [FromBody] UpdateStaffRequest request)
        {
            var managerCode = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(managerCode))
                return Unauthorized(new ApiResponse(false, "Không xác định được nhân viên đăng nhập."));

            var result = await staffService.UpdateStaffAsync(managerCode, nhanVienId, request);
            return result.Match(
                _ => Ok(new ApiResponse(true, "Đã cập nhật thông tin nhân viên.")),
                errors => this.Problem(errors)
            );
        }

        // Tạo 1 nhân viên kèm tài khoản đăng nhập (gom về StaffController để tránh chồng lấn với AccountController)
        [HttpPost("register")]
        public async Task<IActionResult> Register([FromBody] RegisterAccountRequest request)
        {
            var result = await accountService.RegisterStaffAccountAsync(request);
            return result.Match(
                staff => Ok(new RegisterStaffResponse(true, "Tạo nhân viên thành công!", [staff])),
                errors => this.Problem(errors)
            );
        }

        [HttpPost("register-list")]
        public async Task<IActionResult> RegisterList([FromBody] List<RegisterAccountRequest> requests)
        {
            var result = await accountService.RegisterStaffAccountsAsync(requests);
            return result.Match(
                staffs => Ok(new RegisterStaffResponse(true, $"Tạo {staffs.Count} nhân viên thành công!", staffs)),
                errors => this.Problem(errors)
            );
        }
    }
}
