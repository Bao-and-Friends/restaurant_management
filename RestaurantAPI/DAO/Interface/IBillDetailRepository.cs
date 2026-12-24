using RestaurantShared.Models.SQLData;

namespace RestaurantAPI.DAO.Interface
{
    public interface IBillDetailRepository
    {
        Task<List<BillDetailDATA>> GetBillDetailsAsync(int hoaDonId);
        Task<BillDetailDATA?> GetOrderItemByIdAsync(int chiTietId);
        Task<BillDetailDATA?> FindMatchingOrderItemAsync(int hoaDonId, int monId, string? ghiChu);
        Task<int> InsertOrderItemAsync(int hoaDonId, int monId, int soLuong, decimal donGia, string? ghiChu);
        Task<bool> ApplyGiftAsync(BillDetailDATA item, int freeUnits, string marker);
        Task UpdateOrderItemAsync(int chiTietId, int soLuong, string? ghiChu, bool refreshTime);
        Task DeleteOrderItemAsync(int chiTietId);
    }
}
