using RestaurantShared.DTOs;

namespace RestaurantModern.ViewModels;

public sealed class OrderHistoryItem(OrderHistoryDto entry)
{
    public OrderHistoryDto Entry { get; } = entry;
    public string Caption => $"#{Entry.LichSuID}  ·  {Entry.ThoiGian:HH:mm:ss  dd/MM/yyyy}  ·  {Entry.HoTen}";
    public string Title => Entry.Change is { } data ? $"{Entry.HanhDong} · {data.TenBan}" : Entry.HanhDong;
    public bool IsOrder => Entry.Change?.Lines.Any(l => l.After > l.Before) == true;
    public decimal? Delta => Entry.Change?.Lines.Sum(l => (l.After - l.Before) * l.DonGia);
    public string Color => Delta switch { > 0 => "#08723F", < 0 => "#C52D36", _ => "#64748B" };
    public string Symbol => Delta > 0 ? "+" : Delta < 0 ? "−" : "•";
    public string Amount => Delta?.ToString("+#,0 đ;-#,0 đ;0 đ") ?? "—";
    public string Subtotal => Entry.Change is { } c
        ? $"Tạm tính trước ưu đãi    {c.SubtotalBefore:N0} đ   →   {c.SubtotalBefore + Delta:N0} đ"
        : Entry.LegacyText ?? "";
    public string? Reason => string.IsNullOrWhiteSpace(Entry.LyDo) ? null : $"Lý do · {Entry.LyDo}";
    public IEnumerable<string>? Lines => Entry.Change?.Lines.Select(l =>
        $"{l.TenMon}   {l.Before} → {l.After}   ·   Đơn giá {l.DonGia:N0} đ" +
        (string.IsNullOrWhiteSpace(l.GhiChu) ? "" : $"   ·   {l.GhiChu}"));
}
