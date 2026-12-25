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

        public Task NotifyNewOrderAsync(OrderNotice notice) =>
            SendAsync(hubContext.Clients.Group("Thu ngân"), "NewOrder", notice);

        public Task NotifyOrderReadAsync(string userId, int id) =>
            SendAsync(hubContext.Clients.User(userId), "OrderRead", id);

        public Task NotifyActivityLogChangedAsync() =>
            SendAsync(hubContext.Clients.Group("Quản lý"), "ActivityLogChanged", true);

        public Task NotifyPromotionsChangedAsync() =>
            SendAsync(hubContext.Clients.Groups("Quản lý", "Thu ngân"), "PromotionsChanged", true);

        private async Task SendAsync(IClientProxy clients, string name, object data)
        {
            try { await clients.SendAsync(name, data); }
            catch (Exception ex) { logger.LogError(ex, "Không gửi được SignalR {Event}", name); }
        }

        public Task NotifyVatChangedAsync(VatSettings settings) =>
            SendAsync(hubContext.Clients.All, "VatChanged", settings);
    }
}
