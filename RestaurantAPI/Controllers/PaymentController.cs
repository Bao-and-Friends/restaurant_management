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

        [Authorize(Roles = "Quản lý")]
        [HttpPost("promotions")]
        public async Task<IActionResult> CreatePromotion([FromBody] CreatePromotionRequest request)
        {
            var staffId = await this.ResolveStaffIdAsync(staffRepo);
            if (staffId.IsError) return this.Problem(staffId.Errors);
            var result = await billService.CreatePromotionAsync(request, staffId.Value);
            return result.Match(
                _ => Ok(new ApiResponse(true, "Đã tạo mã khuyến mãi.")),
                errors => this.Problem(errors));
        }

        [Authorize(Roles = "Quản lý,Thu ngân")]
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

        [Authorize(Roles = "Quản lý")]
        [HttpPut("promotions/{id:int}")]
        public async Task<IActionResult> UpdatePromotion(int id, [FromBody] CreatePromotionRequest request)
        {
            var staffId = await this.ResolveStaffIdAsync(staffRepo);
            if (staffId.IsError) return this.Problem(staffId.Errors);
            var result = await billService.UpdatePromotionAsync(id, request, staffId.Value);
            return result.Match(_ => Ok(new ApiResponse(true, "Đã lưu thay đổi.")), errors => this.Problem(errors));
        }

        [Authorize(Roles = "Quản lý")]
        [HttpDelete("promotions/{id:int}")]
        public async Task<IActionResult> DeletePromotion(int id)
        {
            var staffId = await this.ResolveStaffIdAsync(staffRepo);
            if (staffId.IsError) return this.Problem(staffId.Errors);
            return await billService.DeletePromotionAsync(id, staffId.Value)
                ? Ok(new ApiResponse(true, "Đã xóa mã khuyến mãi."))
                : Conflict(new ApiResponse(false, "Mã không tồn tại hoặc đã được sử dụng. Có thể tạm ngưng mã đã dùng."));
        }

        [Authorize(Roles = "Quản lý")]
        [HttpPut("promotions/{id:int}/status")]
        public async Task<IActionResult> SetPromotionPaused(int id, [FromBody] bool paused)
        {
            var staffId = await this.ResolveStaffIdAsync(staffRepo);
            if (staffId.IsError) return this.Problem(staffId.Errors);
            return await billService.SetPromotionPausedAsync(id, paused, staffId.Value)
                ? Ok(new ApiResponse(true, paused ? "Đã tạm ngưng mã." : "Đã kích hoạt lại mã."))
                : Conflict(new ApiResponse(false, "Mã đã thay đổi, hết hạn hoặc hết lượt."));
        }

        [Authorize(Roles = "Quản lý,Thu ngân")]
        [HttpGet("vat")]
        [ResponseCache(NoStore = true)]
        public async Task<IActionResult> GetVat() => Ok(await billService.GetVatSettingsAsync());

        [Authorize(Roles = "Quản lý")]
        [HttpPut("vat")]
        public async Task<IActionResult> UpdateVat([FromBody] VatSettings settings)
        {
            var staffId = await this.ResolveStaffIdAsync(staffRepo);
            if (staffId.IsError) return this.Problem(staffId.Errors);
            var result = await billService.UpdateVatSettingsAsync(settings, staffId.Value);
            return result.Match(value => Ok(new VatSettingsResponse(true, "Đã lưu cấu hình VAT.", value)),
                errors => this.Problem(errors));
        }
    }
}
