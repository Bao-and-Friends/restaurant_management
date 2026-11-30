using System.Windows;
using RestaurantModern.Models;
using RestaurantShared.DTOs;
using RestaurantShared.Models.SQLData;

namespace RestaurantModern.Dialogs;

public partial class DishModal : Window
{
    public MenuItemModel? ResultDish { get; private set; }
    public AddDishRequest? ResultRequest { get; private set; }

    public DishModal(IEnumerable<DishCategoryDATA>? categories = null)
    {
        InitializeComponent();
        LoadCategories(categories);
    }

    public DishModal(MenuItemModel editItem, IEnumerable<DishCategoryDATA>? categories = null) : this(categories)
    {
        TxtTitle.Text = "Chỉnh sửa món ăn";
        TxtTenMon.Text = editItem.TenMon;
        TxtMaMon.Text = editItem.MaMon;
        TxtMaMon.IsReadOnly = true;
        TxtDonViTinh.Text = editItem.DonViTinh;
        TxtDonGia.Text = editItem.DonGia.ToString("F0");
        CmbTrangThai.SelectedIndex = editItem.ConMon ? 0 : 1;

        foreach (var item in CmbDanhMuc.Items)
        {
            if (item is DishCategoryDATA cat && string.Equals(cat.TenDanhMuc, editItem.DanhMuc, StringComparison.OrdinalIgnoreCase))
            {
                CmbDanhMuc.SelectedItem = item;
                break;
            }
        }
    }

    private void LoadCategories(IEnumerable<DishCategoryDATA>? categories)
    {
        var list = categories?.ToList();
        if (list is null || list.Count == 0)
        {
            list =
            [
                new DishCategoryDATA(1, "Món Khai Vị"),
                new DishCategoryDATA(2, "Món Nướng - Chiên"),
                new DishCategoryDATA(3, "Lẩu & Nước Dùng"),
                new DishCategoryDATA(4, "Đồ Uống")
            ];
        }

        CmbDanhMuc.ItemsSource = list;
        CmbDanhMuc.SelectedIndex = 0;
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(TxtTenMon.Text))
        {
            MessageBox.Show("Vui lòng nhập tên món ăn.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!decimal.TryParse(TxtDonGia.Text.Replace(",", "").Replace(".", "").Trim(), out var donGia) || donGia <= 0)
        {
            MessageBox.Show("Đơn giá phải là số dương lớn hơn 0.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (CmbDanhMuc.SelectedItem is not DishCategoryDATA selectedCat)
        {
            MessageBox.Show("Vui lòng chọn danh mục món ăn.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var donViTinh = string.IsNullOrWhiteSpace(TxtDonViTinh.Text) ? "Phần" : TxtDonViTinh.Text.Trim();
        var conMon = CmbTrangThai.SelectedIndex == 0;
        var trangThai = conMon ? "Đang bán" : "Hết món";
        var maMon = string.IsNullOrWhiteSpace(TxtMaMon.Text) ? null : TxtMaMon.Text.Trim();
        var moTa = string.IsNullOrWhiteSpace(TxtMoTa.Text) ? null : TxtMoTa.Text.Trim();

        ResultRequest = new AddDishRequest(
            TxtTenMon.Text.Trim(),
            donGia,
            selectedCat.DanhMucID,
            donViTinh,
            moTa,
            trangThai,
            maMon);

        ResultDish = new MenuItemModel
        {
            MaMon = maMon ?? string.Empty,
            TenMon = TxtTenMon.Text.Trim(),
            DanhMuc = selectedCat.TenDanhMuc,
            DonGia = donGia,
            DonViTinh = donViTinh,
            ConMon = conMon,
            Icon = selectedCat.TenDanhMuc.Contains("Uống", StringComparison.OrdinalIgnoreCase) ? "🍺"
                 : selectedCat.TenDanhMuc.Contains("Lẩu", StringComparison.OrdinalIgnoreCase) ? "🍲"
                 : selectedCat.TenDanhMuc.Contains("Hải sản", StringComparison.OrdinalIgnoreCase) ? "🦐" : "🥩"
        };

        DialogResult = true;
        Close();
    }
}
