namespace RestaurantShared.Models.SQLData
{
    public class DishDATA
    {
        public DishDATA() { }
        public int MonID { get; set; }
        public string MaMon { get; set; } = string.Empty;
        public string TenMon { get; set; } = string.Empty;
        public decimal DonGia { get; set; }
        public string DonViTinh { get; set; } = string.Empty;
        public int DanhMucID { get; set; }
        public string TenDanhMuc { get; set; } = string.Empty;
        public string MoTa { get; set; } = string.Empty;
        public string? TrangThai { get; set; }

        public List<RestaurantShared.DTOs.RecipeIngredient> DinhLuong { get; set; } = [];
        public static bool IsAvailableForOrdering(string? status) =>
            string.Equals(status?.Trim(), "Đang bán", StringComparison.OrdinalIgnoreCase);
    }
}
