using RestaurantShared.Models.SQLData;

namespace RestaurantShared.DTOs;

public sealed record CreateTakeawayRequest(Guid MaYeuCau, string? TenKhach, string? SoDienThoai,
    string? GhiChuBep, bool DongGoi, List<OrderItemRequest> Items, decimal TongDuKien)
{
    public const decimal PackagingFee = 5000m;

    public string? Validate()
    {
        if (MaYeuCau == Guid.Empty || Items is not { Count: > 0 }) return "Vui lòng chọn món.";
        if (TenKhach?.Trim().Length > 40 || GhiChuBep?.Trim().Length > 100)
            return "Tên khách tối đa 40 ký tự, ghi chú tối đa 100 ký tự.";
        if (!string.IsNullOrWhiteSpace(SoDienThoai) &&
            (SoDienThoai.Length > 15 || NormalizedPhone() is not { Length: 10 } phone ||
             phone[0] != '0' || !phone.All(char.IsAsciiDigit)))
            return "Số điện thoại phải gồm 10 chữ số và bắt đầu bằng 0.";
        return null;
    }

    public string? NormalizedPhone() => SoDienThoai?.Trim().Replace(" ", "").Replace(".", "").Replace("-", "");
}

public sealed class TakeawayDto : BillDATA
{
    public const string Preparing = "Đang chuẩn bị", Ready = "Sẵn sàng nhận", Delivered = "Đã giao", Cancelled = "Đã hủy";
    public string? TenKhach { get; set; }
    public string? SoDienThoai { get; set; }
    public string? GhiChuBep { get; set; }
    public string TrangThaiGiao { get; set; } = Preparing;
    public DateTimeOffset TaoLuc { get; set; }
    public DateTimeOffset? KetThucLuc { get; set; }
    public List<BillDetailDATA> Items { get; set; } = [];
}

public sealed record TakeawayBoard(decimal VatRate, List<TakeawayDto> Orders);
