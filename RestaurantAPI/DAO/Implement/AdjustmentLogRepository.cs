using Dapper;
using RestaurantAPI.DAO.Interface;

namespace RestaurantAPI.DAO.Implement
{
    public class AdjustmentLogRepository(DbSession session) : IAdjustmentLogRepository
    {
        public async Task InsertAdjustmentLogAsync(
            int hoaDonId, int nhanVienId, string hanhDong, string? noiDungCu, string? noiDungMoi, string? lyDo)
        {
            string query = @"
                INSERT INTO LICHSU_DIEUCHINH (HoaDonID, NhanVienID, ThoiGian, HanhDong, NoiDungCu, NoiDungMoi, LyDo)
                VALUES (@HoaDonID, @NhanVienID, GETDATE(), @HanhDong, @NoiDungCu, @NoiDungMoi, @LyDo)";
            await session.Connect.ExecuteAsync(
                query,
                new
                {
                    HoaDonID = hoaDonId,
                    NhanVienID = nhanVienId,
                    HanhDong = hanhDong,
                    NoiDungCu = noiDungCu,
                    NoiDungMoi = noiDungMoi,
                    LyDo = lyDo
                },
                session.Transaction);
        }
    }
}
