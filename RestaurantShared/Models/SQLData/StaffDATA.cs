using System;

namespace RestaurantShared.Models.SQLData
{
    public class StaffDATA
    {
        public StaffDATA() { }
        public int Id { get; set; } // Ánh xạ từ NHANVIEN.NhanVienID để giữ hợp đồng đăng nhập.
        public string MaNV { get; set; } = string.Empty; // Mã hiển thị, ví dụ NV01.
        public string HoTen { get; set; } = string.Empty;
        public DateTimeOffset NgaySinh { get; set; } = DateTimeOffset.MinValue;
        public string GioiTinh { get; set; } = string.Empty;
        public string SoDienThoai { get; set; } = string.Empty;
        public string DiaChi { get; set; } = string.Empty;
        public string VaiTro { get; set; } = string.Empty;
        public string TrangThai { get; set; } = string.Empty;
    }
}
