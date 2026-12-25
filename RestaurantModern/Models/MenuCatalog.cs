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
                DinhLuong = d.DinhLuong,
                Icon = ResolveIcon(category)
            };
        });
    }

    public DishCategoryDATA FindFilter(int id) =>
        Filters.FirstOrDefault(c => c.DanhMucID == id) ?? Filters[0];

    public IEnumerable<MenuItemModel> Filter(int categoryId, string searchText)
    {
        var search = new SearchQuery(searchText);
        return Dishes.Values.Where(item =>
            (categoryId == 0 || item.DanhMucID == categoryId) &&
            (search.Matches(item.TenMon) || search.Matches(item.MaMon)));
    }

    // Tính lượng cần cho toàn bộ giỏ, kể cả các món đang bị ẩn bởi bộ lọc.
    private Dictionary<int, decimal> RequiredAmounts(IEnumerable<OrderDetailItem> cart, out bool valid)
    {
        var totals = new Dictionary<int, decimal>();
        valid = true;
        foreach (var item in cart)
        {
            if (!Dishes.TryGetValue(item.MonID, out var dish) || !dish.ConMon)
            {
                valid = false;
                continue;
            }
            foreach (var r in dish.DinhLuong)
                totals[r.NguyenLieuID] = totals.GetValueOrDefault(r.NguyenLieuID) + item.SoLuong * r.SoLuongCan;
        }
        return totals;
    }

    public static string? ValidateQuantityInput(string text, out int quantity)
    {
        if (!int.TryParse(text.Trim(), System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture, out quantity))
            return "Nhập số nguyên từ 0 trở lên. Nhập 0 để bỏ món.";
        return null;
    }

    public string? ValidateQuantity(IEnumerable<OrderDetailItem> cart, OrderDetailItem item, string text, out int quantity)
    {
        var error = ValidateQuantityInput(text, out quantity);
        if (error != null || quantity == 0) return error;
        if (!Dishes.TryGetValue(item.MonID, out var dish) || !dish.ConMon)
            return "Món không còn phục vụ. Nhập 0 để bỏ món.";

        // Phần đã chọn của chính dòng này được thay thế, không trừ hai lần.
        var used = RequiredAmounts(cart.Where(other => other != item), out _);
        var limit = dish.DinhLuong.Min(r => (decimal?)r.Capacity(used.GetValueOrDefault(r.NguyenLieuID)));
        return quantity > limit ? $"Kho chỉ đủ tối đa {limit:0} {dish.DonViTinh}." : null;
    }

    public (bool Valid, string Preview) PreviewOrder(IEnumerable<OrderDetailItem> cart)
    {
        var totals = RequiredAmounts(cart, out var valid);
        var preview = new List<string>();
        var affected = new List<string>();
        foreach (var dish in Dishes.Values)
        {
            dish.Remaining = dish.DinhLuong.Min(r => (decimal?)r.Capacity(totals.GetValueOrDefault(r.NguyenLieuID)));
            if (dish.ConMon && dish.Remaining == 0 && dish.Capacity > 0)
                affected.Add(dish.TenMon);
        }
        foreach (var r in Dishes.Values.SelectMany(d => d.DinhLuong).DistinctBy(r => r.NguyenLieuID))
        {
            if (!totals.TryGetValue(r.NguyenLieuID, out var needed)) continue;
            var left = r.SoLuongTon - needed;
            if (left < 0) valid = false;
            if (r.TenNL != null)
                preview.Add($"{r.TenNL}   {r.SoLuongTon:0.##} → {left:0.##} {r.DonViTinh}");
        }
        if (preview.Count > 0) preview.Insert(0, "Kho sau khi xác nhận");
        if (valid && affected.Count > 0)
            preview.Add("Sau đơn này không đủ để làm thêm: " + string.Join(", ", affected));
        return (valid, string.Join(Environment.NewLine, preview));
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
