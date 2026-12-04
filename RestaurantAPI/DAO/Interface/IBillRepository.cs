using RestaurantShared.Models.SQLData;

namespace RestaurantAPI.DAO.Interface
{
    public interface IBillRepository
    {
        Task<IEnumerable<BillDATA>> GetAllBillAsync();
        Task<BillDATA?> GetActiveBillByTableIdAsync(int banId);
        Task<BillDATA?> GetBillByIdAsync(int hoaDonId);
        Task<int> CreateEmptyBillAsync(int banId, int nhanVienId, string? ghiChu);
        Task CancelBillAsync(int hoaDonId, string? ghiChu);
        Task RecalculateBillTotalsAsync(int hoaDonId);
    }
}
