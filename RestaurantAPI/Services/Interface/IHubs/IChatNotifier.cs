using RestaurantShared.DTOs;

namespace RestaurantAPI.Services.Interface.IHubs
{
    public interface IChatNotifier
    {
        Task NotifyChatMessageAsync(ChatMessageNotification notification);
    }
}
