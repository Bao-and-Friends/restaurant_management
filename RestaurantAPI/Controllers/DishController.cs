using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantAPI.Common;
using RestaurantAPI.DAO.Interface;
using RestaurantAPI.Services.Interface;
using RestaurantShared.DTOs;

namespace RestaurantAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class DishController(
        IDishService dishService,
        IStaffRepository staffRepo,
        IActivityLogRepository activityLog) : ControllerBase
    {
        [Authorize(Roles = "Quản lý,Phục vụ,Thu ngân")]
        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var dishes = await dishService.GetAllDishesAsync(User.IsInRole("Quản lý"));
            return Ok(dishes);
        }

        [Authorize(Roles = "Quản lý,Phục vụ,Thu ngân")]
        [HttpGet("categories")]
        public async Task<IActionResult> GetCategories()
        {
            var categories = await dishService.GetCategoriesAsync();
            return Ok(categories);
        }

        [Authorize(Roles = "Quản lý")]
        [HttpPut("{monId:int}/recipe")]
        public async Task<IActionResult> UpdateRecipe(int monId, UpdateRecipeRequest request)
        {
            var result = await dishService.UpdateRecipeAsync(monId, request);
            if (!result.IsError)
            {
                var actor = await this.ResolveStaffIdAsync(staffRepo);
                if (!actor.IsError)
                    await activityLog.WriteAsync(actor.Value, "Thực đơn", "Cập nhật định lượng món", $"MonID={monId}");
            }
            return result.Match(_ => Ok(new ApiResponse(true, "Đã lưu định lượng.")), errors => this.Problem(errors));
        }

        [Authorize(Roles = "Quản lý")]
        [HttpPost("Insert-dish")]
        public async Task<IActionResult> InsertDish([FromBody] AddDishRequest request)
        {
            var result = await dishService.InsertDishAsync(request);
            if (!result.IsError)
            {
                var actor = await this.ResolveStaffIdAsync(staffRepo);
                if (!actor.IsError)
                {
                    var dish = result.Value;
                    await activityLog.WriteAsync(actor.Value, "Thực đơn", "Thêm món mới", $"{dish.MaMon} · {dish.TenMon} ({dish.DonGia:N0} đ)");
                }
            }

            return result.Match(
                dish => Ok(new InsertDishesResponse(true, "Tạo món thành công!", [dish])),
                errors => this.Problem(errors)
            );
        }

        [Authorize(Roles = "Quản lý")]
        [HttpPost("Insert-dishes")]
        public async Task<IActionResult> InsertDishes([FromBody] List<AddDishRequest> requests)
        {
            var result = await dishService.InsertDishesAsync(requests);
            if (!result.IsError)
            {
                var actor = await this.ResolveStaffIdAsync(staffRepo);
                if (!actor.IsError)
                    await activityLog.WriteAsync(actor.Value, "Thực đơn", "Thêm danh sách món", $"Số lượng: {result.Value.Count}");
            }

            return result.Match(
                dishes => Ok(new InsertDishesResponse(true, $"Tạo {dishes.Count} món thành công!", dishes)),
                errors => this.Problem(errors)
            );
        }

        [Authorize(Roles = "Quản lý")]
        [HttpPut("{monId:int}")]
        public async Task<IActionResult> UpdateDish(int monId, [FromBody] UpdateDishRequest request)
        {
            var result = await dishService.UpdateDishAsync(monId, request);
            if (!result.IsError)
            {
                var actor = await this.ResolveStaffIdAsync(staffRepo);
                if (!actor.IsError)
                {
                    var dish = result.Value;
                    await activityLog.WriteAsync(actor.Value, "Thực đơn", "Cập nhật món ăn", $"{dish.MaMon} · {dish.TenMon} ({dish.TrangThai})");
                }
            }

            return result.Match(
                dish => Ok(new DishActionResponse(true, "Cập nhật món ăn thành công!", dish)),
                errors => this.Problem(errors)
            );
        }
    }
}
