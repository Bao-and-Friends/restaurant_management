using RestaurantShared.Models.SQLData;

namespace RestaurantModern.Models;

// Quản lý thực đơn và gọi món dùng cùng cách ánh xạ, tìm kiếm và lọc theo mã danh mục.
public sealed class MenuCatalog
{
    public static MenuCatalog Empty { get; } = new([], []);
    public IReadOnlyList<DishCategoryDATA> Categories { get; }
    public IReadOnlyList<DishCategoryDATA> Filters { get; }
    public IReadOnlyDictionary<int, MenuItemModel> Dishes { get; }

    public MenuCatalog(IReadOnlyList<DishDATA> dishes, IReadOnlyList<DishCategoryDATA> categories)
    {
        Categories = categories;
        // "Tất cả" chỉ dùng để lọc, không đưa vào danh mục của form thêm/sửa.
        Filters = [new DishCategoryDATA(0, "Tất cả"), .. categories];
        var names = categories.ToDictionary(c => c.DanhMucID, c => c.TenDanhMuc);
        Dishes = dishes.ToDictionary(d => d.MonID, d =>
        {
            var category = names[d.DanhMucID];
            return new MenuItemModel
            {
                MonID = d.MonID,
                DanhMucID = d.DanhMucID,
                MaMon = d.MaMon,
                TenMon = d.TenMon,
                DanhMuc = category,
                DonGia = d.DonGia,
                DonViTinh = d.DonViTinh,
                MoTa = d.MoTa,
                TrangThai = d.TrangThai,
                Icon = ResolveIcon(category)
            };
        });
    }

    public DishCategoryDATA FindFilter(int id) =>
        Filters.FirstOrDefault(c => c.DanhMucID == id) ?? Filters[0];

    public IEnumerable<MenuItemModel> Filter(int categoryId, string searchText)
    {
        var search = searchText.Trim();
        return Dishes.Values.Where(item =>
            (categoryId == 0 || item.DanhMucID == categoryId) &&
            (search.Length == 0 || item.TenMon.Contains(search, StringComparison.OrdinalIgnoreCase)
                                || item.MaMon.Contains(search, StringComparison.OrdinalIgnoreCase)));
    }

    private static string ResolveIcon(string category)
    {
        var cat = category.ToLowerInvariant();
        if (cat.Contains("lẩu") || cat.Contains("nướng")) return "🍲";
        if (cat.Contains("hải sản") || cat.Contains("tôm") || cat.Contains("cá") || cat.Contains("mực")) return "🦐";
        if (cat.Contains("khai vị") || cat.Contains("gỏi") || cat.Contains("rau")) return "🥗";
        if (cat.Contains("uống") || cat.Contains("bia") || cat.Contains("nước")) return "🍺";
        if (cat.Contains("bò") || cat.Contains("thịt") || cat.Contains("heo") || cat.Contains("gà")) return "🥩";
        return "🍽";
    }
}
