namespace RestaurantAPI.DAO.Interface
{
    public interface IAdjustmentLogRepository
    {
        Task InsertAdjustmentLogAsync(int hoaDonId, int nhanVienId, string hanhDong, string? noiDungCu, string? noiDungMoi, string? lyDo);
    }
}
