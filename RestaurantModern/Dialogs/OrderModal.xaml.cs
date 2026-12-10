using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using RestaurantModern.Models;
using RestaurantShared.Models.SQLData;

namespace RestaurantModern.Dialogs;

public partial class OrderModal : Window
{
    private readonly List<MenuItemModel> _availableDishes = [];
    private string _currentCategory = "Tất cả";

    public ObservableCollection<OrderDetailItem> SelectedItems { get; } = [];

    public OrderModal(string tableName, IEnumerable<DishDATA>? serverDishes = null)
    {
        InitializeComponent();
        TxtModalTitle.Text = $"Gọi món · {tableName}";

        LstSelectedItems.ItemsSource = SelectedItems;
        SelectedItems.CollectionChanged += (_, _) => UpdateSummary();

        InitAvailableDishes(serverDishes);
        ApplyFilter();
    }

    private void InitAvailableDishes(IEnumerable<DishDATA>? serverDishes)
    {
        _availableDishes.Clear();

        var dishList = serverDishes?
            .Where(d => string.IsNullOrWhiteSpace(d.TrangThai)
                        || string.Equals(d.TrangThai.Trim(), "Đang bán", StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (dishList is { Count: > 0 })
        {
            foreach (var d in dishList)
            {
                _availableDishes.Add(new MenuItemModel
                {
                    MonID = d.MonID,
                    DanhMucID = d.DanhMucID,
                    MaMon = d.MaMon,
                    TenMon = d.TenMon,
                    DanhMuc = string.IsNullOrWhiteSpace(d.TenDanhMuc) ? "Món chính" : d.TenDanhMuc,
                    DonGia = d.DonGia,
                    DonViTinh = d.DonViTinh,
                    Icon = ResolveIcon(d.TenDanhMuc)
                });
            }
        }
        else
        {
            _availableDishes.AddRange([
                new() { MonID = 1, MaMon = "M001", TenMon = "Lẩu Thái Hải Sản Thập Cẩm", DanhMuc = "Lẩu & Nướng", DonGia = 350000, Icon = "🍲" },
                new() { MonID = 2, MaMon = "M002", TenMon = "Lẩu Bò Nhúng Giấm", DanhMuc = "Lẩu & Nướng", DonGia = 320000, Icon = "🍲" },
                new() { MonID = 3, MaMon = "M003", TenMon = "Bò Nướng Tảng Sốt Tiêu", DanhMuc = "Món chính", DonGia = 189000, Icon = "🥩" },
                new() { MonID = 4, MaMon = "M004", TenMon = "Sườn Heo Nướng BBQ", DanhMuc = "Món chính", DonGia = 175000, Icon = "🍖" },
                new() { MonID = 5, MaMon = "M005", TenMon = "Gà Hấp Lá Chanh", DanhMuc = "Món chính", DonGia = 160000, Icon = "🍗" },
                new() { MonID = 6, MaMon = "M006", TenMon = "Mực Chiên Bơ Tỏi", DanhMuc = "Món chính", DonGia = 145000, Icon = "🦑" },
                new() { MonID = 7, MaMon = "M007", TenMon = "Tôm Sú Hấp Bia", DanhMuc = "Món chính", DonGia = 195000, Icon = "🦐" },
                new() { MonID = 8, MaMon = "M011", TenMon = "Bia Tiger Crystal (Lon)", DanhMuc = "Đồ uống", DonGia = 28000, Icon = "🍺" },
                new() { MonID = 9, MaMon = "M012", TenMon = "Bia Heineken Silver (Lon)", DanhMuc = "Đồ uống", DonGia = 32000, Icon = "🍺" },
                new() { MonID = 10, MaMon = "M013", TenMon = "Nước Ngọt Coca Cola", DanhMuc = "Đồ uống", DonGia = 18000, Icon = "🥤" },
                new() { MonID = 11, MaMon = "M014", TenMon = "Nước Suối Lavie", DanhMuc = "Đồ uống", DonGia = 12000, Icon = "💧" },
            ]);
        }

        var categories = new List<string> { "Tất cả" };
        categories.AddRange(_availableDishes
            .Select(d => d.DanhMuc)
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(c => c));
        LstCategories.ItemsSource = categories;
    }

    private static string ResolveIcon(string? category)
    {
        if (string.IsNullOrWhiteSpace(category)) return "🍽";
        var cat = category.ToLowerInvariant();
        if (cat.Contains("lẩu") || cat.Contains("nướng")) return "🍲";
        if (cat.Contains("hải sản") || cat.Contains("tôm") || cat.Contains("cá") || cat.Contains("mực")) return "🦐";
        if (cat.Contains("khai vị") || cat.Contains("gỏi") || cat.Contains("rau")) return "🥗";
        if (cat.Contains("uống") || cat.Contains("bia") || cat.Contains("nước")) return "🍺";
        if (cat.Contains("bò") || cat.Contains("thịt") || cat.Contains("heo") || cat.Contains("gà")) return "🥩";
        return "🍽";
    }

    private void ApplyFilter()
    {
        var q = _availableDishes.AsEnumerable();
        if (_currentCategory != "Tất cả")
            q = q.Where(x => string.Equals(x.DanhMuc, _currentCategory, StringComparison.OrdinalIgnoreCase));

        var search = TxtSearchDish.Text?.Trim() ?? string.Empty;
        if (!string.IsNullOrEmpty(search))
        {
            q = q.Where(x => x.TenMon.Contains(search, StringComparison.OrdinalIgnoreCase)
                             || x.MaMon.Contains(search, StringComparison.OrdinalIgnoreCase));
        }

        LstDishes.ItemsSource = q.ToList();
    }

    private void Category_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string cat)
        {
            _currentCategory = cat;
            ApplyFilter();
        }
    }

    private void SearchDish_TextChanged(object sender, TextChangedEventArgs e)
    {
        ApplyFilter();
    }

    private void PickDish_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is MenuItemModel dish)
        {
            var existing = SelectedItems.FirstOrDefault(x =>
                (dish.MonID > 0 && x.MonID == dish.MonID) || x.MaMon == dish.MaMon);
            if (existing != null)
            {
                existing.SoLuong++;
                UpdateSummary();
            }
            else
            {
                SelectedItems.Add(new OrderDetailItem
                {
                    MonID = dish.MonID,
                    MaMon = dish.MaMon,
                    TenMon = dish.TenMon,
                    DonGia = dish.DonGia,
                    SoLuong = 1
                });
            }
        }
    }

    private void IncreaseQty_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is OrderDetailItem item)
        {
            item.SoLuong++;
            UpdateSummary();
        }
    }

    private void DecreaseQty_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is OrderDetailItem item)
        {
            if (item.SoLuong > 1)
            {
                item.SoLuong--;
                UpdateSummary();
            }
            else
            {
                SelectedItems.Remove(item);
            }
        }
    }

    private void RemoveItem_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is OrderDetailItem item)
        {
            SelectedItems.Remove(item);
        }
    }

    private void UpdateSummary()
    {
        var totalQty = SelectedItems.Sum(x => x.SoLuong);
        var totalMoney = SelectedItems.Sum(x => x.ThanhTien);
        TxtTotalItems.Text = $"{totalQty} món";
        TxtTotalAmount.Text = $"{totalMoney:N0} đ";
        LstSelectedItems.Items.Refresh();
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private void Confirm_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedItems.Count == 0)
        {
            MessageBox.Show("Vui lòng chọn ít nhất 1 món ăn.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var note = TxtOrderNotes.Text?.Trim() ?? string.Empty;
        if (!string.IsNullOrEmpty(note))
        {
            foreach (var item in SelectedItems)
            {
                if (string.IsNullOrWhiteSpace(item.GhiChu))
                    item.GhiChu = note;
            }
        }

        DialogResult = true;
        Close();
    }
}
