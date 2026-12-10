using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantAPI.Common;
using RestaurantAPI.Services.Interface;

namespace RestaurantAPI.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class ReportController(IReportService reportService) : ControllerBase
    {
        [HttpGet("revenue")]
        public async Task<IActionResult> GetRevenue(
            [FromQuery] DateTime? fromDate = null,
            [FromQuery] DateTime? toDate = null)
        {
            var result = await reportService.GetRevenueReportAsync(fromDate, toDate);
            return result.Match(
                Ok,
                errors => this.Problem(errors)
            );
        }
    }
}
