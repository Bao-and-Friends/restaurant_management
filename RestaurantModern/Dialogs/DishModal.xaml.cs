using System.Windows;
using System.Windows.Controls;
using RestaurantModern.Models;

namespace RestaurantModern.Dialogs;

public partial class DishModal : Window
{
    private string? _editCode;
    public MenuItemModel? ResultDish { get; private set; }

    public DishModal()
    {
        InitializeComponent();
    }

    public DishModal(MenuItemModel editItem) : this()
    {
        TxtTitle.Text = "Chỉnh sửa món ăn";
        _editCode = editItem.MaMon;
        TxtMoTa.Text = editItem.MoTa;
        ImgPreview.Source = editItem.PreviewImage;
        CmbTrangThai.SelectedIndex = editItem.ConMon ? 0 : 1;
        TxtTenMon.Text = editItem.TenMon;
        TxtDonViTinh.Text = editItem.DonViTinh;
        TxtDonGia.Text = editItem.DonGia.ToString("F0");
        foreach (ComboBoxItem item in CmbDanhMuc.Items)
        {
            if (item.Content.ToString() == editItem.DanhMuc)
            {
                CmbDanhMuc.SelectedItem = item;
                break;
            }
        }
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
            MessageBox.Show("Vui lòng nhập tên món ăn.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!decimal.TryParse(TxtDonGia.Text.Trim(), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var donGia) || donGia <= 0)
        {
            MessageBox.Show(this, "Nhập đơn giá nguyên dương (VD: 150000, không dấu phân cách).", "Thông báo");
            return;
        }
        if (string.IsNullOrWhiteSpace(TxtDonViTinh.Text))
        {
            MessageBox.Show(this, "Vui lòng nhập đơn vị tính.", "Thông báo");
            return;
        }

        var danhMuc = (CmbDanhMuc.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "Món chính";
        var conMon = CmbTrangThai.SelectedIndex == 0;

        ResultDish = new MenuItemModel
        {
            MaMon = _editCode ?? $"DEMO-{Guid.NewGuid():N}"[..13],
            MoTa = TxtMoTa.Text.Trim(),
            PreviewImage = ImgPreview.Source,
            TenMon = TxtTenMon.Text.Trim(),
            DanhMuc = danhMuc,
            DonGia = donGia,
            DonViTinh = string.IsNullOrWhiteSpace(TxtDonViTinh.Text) ? "Phần" : TxtDonViTinh.Text.Trim(),
            ConMon = conMon,
            Icon = danhMuc.Contains("Đồ uống") ? "🍺" : danhMuc.Contains("Lẩu") ? "🍲" : danhMuc.Contains("Hải sản") ? "🦐" : "🥩"
        };

        DialogResult = true;
        Close();
    }
}
