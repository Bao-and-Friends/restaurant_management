using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantAPI.DAO.Interface;

namespace RestaurantAPI.Controllers;

[ApiController]
[Authorize(Roles = "Quản lý")]
[Route("api/[controller]")]
public sealed class ActivityLogsController(IActivityLogRepository logs) : ControllerBase
{
    [HttpGet]
    [ResponseCache(NoStore = true)]
    public async Task<IActionResult> GetRecent() => Ok(await logs.GetRecentAsync());
}
