using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantAPI.Common;
using RestaurantAPI.DAO.Interface;
using RestaurantAPI.Services.Interface;
using RestaurantShared.DTOs;

namespace RestaurantAPI.Controllers
{
    [Authorize(Roles = "Quản lý")]
    [ApiController]
    [Route("api/[controller]")]
    public class StockController(
        IStockService stockService,
        IStaffRepository staffRepo,
        IActivityLogRepository activityLog) : ControllerBase
    {
        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var items = await stockService.GetAllIngredientsAsync();
            return Ok(items);
        }

        [HttpPost("ingredients")]
        public async Task<IActionResult> AddIngredient([FromBody] AddIngredientRequest request)
        {
            var result = await stockService.AddIngredientAsync(request);
            if (!result.IsError)
            {
                var actor = await this.ResolveStaffIdAsync(staffRepo);
                if (!actor.IsError)
                {
                    var item = result.Value;
                    await activityLog.WriteAsync(actor.Value, "Kho nguyên liệu", "Thêm nguyên liệu mới", $"{item.MaNL} · {item.TenNL} ({item.SoLuongTon:0.##} {item.DonViTinh})");
                }
            }

            return result.Match(
                item => Ok(new StockActionResponse(true, "Thêm nguyên liệu thành công!", item)),
                errors => this.Problem(errors)
            );
        }

        [HttpPost("import")]
        public async Task<IActionResult> ImportStock([FromBody] StockReceiptRequest request)
        {
            var staffIdResult = await this.ResolveStaffIdAsync(staffRepo);
            if (staffIdResult.IsError)
                return this.Problem(staffIdResult.Errors);

            var result = await stockService.ImportStockAsync(staffIdResult.Value, request);
            if (!result.IsError)
            {
                var item = result.Value;
                await activityLog.WriteAsync(staffIdResult.Value, "Kho nguyên liệu", "Nhập kho nguyên liệu", $"{item.MaNL} · {item.TenNL} (+{request.SoLuongNhap:0.##} {item.DonViTinh})");
            }

            return result.Match(
                item => Ok(new StockActionResponse(true, "Nhập kho nguyên liệu thành công!", item)),
                errors => this.Problem(errors)
            );
        }
    }
}
