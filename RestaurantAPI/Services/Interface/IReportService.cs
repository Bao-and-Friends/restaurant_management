using ErrorOr;
using RestaurantShared.DTOs;

namespace RestaurantAPI.Services.Interface
{
    public interface IReportService
    {
        Task<ErrorOr<RevenueReportResponse>> GetRevenueReportAsync(DateTime? fromDate, DateTime? toDate);
    }
}
