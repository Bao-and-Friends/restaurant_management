using ErrorOr;
using RestaurantShared.DTOs;
using RestaurantShared.Models.SQLData;

namespace RestaurantAPI.Services.Interface
{
    public interface IBillService
    {
        Task<IEnumerable<BillDATA>> GetAllBillsAsync();
        Task<ErrorOr<(BillDATA Bill, List<BillDetailDATA> Items)>> GetBillWithDetailsByIdAsync(int hoaDonId);
        Task<ErrorOr<(BillDATA Bill, List<BillDetailDATA> Items)>> GetActiveBillByTableAsync(int banId);
        Task<ErrorOr<(BillDATA Bill, List<BillDetailDATA> Items)>> OpenTableAsync(int banId, int nhanVienId, string? ghiChu);
        Task<ErrorOr<Success>> CancelOpenTableAsync(int banId, int nhanVienId, string? lyDo);
        Task<ErrorOr<Success>> FinishCleaningTableAsync(int banId, int nhanVienId);
        Task<ErrorOr<(BillDATA Bill, List<BillDetailDATA> Items)>> AddOrderItemsAsync(int hoaDonId, int nhanVienId, IReadOnlyList<OrderItemRequest> items);
        Task<ErrorOr<(BillDATA Bill, List<BillDetailDATA> Items)>> UpdateOrderQuantitiesAsync(
            int hoaDonId, int nhanVienId, IReadOnlyList<OrderQuantityChange> changes);
        Task<ErrorOr<(BillDATA Bill, List<BillDetailDATA> Items)>> UpdateOrderItemAsync(int chiTietId, int nhanVienId, UpdateOrderItemRequest request);
        Task<ErrorOr<(BillDATA Bill, List<BillDetailDATA> Items)>> RemoveOrderItemAsync(int chiTietId, int nhanVienId, string? lyDo);
        Task<ErrorOr<Success>> CreatePromotionAsync(CreatePromotionRequest request, int nhanVienId);
        Task<IEnumerable<PromotionDto>> GetPromotionsAsync();
        Task<ErrorOr<CheckoutResponse>> CheckoutAsync(int hoaDonId, int nhanVienId, CheckoutRequest request);
        Task<IEnumerable<OrderHistoryDto>> GetHistoryAsync(int hoaDonId);
        Task<IEnumerable<OrderNotice>> GetNotificationsAsync(int staffId);
        Task<bool> MarkReadAsync(int staffId, int id, string userId);
        Task<ErrorOr<Success>> UpdatePromotionAsync(int id, CreatePromotionRequest request, int nhanVienId);
        Task<bool> DeletePromotionAsync(int id, int nhanVienId);
        Task<bool> SetPromotionPausedAsync(int id, bool paused, int nhanVienId);
        Task<VatSettings> GetVatSettingsAsync();
        Task<ErrorOr<VatSettings>> UpdateVatSettingsAsync(VatSettings settings, int nhanVienId);
        Task<TakeawayBoard> GetTakeawaysAsync();
        Task<ErrorOr<(BillDATA Bill, List<BillDetailDATA> Items)>> CreateTakeawayAsync(int nhanVienId, CreateTakeawayRequest request);
        Task<ErrorOr<(BillDATA Bill, List<BillDetailDATA> Items)>> ChangeTakeawayAsync(int hoaDonId, int nhanVienId, string action);

    }
}
