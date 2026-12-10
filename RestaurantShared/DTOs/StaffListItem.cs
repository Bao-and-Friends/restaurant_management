namespace RestaurantShared.DTOs
{
    public record StaffListItem(
        string MaNV,
        string HoTen,
        string? Email,
        string? SoDienThoai,
        string VaiTro,
        string? TrangThai
    );
}
