using Microsoft.AspNetCore.SignalR;
using RestaurantAPI.Hubs;
using RestaurantAPI.Services.Interface.IHubs;
using RestaurantShared.DTOs;

namespace RestaurantAPI.Services.Hubs
{
    public class BillNotifier(IHubContext<RestaurantHub> hubContext, ILogger<BillNotifier> logger) : IBillNotifier
    {
        public async Task NotifyTableStatusChangedAsync(TableStatusNotification notification)
        {
            try
            {
                await hubContext.Clients.All.SendAsync("TableStatusChanged", notification);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Lỗi khi gửi thông báo SignalR đổi trạng thái bàn {BanID}", notification.BanID);
            }
        }

        public async Task NotifyBillOrderUpdatedAsync(BillOrderUpdatedNotification notification)
        {
            try
            {
                await hubContext.Clients.All.SendAsync("BillOrderUpdated", notification);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Lỗi khi gửi thông báo SignalR cập nhật món hóa đơn {HoaDonID}", notification.HoaDonID);
            }
        }
    }
}
