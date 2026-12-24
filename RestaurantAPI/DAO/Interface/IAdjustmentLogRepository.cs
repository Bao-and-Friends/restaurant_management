using RestaurantShared.DTOs;

namespace RestaurantAPI.DAO.Interface
{
    public interface IAdjustmentLogRepository
    {
        Task InsertAdjustmentLogAsync(int hoaDonId, int nhanVienId, string hanhDong, string? noiDungCu, string? noiDungMoi, string? lyDo);

        Task<OrderNotice> RecordOrderAsync(int hoaDonId, int staffId, string action, OrderChange change, string? reason = null);
        Task<IEnumerable<OrderHistoryDto>> GetHistoryAsync(int hoaDonId);
        Task<IEnumerable<OrderNotice>> GetNotificationsAsync(int staffId);
        Task<bool> MarkReadAsync(int staffId, int id);
    }
}
