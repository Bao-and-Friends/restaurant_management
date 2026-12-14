using Dapper;
using RestaurantAPI.DAO.Interface;
using RestaurantShared.Models.SQLData;

namespace RestaurantAPI.DAO.Implement
{
    public class BillDetailRepository(DbSession session) : IBillDetailRepository
    {
        public async Task<List<BillDetailDATA>> GetBillDetailsAsync(int hoaDonId)
        {
            string query = @"
                SELECT
                    ct.ChiTietID,
                    ct.HoaDonID,
                    ct.MonID,
                    m.MaMon,
                    m.TenMon,
                    m.TrangThai AS TrangThaiMon,
                    ISNULL(m.DonViTinh, N'') AS DonViTinh,
                    ct.SoLuong,
                    ct.DonGia,
                    CAST(ct.SoLuong AS decimal(18, 2)) * ct.DonGia AS ThanhTien,
                    ct.GhiChu,
                    ct.ThoiGianGoi
                FROM CHITIET_HOADON ct
                JOIN MONAN m ON ct.MonID = m.MonID
                WHERE ct.HoaDonID = @HoaDonID
                ORDER BY ct.ThoiGianGoi ASC, ct.ChiTietID ASC";

            var rows = await session.Connect.QueryAsync<BillDetailDATA>(
                query, new { HoaDonID = hoaDonId }, session.Transaction);
            return rows.ToList();
        }

        public async Task<BillDetailDATA?> GetOrderItemByIdAsync(int chiTietId)
        {
            string query = @"
                SELECT
                    ct.ChiTietID,
                    ct.HoaDonID,
                    ct.MonID,
                    m.MaMon,
                    m.TenMon,
                    ISNULL(m.DonViTinh, N'') AS DonViTinh,
                    ct.SoLuong,
                    ct.DonGia,
                    CAST(ct.SoLuong AS decimal(18, 2)) * ct.DonGia AS ThanhTien,
                    ct.GhiChu,
                    ct.ThoiGianGoi
                FROM CHITIET_HOADON ct
                JOIN MONAN m ON ct.MonID = m.MonID
                WHERE ct.ChiTietID = @ChiTietID";

            return await session.Connect.QueryFirstOrDefaultAsync<BillDetailDATA>(
                query, new { ChiTietID = chiTietId }, session.Transaction);
        }

        public async Task<BillDetailDATA?> FindMatchingOrderItemAsync(int hoaDonId, int monId, string? ghiChu)
        {
            string query = @"
                SELECT TOP 1
                    ct.ChiTietID,
                    ct.HoaDonID,
                    ct.MonID,
                    m.MaMon,
                    m.TenMon,
                    ISNULL(m.DonViTinh, N'') AS DonViTinh,
                    ct.SoLuong,
                    ct.DonGia,
                    CAST(ct.SoLuong AS decimal(18, 2)) * ct.DonGia AS ThanhTien,
                    ct.GhiChu,
                    ct.ThoiGianGoi
                FROM CHITIET_HOADON ct
                JOIN MONAN m ON ct.MonID = m.MonID
                WHERE ct.HoaDonID = @HoaDonID
                  AND ct.MonID = @MonID
                  AND ISNULL(ct.GhiChu, N'') = ISNULL(@GhiChu, N'')
                ORDER BY ct.ChiTietID ASC";

            return await session.Connect.QueryFirstOrDefaultAsync<BillDetailDATA>(
                query,
                new { HoaDonID = hoaDonId, MonID = monId, GhiChu = ghiChu },
                session.Transaction);
        }

        public async Task InsertOrderItemAsync(int hoaDonId, int monId, int soLuong, decimal donGia, string? ghiChu)
        {
            string query = @"
                INSERT INTO CHITIET_HOADON (HoaDonID, MonID, SoLuong, DonGia, GhiChu, ThoiGianGoi)
                VALUES (@HoaDonID, @MonID, @SoLuong, @DonGia, @GhiChu, GETDATE())";

            await session.Connect.ExecuteAsync(
                query,
                new { HoaDonID = hoaDonId, MonID = monId, SoLuong = soLuong, DonGia = donGia, GhiChu = ghiChu },
                session.Transaction);
        }

        public async Task UpdateOrderItemAsync(int chiTietId, int soLuong, string? ghiChu, bool refreshTime)
        {
            string query = refreshTime
                ? @"UPDATE CHITIET_HOADON
                    SET SoLuong = @SoLuong, GhiChu = @GhiChu, ThoiGianGoi = GETDATE()
                    WHERE ChiTietID = @ChiTietID"
                : @"UPDATE CHITIET_HOADON
                    SET SoLuong = @SoLuong, GhiChu = @GhiChu
                    WHERE ChiTietID = @ChiTietID";

            await session.Connect.ExecuteAsync(
                query,
                new { ChiTietID = chiTietId, SoLuong = soLuong, GhiChu = ghiChu },
                session.Transaction);
        }

        public async Task DeleteOrderItemAsync(int chiTietId)
        {
            string query = "DELETE FROM CHITIET_HOADON WHERE ChiTietID = @ChiTietID";
            await session.Connect.ExecuteAsync(query, new { ChiTietID = chiTietId }, session.Transaction);
        }
    }
}
