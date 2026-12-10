using Microsoft.AspNetCore.SignalR;
using RestaurantAPI.Hubs;
using RestaurantAPI.Services.Interface.IHubs;
using RestaurantShared.DTOs;

namespace RestaurantAPI.Services.Hubs
{
    public class ChatNotifier(IHubContext<RestaurantHub> hubContext, ILogger<ChatNotifier> logger) : IChatNotifier
    {
        public async Task NotifyChatMessageAsync(ChatMessageNotification notification)
        {
            try
            {
                await hubContext.Clients.All.SendAsync("ChatMessageReceived", notification);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Lỗi khi gửi tin nhắn SignalR {TinNhanID}", notification.TinNhanID);
            }
        }
    }
}
