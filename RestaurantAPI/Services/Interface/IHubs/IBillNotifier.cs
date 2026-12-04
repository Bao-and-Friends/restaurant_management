using RestaurantShared.DTOs;

namespace RestaurantAPI.Services.Interface.IHubs
{
    public interface IBillNotifier
    {
        Task NotifyTableStatusChangedAsync(TableStatusNotification notification);
        Task NotifyBillOrderUpdatedAsync(BillOrderUpdatedNotification notification);
    }
}
