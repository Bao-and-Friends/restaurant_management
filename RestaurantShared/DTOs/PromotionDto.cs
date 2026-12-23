namespace RestaurantShared.DTOs;

public sealed class PromotionDto
{
    public int KhuyenMaiID { get; init; }
    public string MaKM { get; init; } = "";
    public string TenKM { get; init; } = "";
    public string LoaiKM { get; init; } = "";
    public decimal GiaTri { get; init; }
    public decimal DieuKienToiThieu { get; init; }
    public DateTime NgayKetThuc { get; init; }
    public string TrangThai { get; init; } = "";

    // Dùng chung cho báo giá WPF và kiểm tra lại trên hóa đơn đã khóa lúc checkout.
    public decimal DiscountFor(decimal subtotal)
    {
        if (TrangThai != "Đang áp dụng" || subtotal < DieuKienToiThieu || subtotal <= 0) return 0;
        var amount = LoaiKM switch
        {
            "Phần trăm" => subtotal * GiaTri / 100m,
            "Tiền mặt" => GiaTri,
            _ => 0m
        };
        return Math.Clamp(Math.Round(amount, 0, MidpointRounding.AwayFromZero), 0m, subtotal);
    }
}
