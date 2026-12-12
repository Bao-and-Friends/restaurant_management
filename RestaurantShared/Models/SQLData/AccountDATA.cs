using System;
using System.Data;

namespace RestaurantShared.Models.SQLData
{
    public class AccountDATA
    {
        public AccountDATA() { }
        public int TaiKhoanID { get; set; }
        public int NhanVienID { get; set; } // Khóa ngoại đến NHANVIEN(NhanVienID).
        public string TenDangNhap { get; set; } = string.Empty;
        public string MatKhau { get; set; } = string.Empty;
        public string TrangThai { get; set; } = string.Empty;
        public DateTime? NgayTao { get; set; }
        public string? Email { get; set; }
    }
}
