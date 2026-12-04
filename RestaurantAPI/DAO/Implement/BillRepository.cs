using Dapper;
using RestaurantAPI.DAO.Interface;
using RestaurantShared.Models.SQLData;

namespace RestaurantAPI.DAO.Implement
{
    public class BillRepository(DbSession session) : IBillRepository
    {
        private const string BillSelectSql = @"
            SELECT 
                hd.HoaDonID,
                hd.MaHoaDon,
                ISNULL(hd.BanID, 0) AS BanID,
                b.MaBan,
                b.TenBan,
                hd.NhanVienID,
                nv.HoTen AS TenNhanVien,
                hd.KhuyenMaiID,
                km.TenKM,
                hd.ThoiGianVao,
                hd.ThoiGianRa,
                hd.TongTienHang,
                hd.PhuThu,
                hd.GiamGia,
                hd.ThueVAT,
                hd.TongThanhToan,
                hd.TrangThai,
                hd.GhiChu
            FROM HOADON hd
            LEFT JOIN BAN b ON hd.BanID = b.BanID
            LEFT JOIN NHANVIEN nv ON hd.NhanVienID = nv.NhanVienID
            LEFT JOIN KHUYENMAI km ON hd.KhuyenMaiID = km.KhuyenMaiID";

        public async Task<IEnumerable<BillDATA>> GetAllBillAsync()
        {
            string query = $"{BillSelectSql} ORDER BY hd.ThoiGianVao DESC";
            return await session.Connect.QueryAsync<BillDATA>(query, transaction: session.Transaction);
        }

        public async Task<BillDATA?> GetActiveBillByTableIdAsync(int banId)
        {
            string query = $"{BillSelectSql} WHERE hd.BanID = @BanID AND hd.TrangThai = N'Chưa thanh toán'";
            return await session.Connect.QueryFirstOrDefaultAsync<BillDATA>(
                query, new { BanID = banId }, session.Transaction);
        }

        public async Task<BillDATA?> GetBillByIdAsync(int hoaDonId)
        {
            string query = $"{BillSelectSql} WHERE hd.HoaDonID = @HoaDonID";
            return await session.Connect.QueryFirstOrDefaultAsync<BillDATA>(
                query, new { HoaDonID = hoaDonId }, session.Transaction);
        }

        public async Task<int> CreateEmptyBillAsync(int banId, int nhanVienId, string? ghiChu)
        {
            // Chèn mã tạm bằng NEWID() để đảm bảo UNIQUE trước khi sinh MaHoaDon từ IDENTITY
            string query = @"
                DECLARE @TempCode varchar(20) = LEFT(REPLACE(CONVERT(varchar(36), NEWID()), '-', ''), 20);

                INSERT INTO HOADON (
                    MaHoaDon, BanID, NhanVienID, LoaiDon, ThoiGianVao,
                    TongTienHang, PhuThu, GiamGia, ThueVAT, TongThanhToan, TrangThai, GhiChu
                )
                VALUES (
                    @TempCode, @BanID, @NhanVienID, N'Tại bàn', GETDATE(),
                    0, 0, 0, 0, 0, N'Chưa thanh toán', @GhiChu
                );

                DECLARE @NewId int = CAST(SCOPE_IDENTITY() AS int);
                DECLARE @MaHoaDon varchar(20) = CASE
                    WHEN @NewId < 10000 THEN 'HD' + RIGHT('0000' + CAST(@NewId AS varchar(16)), 4)
                    ELSE 'HD' + CAST(@NewId AS varchar(16))
                END;

                UPDATE HOADON SET MaHoaDon = @MaHoaDon WHERE HoaDonID = @NewId;
                SELECT @NewId;";

            return await session.Connect.ExecuteScalarAsync<int>(
                query,
                new { BanID = banId, NhanVienID = nhanVienId, GhiChu = ghiChu },
                session.Transaction);
        }

        public async Task CancelBillAsync(int hoaDonId, string? ghiChu)
        {
            string query = @"
                UPDATE HOADON
                SET TrangThai = N'Đã hủy',
                    ThoiGianRa = GETDATE(),
                    GhiChu = COALESCE(@GhiChu, GhiChu)
                WHERE HoaDonID = @HoaDonID";
            await session.Connect.ExecuteAsync(
                query, new { HoaDonID = hoaDonId, GhiChu = ghiChu }, session.Transaction);
        }

        public async Task RecalculateBillTotalsAsync(int hoaDonId)
        {
            string query = @"
                DECLARE @TongTienHang decimal(18, 2) = (
                    SELECT ISNULL(SUM(CAST(SoLuong AS decimal(18, 2)) * DonGia), 0)
                    FROM CHITIET_HOADON
                    WHERE HoaDonID = @HoaDonID
                );

                UPDATE HOADON
                SET TongTienHang = @TongTienHang,
                    TongThanhToan = CASE
                        WHEN (@TongTienHang + PhuThu + ThueVAT - GiamGia) < 0 THEN 0
                        ELSE (@TongTienHang + PhuThu + ThueVAT - GiamGia)
                    END
                WHERE HoaDonID = @HoaDonID;";

            await session.Connect.ExecuteAsync(query, new { HoaDonID = hoaDonId }, session.Transaction);
        }
    }
}
