using System;

namespace RestaurantShared.Models.SQLData
{
    public class AccountDATA
    {
        public AccountDATA() { }
        public int TaiKhoanID { get; set; }
        public string MaTaiKhoan { get; set; } = string.Empty;
        public int NhanVienID { get; set; }
        public string TenDangNhap { get; set; } = string.Empty;
        public string MatKhau { get; set; } = string.Empty;
        public string? TrangThai { get; set; }
        public DateTime? NgayTao { get; set; }
    }
}
