using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantAPI.Common;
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
                table => Ok(new InsertTablesResponse(true, "Tạo bàn thành công!", [table])),
                errors => this.Problem(errors)
            );
        }

        [Authorize]
        [HttpPost("Insert-tables")]
        public async Task<IActionResult> InsertTables([FromBody] List<AddTableRequest> requests)
        {
            var result = await tableService.InsertTablesAsync(requests);
            return result.Match(
                tables => Ok(new InsertTablesResponse(true, $"Tạo {tables.Count} bàn thành công!", tables)),
                errors => this.Problem(errors)
            );
        }
    }
}
