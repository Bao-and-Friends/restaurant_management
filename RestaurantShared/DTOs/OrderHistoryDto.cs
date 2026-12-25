namespace RestaurantShared.DTOs;

public sealed class OrderNotice
{
    public int LichSuID { get; init; }
    public int HoaDonID { get; init; }
    public string MaHoaDon { get; init; } = "";
    public string TenBan { get; init; } = "";
    public DateTime ThoiGian { get; init; }
    public bool IsRead { get; init; }
}

public sealed record OrderLineChange(int MonID, string TenMon, int Before, int After, decimal DonGia, string? GhiChu);

// Chụp lại tên bàn, tên món và giá bán tại thời điểm xác nhận.
public sealed record OrderChange(string TenBan, decimal SubtotalBefore, List<OrderLineChange> Lines);

public class OrderHistoryDto
{
    public int LichSuID { get; init; }
    public string MaHoaDon { get; init; } = "";
    public string HoTen { get; init; } = "";
    public DateTime ThoiGian { get; init; }
    public string HanhDong { get; init; } = "";
    public string? LyDo { get; init; }
    public string? LegacyText { get; set; }
    public OrderChange? Change { get; set; }
}
