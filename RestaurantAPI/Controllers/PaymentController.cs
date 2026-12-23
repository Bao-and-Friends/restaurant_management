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
    public class PaymentController(IBillService billService, IStaffRepository staffRepo) : ControllerBase
    {
        [Authorize(Roles = "Quản lý,Thu ngân")]
        [HttpGet("promotions")]
        public async Task<IActionResult> GetPromotions() => Ok(await billService.GetPromotionsAsync());

        [HttpPost("checkout")]
        public async Task<IActionResult> Checkout([FromBody] CheckoutRequest request)
        {
            var staffIdResult = await this.ResolveStaffIdAsync(staffRepo);
            if (staffIdResult.IsError)
                return this.Problem(staffIdResult.Errors);

            var result = await billService.CheckoutAsync(request.HoaDonID, staffIdResult.Value, request);
            return result.Match(
                Ok,
                errors => this.Problem(errors)
            );
        }
    }
}
