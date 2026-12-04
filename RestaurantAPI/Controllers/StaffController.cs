using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantAPI.Common;
using RestaurantAPI.Services.Interface;
using RestaurantShared.DTOs;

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
