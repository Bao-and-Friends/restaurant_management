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
                    CASE WHEN m.TrangThai = N'Đang bán' AND EXISTS (
                        SELECT 1 FROM DINHLUONG_MONAN r JOIN NGUYENLIEU n ON n.NguyenLieuID = r.NguyenLieuID
                        WHERE r.MonID = m.MonID AND r.SoLuongCan > n.SoLuongTon)
                        THEN N'Thiếu nguyên liệu' ELSE m.TrangThai END AS TrangThaiMon,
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

        public async Task<int> InsertOrderItemAsync(int hoaDonId, int monId, int soLuong, decimal donGia, string? ghiChu)
        {
            string query = @"
                INSERT INTO CHITIET_HOADON (HoaDonID, MonID, SoLuong, DonGia, GhiChu, ThoiGianGoi)
                VALUES (@HoaDonID, @MonID, @SoLuong, @DonGia, @GhiChu, GETDATE());
                SELECT CAST(SCOPE_IDENTITY() AS int);";

            return await session.Connect.ExecuteScalarAsync<int>(
                query,
                new { HoaDonID = hoaDonId, MonID = monId, SoLuong = soLuong, DonGia = donGia, GhiChu = ghiChu },
                session.Transaction);
        }

        public async Task<bool> ApplyGiftAsync(BillDetailDATA item, int freeUnits, string marker)
        {
            if (freeUnits <= 0 || freeUnits > item.SoLuong) return false;
            var note = string.IsNullOrWhiteSpace(item.GhiChu) ? marker : $"{marker} · {item.GhiChu}";
            // Giữ nguyên ghi chú dài, mã quà vẫn được lưu trên HOADON.
            if (note.Length > 500) note = item.GhiChu;
            const string sql = @"
                UPDATE dbo.CHITIET_HOADON
                SET SoLuong = CASE WHEN SoLuong > @Free THEN SoLuong - @Free ELSE SoLuong END,
                    DonGia = CASE WHEN SoLuong = @Free THEN 0 ELSE DonGia END,
                    GhiChu = CASE WHEN SoLuong = @Free THEN @Note ELSE GhiChu END
                WHERE ChiTietID = @ChiTietID AND HoaDonID = @HoaDonID AND MonID = @MonID
                  AND SoLuong = @SoLuong AND DonGia = @DonGia;
                IF @@ROWCOUNT <> 1
                BEGIN
                    SELECT CAST(0 AS bit);
                    RETURN;
                END;
                IF @Free < @SoLuong
                    INSERT INTO dbo.CHITIET_HOADON (HoaDonID, MonID, SoLuong, DonGia, GhiChu, ThoiGianGoi)
                    SELECT HoaDonID, MonID, @Free, 0, @Note, ThoiGianGoi
                    FROM dbo.CHITIET_HOADON WHERE ChiTietID = @ChiTietID;
                SELECT CAST(1 AS bit);";
            return await session.Connect.ExecuteScalarAsync<bool>(sql, new
            {
                item.ChiTietID, item.HoaDonID, item.MonID, item.SoLuong, item.DonGia, Free = freeUnits, Note = note
            }, session.Transaction);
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
