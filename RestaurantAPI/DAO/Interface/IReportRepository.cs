using RestaurantShared.DTOs;

namespace RestaurantAPI.DAO.Interface
{
    public interface IReportRepository
    {
        Task<(decimal TotalRevenue, int PaidBillCount)> GetRevenueSummaryAsync(DateTime fromDate, DateTime toDateExclusive);
        Task<int> GetOccupiedTableCountAsync();
        Task<List<DailyRevenueItem>> GetDailyRevenueAsync(DateTime fromDate, DateTime toDateExclusive);
        Task<List<TopSellingDishItem>> GetTopSellingDishesAsync(DateTime fromDate, DateTime toDateExclusive, int topCount = 5);
    }
}
