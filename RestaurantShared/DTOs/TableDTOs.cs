using RestaurantShared.Models.SQLData;

namespace RestaurantShared.DTOs
{
    public record AddTableRequest(string TenBan, int SucChua, string? MaBan = null);

    public record UpdateTableRequest(string TenBan, int SucChua, string? MaBan = null);

    public record ReserveTableRequest(string TenKhachHang, string? SoDienThoai, int SoLuongKhach, DateTimeOffset ThoiGianDat)
    {
        public string? Validate(int capacity)
        {
            if (string.IsNullOrWhiteSpace(TenKhachHang) || TenKhachHang.Trim().Length > 100)
                return "Vui lòng nhập tên khách từ 1 đến 100 ký tự.";
            var phone = SoDienThoai?.Trim();
            if (!string.IsNullOrEmpty(phone) &&
                (phone.Length is < 8 or > 15 || !phone.All(char.IsAsciiDigit)))
                return "Số điện thoại phải gồm 8 đến 15 chữ số hoặc để trống.";
            if (SoLuongKhach < 1 || SoLuongKhach > capacity)
                return $"Số khách phải từ 1 đến {capacity} người.";
            if (ThoiGianDat <= DateTimeOffset.UtcNow)
                return "Vui lòng chọn ngày và giờ đến trong tương lai.";
            return null;
        }
    }

    public record InsertTablesResponse(bool IsSuccess, string? Message, List<TableDATA>? Tables = null);

    public record TableActionResponse(bool IsSuccess, string? Message, TableDATA? Table = null);
}
