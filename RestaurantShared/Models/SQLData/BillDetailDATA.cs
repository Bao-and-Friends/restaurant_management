using System;

namespace RestaurantShared.Models.SQLData
{
    public class BillDetailDATA : RestaurantShared.DTOs.IPromotionLine
    {
        public int ChiTietID { get; set; }
        public int HoaDonID { get; set; }
        public int MonID { get; set; }
        public string MaMon { get; set; } = string.Empty;
        public string TenMon { get; set; } = string.Empty;
        public string? TrangThaiMon { get; set; }
        public string DonViTinh { get; set; } = string.Empty;
        public int SoLuong { get; set; }
        public decimal DonGia { get; set; }
        public decimal ThanhTien { get; set; }
        public string? GhiChu { get; set; }
        public DateTime ThoiGianGoi { get; set; }
    }
}
