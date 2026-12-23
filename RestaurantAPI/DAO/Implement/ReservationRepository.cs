using Dapper;
using RestaurantAPI.DAO.Interface;
using RestaurantShared.DTOs;

namespace RestaurantAPI.DAO.Implement
{
    public class ReservationRepository(DbSession session) : IReservationRepository
    {
        public async Task<bool> TryInsertAsync(int banId, int nhanVienId, ReserveTableRequest request)
        {
            // Giữ khóa trên bàn đã chuyển sang Đã Đặt trong cùng transaction.
            const string sql = @"
                INSERT INTO DATBAN (BanID, NhanVienID, TenKhachHang, SoDienThoai, SoLuongKhach, ThoiGianDat, TrangThai)
                SELECT BanID, @NhanVienID, @TenKhachHang, @SoDienThoai, @SoLuongKhach, @ThoiGianDat, N'Chờ nhận'
                FROM BAN
                WHERE BanID = @BanID AND SucChua >= @SoLuongKhach
                  AND NOT EXISTS (SELECT 1 FROM DATBAN WHERE BanID = @BanID AND TrangThai = N'Chờ nhận')
                  AND NOT EXISTS (SELECT 1 FROM HOADON WHERE BanID = @BanID AND TrangThai = N'Chưa thanh toán');";
            return await session.Connect.ExecuteAsync(sql, new
            {
                BanID = banId,
                NhanVienID = nhanVienId,
                TenKhachHang = request.TenKhachHang.Trim(),
                SoDienThoai = request.SoDienThoai?.Trim() ?? string.Empty,
                request.SoLuongKhach,
                // DATBAN lưu giờ tại nhà hàng, giữ nguyên giờ hiển thị trên máy đặt.
                ThoiGianDat = request.ThoiGianDat.DateTime
            }, session.Transaction) == 1;
        }

        public async Task MarkPendingReservationAsArrivedAsync(int banId)
        {
            string query = @"
                UPDATE DATBAN
                SET TrangThai = N'Đã nhận bàn'
                WHERE DatBanID = (
                    SELECT TOP 1 DatBanID
                    FROM DATBAN
                    WHERE BanID = @BanID AND TrangThai = N'Chờ nhận'
                    ORDER BY ThoiGianDat ASC
                )";
            await session.Connect.ExecuteAsync(query, new { BanID = banId }, session.Transaction);
        }
    }
}
