namespace RestaurantShared.Models.SQLData
{
    public class DishCategoryDATA
    {
        public DishCategoryDATA() { }

        public DishCategoryDATA(int danhMucID, string tenDanhMuc)
        {
            DanhMucID = danhMucID;
            TenDanhMuc = tenDanhMuc;
        }

        public int DanhMucID { get; set; }
        public string TenDanhMuc { get; set; } = string.Empty;
    }
}
