using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantAPI.Common;
using RestaurantAPI.Services;
using RestaurantAPI.Services.Interface;
using RestaurantShared.DTOs;

namespace RestaurantAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class TableController(ITableService tableService) : ControllerBase
    {
        [Authorize]
        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var tables = await tableService.GetAllTablesAsync();
            return Ok(tables);
        }

        [Authorize]
        [HttpPost("Insert-table")]
        public async Task<IActionResult> InsertTable([FromBody] AddTableRequest request)
        {
            var result = await tableService.InsertTableAsync(request);
            return result.Match(
                _ => Ok(new ApiResponse(true, "Tạo bàn thành công!")),
                errors => this.Problem(errors)
            );
        }
    }
}
