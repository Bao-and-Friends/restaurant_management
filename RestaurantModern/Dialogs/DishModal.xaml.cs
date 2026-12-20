using System.Windows;
using RestaurantModern.Models;
using RestaurantShared.DTOs;
using RestaurantShared.Models.SQLData;

namespace RestaurantModern.Dialogs;

public partial class DishModal : Window
{
    public AddDishRequest? ResultRequest { get; private set; }

    public DishModal(IReadOnlyList<DishCategoryDATA> categories)
    {
        InitializeComponent();
        CmbDanhMuc.ItemsSource = categories;
        if (categories.Count > 0) CmbDanhMuc.SelectedIndex = 0;
    }

    public DishModal(MenuItemModel editItem, IReadOnlyList<DishCategoryDATA> categories) : this(categories)
    {
        TxtTitle.Text = "Chỉnh sửa món ăn";
        TxtMoTa.Text = editItem.MoTa;
        ImgPreview.Source = editItem.PreviewImage;
        CmbTrangThai.SelectedIndex = editItem.ConMon ? 0 : editItem.HetMon ? 1 : 2;
        TxtTenMon.Text = editItem.TenMon;
        TxtMaMon.Text = editItem.MaMon;
        TxtMaMon.IsReadOnly = true;
        TxtDonViTinh.Text = editItem.DonViTinh;
        TxtDonGia.Text = editItem.DonGia.ToString("F0");

        CmbDanhMuc.SelectedValue = editItem.DanhMucID;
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

        if (CmbDanhMuc.SelectedItem is not DishCategoryDATA { DanhMucID: > 0 } selectedCat)
        {
            MessageBox.Show(this, "Vui lòng chọn danh mục món ăn.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var donViTinh = TxtDonViTinh.Text.Trim();
        var trangThai = CmbTrangThai.SelectedIndex switch
        {
            0 => "Đang bán",
            1 => "Hết món",
            _ => "Ngừng bán"
        };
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

        DialogResult = true;
        Close();
    }
}
