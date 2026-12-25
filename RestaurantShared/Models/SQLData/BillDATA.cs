using System;

namespace RestaurantShared.Models.SQLData
{
    public class BillDATA
    {
        public BillDATA() { }
        public int HoaDonID { get; set; }
        public string MaHoaDon { get; set; } = string.Empty;
        // Bill API trả 0 cho hóa đơn mang về có BanID NULL trong SQL.
        public int BanID { get; set; }
        public string LoaiDon { get; set; } = "Tại bàn";
        public int? KhachHangID { get; set; }
        public string? MaBan { get; set; }
        public string? TenBan { get; set; }
        // Người lập hóa đơn (HOADON). Checkout không thay đổi hai trường này.
        public int? NhanVienID { get; set; }
        public string? TenNhanVien { get; set; }
        // Người thu tiền của giao dịch thành công (THANHTOAN), có thể thiếu ở hóa đơn cũ.
        public int? ThuNganID { get; set; }
        public string? TenThuNgan { get; set; }
        public int? KhuyenMaiID { get; set; }
        public int? KhuyenMaiTangID { get; set; }
        public string? TenKMTang { get; set; }
        public string? TenKM { get; set; }
        public DateTime ThoiGianVao { get; set; }
        public DateTime? ThoiGianRa { get; set; }
        public decimal TongTienHang { get; set; }
        public decimal PhuThu { get; set; }
        public decimal GiamGia { get; set; }
        // Chỉ trả thuế suất dự kiến cho hóa đơn đang mở.
        public decimal? VatRate { get; set; }
        public decimal ThueVAT { get; set; }
        public decimal TongThanhToan { get; set; }
        public string TrangThai { get; set; } = "Chưa thanh toán";
        public string? GhiChu { get; set; }
        public string? PhuongThucThanhToan { get; set; }
    }
}
