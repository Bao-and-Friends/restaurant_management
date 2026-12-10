namespace RestaurantShared.DTOs;

public record DailyRevenueItem(
    DateTime Date,
    string Label,
    decimal Revenue,
    int PaidBills
);

public record TopSellingDishItem(
    int MonID,
    string TenMon,
    int TotalQuantity,
    decimal TotalRevenue,
    decimal Percentage,
    string ColorHex
);

public record RevenueReportResponse(
    bool IsSuccess,
    string? Message,
    DateTime FromDate,
    DateTime ToDate,
    decimal TotalRevenue,
    int PaidBillCount,
    decimal AverageBillValue,
    int ActiveTableCount,
    List<DailyRevenueItem> DailyRevenue,
    List<TopSellingDishItem> TopDishes,
    int TotalSoldQuantity
);
