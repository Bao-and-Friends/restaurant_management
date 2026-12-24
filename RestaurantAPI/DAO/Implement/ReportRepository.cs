using Dapper;
using RestaurantAPI.DAO.Interface;
using RestaurantShared.DTOs;

namespace RestaurantAPI.DAO.Implement
{
    public class ReportRepository(DbSession session) : IReportRepository
    {
        public async Task<(decimal TotalRevenue, int PaidBillCount)> GetRevenueSummaryAsync(DateTime fromDate, DateTime toDateExclusive)
        {
            string sql = @"
                SELECT
                    ISNULL(SUM(TongThanhToan), 0) AS TotalRevenue,
                    COUNT(*) AS PaidBillCount
                FROM HOADON
                WHERE TrangThai = N'Đã thanh toán'
                  AND COALESCE(ThoiGianRa, ThoiGianVao) >= @FromDate
                  AND COALESCE(ThoiGianRa, ThoiGianVao) < @ToDateExclusive;";

            return await session.Connect.QueryFirstAsync<(decimal TotalRevenue, int PaidBillCount)>(
                sql,
                new { FromDate = fromDate, ToDateExclusive = toDateExclusive },
                session.Transaction);
        }

        public async Task<int> GetOccupiedTableCountAsync()
        {
            string sql = "SELECT COUNT(*) FROM BAN WHERE TrangThai = N'Có Khách';";
            return await session.Connect.ExecuteScalarAsync<int>(sql, transaction: session.Transaction);
        }

        public async Task<List<DailyRevenueItem>> GetDailyRevenueAsync(DateTime fromDate, DateTime toDateExclusive)
        {
            string sql = @"
                SELECT
                    CAST(COALESCE(ThoiGianRa, ThoiGianVao) AS date) AS [Date],
                    CAST('' AS nvarchar(20)) AS [Label],
                    ISNULL(SUM(TongThanhToan), 0) AS Revenue,
                    COUNT(*) AS PaidBills
                FROM HOADON
                WHERE TrangThai = N'Đã thanh toán'
                  AND COALESCE(ThoiGianRa, ThoiGianVao) >= @FromDate
                  AND COALESCE(ThoiGianRa, ThoiGianVao) < @ToDateExclusive
                GROUP BY CAST(COALESCE(ThoiGianRa, ThoiGianVao) AS date)
                ORDER BY [Date] ASC;";

            var rows = await session.Connect.QueryAsync<DailyRevenueItem>(
                sql,
                new { FromDate = fromDate, ToDateExclusive = toDateExclusive },
                session.Transaction);

            return rows.ToList();
        }

        public async Task<List<TopSellingDishItem>> GetTopSellingDishesAsync(DateTime fromDate, DateTime toDateExclusive, int topCount = 5)
        {
            string sql = @"
                SELECT TOP (@TopCount)
                    m.MonID,
                    m.TenMon,
                    SUM(ct.SoLuong) AS TotalQuantity,
                    SUM(CAST(ct.SoLuong AS decimal(18, 2)) * ct.DonGia) AS TotalRevenue,
                    CAST(0 AS decimal(5, 2)) AS Percentage,
                    CAST('' AS varchar(16)) AS ColorHex
                FROM CHITIET_HOADON ct
                JOIN HOADON hd ON ct.HoaDonID = hd.HoaDonID
                JOIN MONAN m ON ct.MonID = m.MonID
                JOIN DANHMUCMON dm ON dm.DanhMucID = m.DanhMucID
                WHERE hd.TrangThai = N'Đã thanh toán'
                  AND dm.TenDanhMuc IN (N'Món Nướng - Chiên', N'Lẩu & Nước Dùng', N'Món No')
                  AND COALESCE(hd.ThoiGianRa, hd.ThoiGianVao) >= @FromDate
                  AND COALESCE(hd.ThoiGianRa, hd.ThoiGianVao) < @ToDateExclusive
                GROUP BY m.MonID, m.TenMon
                ORDER BY TotalQuantity DESC, TotalRevenue DESC, m.MonID;";

            var rows = await session.Connect.QueryAsync<TopSellingDishItem>(
                sql,
                new { FromDate = fromDate, ToDateExclusive = toDateExclusive, TopCount = topCount },
                session.Transaction);

            return rows.ToList();
        }
    }
}
