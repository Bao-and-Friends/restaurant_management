using Microsoft.AspNetCore.SignalR;
using RestaurantAPI.Hubs;
using RestaurantAPI.Services.Interface.IHubs;

namespace RestaurantAPI.Services.Hubs;

public class DishNotifier(IHubContext<RestaurantHub> hubContext, ILogger<DishNotifier> logger) : IDishNotifier
{
    public async Task NotifyDishCatalogChangedAsync()
    {
        try
        {
            await hubContext.Clients.All.SendAsync("DishCatalogChanged");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Lỗi khi gửi thông báo SignalR cập nhật thực đơn");
        }
    }
}
