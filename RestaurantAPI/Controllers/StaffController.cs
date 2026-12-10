using Microsoft.Data.SqlClient;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantAPI.Services.Interface;
using RestaurantShared.DTOs;

namespace RestaurantAPI.Controllers
{
    [Authorize(Roles = "Quản lý")]
    [ApiController]
    [Route("api/[controller]")]
    public class StaffController(IStaffService staffService, ILogger<StaffController> logger) : ControllerBase
    {
        [HttpGet]
        public async Task<ActionResult<IEnumerable<StaffListItem>>> GetAll()
        {
            try
            {
                return Ok(await staffService.GetListStaff());
            }
            catch (SqlException ex)
            {
                logger.LogError(ex, "Lỗi SQL khi tải danh sách nhân viên");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new ApiResponse(false, "Không thể tải danh sách nhân viên từ cơ sở dữ liệu."));
            }
        }
    }
}
