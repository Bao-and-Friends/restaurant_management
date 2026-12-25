using RestaurantShared.DTOs;

namespace RestaurantAPI.Services.Interface.IHubs
{
    public interface IBillNotifier
    {
        Task NotifyTableStatusChangedAsync(TableStatusNotification notification);
        Task NotifyBillOrderUpdatedAsync(BillOrderUpdatedNotification notification);
        Task NotifyNewOrderAsync(OrderNotice notice);
        Task NotifyOrderReadAsync(string userId, int id);
        Task NotifyActivityLogChangedAsync();
        Task NotifyPromotionsChangedAsync();
        Task NotifyVatChangedAsync(VatSettings settings);
    }
}
