using RestaurantShared.DTOs;
using RestaurantShared.Models.SQLData;

namespace RestaurantAPI.DAO.Interface
{
    public interface IBillRepository
    {
        Task<IEnumerable<BillDATA>> GetAllBillAsync();
        Task<BillDATA?> GetActiveBillByTableIdAsync(int banId);
        Task<BillDATA?> GetBillByIdAsync(int hoaDonId, bool lockForUpdate = false);
        Task<int> CreateEmptyBillAsync(int? banId, int nhanVienId, string? ghiChu, decimal phuThu = 0);
        Task InsertTakeawayAsync(int hoaDonId, CreateTakeawayRequest request);
        Task<List<TakeawayDto>> GetTakeawaysAsync();
        Task<bool> TransitionTakeawayAsync(int hoaDonId, string status);
        Task CancelBillAsync(int hoaDonId, string? ghiChu);
        Task RecalculateBillTotalsAsync(int hoaDonId);
        Task<int> ResolvePaymentMethodIdAsync(string methodName);
        Task<int?> GetLatestShiftAssignmentIdAsync(int nhanVienId);
        Task<IEnumerable<PromotionDto>> GetPromotionsAsync(string? code = null);
        Task<bool> TryCreatePromotionAsync(CreatePromotionRequest request);
        Task<bool> TryRedeemPromotionAsync(int id);
        Task MarkBillAsPaidAsync(
            int hoaDonId,
            decimal tongTienHang,
            decimal phuThu,
            decimal giamGia,
            decimal thueVat,
            decimal tongThanhToan,
            string? ghiChu, int? khuyenMaiId, int? khuyenMaiTangId);
        Task InsertPaymentTransactionAsync(
            int hoaDonId,
            int phuongThucId,
            int? phanCongId,
            int nhanVienId,
            decimal soTien,
            decimal tienKhachDua,
            decimal tienThua,
            string? maGiaoDich,
            string? ghiChu);
        Task<bool> TryUpdatePromotionAsync(int id, CreatePromotionRequest request);
        Task<string?> TryDeletePromotionAsync(int id);
        Task<string?> SetPromotionPausedAsync(int id, bool paused);
        Task<VatSettings> GetVatSettingsAsync();
        Task<VatSettings?> UpdateVatSettingsAsync(VatSettings settings);
    }
}
