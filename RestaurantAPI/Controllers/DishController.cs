using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantAPI.Services.Interface;

namespace RestaurantAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class DishController(IDishService dishService) : ControllerBase
    {
        [Authorize(Roles = "Quản lý,Phục vụ")]
        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var dishes = await dishService.GetAllDishesAsync();
            return Ok(dishes);
        }
    }
}
