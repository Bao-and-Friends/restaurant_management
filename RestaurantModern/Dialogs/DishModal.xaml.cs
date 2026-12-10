using System.Windows;
using RestaurantModern.Models;
using RestaurantShared.DTOs;
using RestaurantShared.Models.SQLData;

namespace RestaurantModern.Dialogs;

public partial class DishModal : Window
{
    private string? _editCode;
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
        _editCode = editItem.MaMon;
        TxtMoTa.Text = editItem.MoTa;
        ImgPreview.Source = editItem.PreviewImage;
        CmbTrangThai.SelectedIndex = editItem.ConMon ? 0 : 1;
        TxtTenMon.Text = editItem.TenMon;
        TxtMaMon.Text = editItem.MaMon;
        TxtMaMon.IsReadOnly = true;
        TxtDonViTinh.Text = editItem.DonViTinh;
        TxtDonGia.Text = editItem.DonGia.ToString("F0");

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

    private void ChooseImage_Click(object sender, RoutedEventArgs e)
    {
        var picker = new Microsoft.Win32.OpenFileDialog { Filter = "Ảnh|*.png;*.jpg;*.jpeg;*.bmp" };
        if (picker.ShowDialog(this) != true) return;
        try
        {
            var image = new System.Windows.Media.Imaging.BitmapImage();
            image.BeginInit();
            image.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
            image.DecodePixelWidth = 360;
            image.UriSource = new Uri(picker.FileName, UriKind.Absolute);
            image.EndInit();
            image.Freeze();
            ImgPreview.Source = image;
        }
        catch (Exception) { MessageBox.Show(this, "Không đọc được ảnh đã chọn.", "Thông báo"); }
    }

    private void ClearImage_Click(object sender, RoutedEventArgs e) => ImgPreview.Source = null;

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(TxtTenMon.Text))
        {
            MessageBox.Show(this, "Vui lòng nhập tên món ăn.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!decimal.TryParse(TxtDonGia.Text.Trim(), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var donGia) || donGia <= 0)
        {
            MessageBox.Show(this, "Nhập đơn giá nguyên dương (VD: 150000, không dấu phân cách).", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (string.IsNullOrWhiteSpace(TxtDonViTinh.Text))
        {
            MessageBox.Show(this, "Vui lòng nhập đơn vị tính.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (CmbDanhMuc.SelectedItem is not DishCategoryDATA selectedCat)
        {
            MessageBox.Show(this, "Vui lòng chọn danh mục món ăn.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var donViTinh = TxtDonViTinh.Text.Trim();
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
            MaMon = maMon ?? _editCode ?? string.Empty,
            MoTa = TxtMoTa.Text.Trim(),
            PreviewImage = ImgPreview.Source,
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
