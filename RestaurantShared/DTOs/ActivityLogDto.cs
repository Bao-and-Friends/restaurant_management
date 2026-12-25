namespace RestaurantShared.DTOs;

public sealed class ActivityLogDto
{
    public DateTime? ThoiGian { get; init; }
    public string NguoiThucHien { get; init; } = "";
    public string ChucNang { get; init; } = "";
    public string HanhDong { get; init; } = "";
    public string KetQua { get; init; } = "";
}
