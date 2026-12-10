using ErrorOr;
using RestaurantAPI.DAO.Interface;
using RestaurantAPI.Services.Interface;
using RestaurantShared.DTOs;

namespace RestaurantAPI.Services.Implement
{
    public class ReportService(IReportRepository reportRepo) : IReportService
    {
        private static readonly string[] ChartPalette =
        [
            "#2563EB",
            "#60A5FA",
            "#10B981",
            "#F59E0B",
            "#8B5CF6"
        ];

        public async Task<ErrorOr<RevenueReportResponse>> GetRevenueReportAsync(DateTime? fromDate, DateTime? toDate)
        {
            var end = (toDate ?? DateTime.Today).Date;
            var start = (fromDate ?? end.AddDays(-6)).Date;

            if (start > end)
                return Error.Validation("Report.InvalidDateRange", "Ngày bắt đầu không được lớn hơn ngày kết thúc!");

            if ((end - start).TotalDays > 90)
                return Error.Validation("Report.RangeTooLarge", "Khoảng thời gian thống kê tối đa là 90 ngày!");

            var endExclusive = end.AddDays(1);

            var (totalRevenue, paidCount) = await reportRepo.GetRevenueSummaryAsync(start, endExclusive);
            int occupiedTables = await reportRepo.GetOccupiedTableCountAsync();
            var rawDaily = await reportRepo.GetDailyRevenueAsync(start, endExclusive);
            var rawTopDishes = await reportRepo.GetTopSellingDishesAsync(start, endExclusive, 5);

            var dailyMap = rawDaily.ToDictionary(d => d.Date.Date);
            var dailySeries = new List<DailyRevenueItem>();
            for (var d = start; d <= end; d = d.AddDays(1))
            {
                if (dailyMap.TryGetValue(d, out var found))
                {
                    dailySeries.Add(found with { Label = d.ToString("dd/MM") });
                }
                else
                {
                    dailySeries.Add(new DailyRevenueItem(d, d.ToString("dd/MM"), 0, 0));
                }
            }

            int topTotalQty = rawTopDishes.Sum(x => x.TotalQuantity);
            var topDishes = new List<TopSellingDishItem>();
            for (int i = 0; i < rawTopDishes.Count; i++)
            {
                var item = rawTopDishes[i];
                decimal pct = topTotalQty > 0
                    ? Math.Round((decimal)item.TotalQuantity * 100m / topTotalQty, 1, MidpointRounding.AwayFromZero)
                    : 0m;
                string color = ChartPalette[i % ChartPalette.Length];
                topDishes.Add(item with { Percentage = pct, ColorHex = color });
            }

            decimal avgBill = paidCount > 0
                ? Math.Round(totalRevenue / paidCount, 0, MidpointRounding.AwayFromZero)
                : 0m;

            return new RevenueReportResponse(
                true,
                "Tải báo cáo doanh thu thành công!",
                start,
                end,
                totalRevenue,
                paidCount,
                avgBill,
                occupiedTables,
                dailySeries,
                topDishes,
                topTotalQty);
        }
    }
}
