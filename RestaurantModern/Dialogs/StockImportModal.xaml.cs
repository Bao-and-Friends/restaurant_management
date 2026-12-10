using System.Globalization;
using System.Windows;
using RestaurantModern.ViewModels;
using RestaurantShared.DTOs;

namespace RestaurantModern.Dialogs;

public partial class StockImportModal : Window
{
    private bool _isNewIngredientMode;

    public StockReceiptRequest? ReceiptRequest { get; private set; }
    public AddIngredientRequest? NewIngredientRequest { get; private set; }

    public StockImportModal(IEnumerable<StockItemModel> existingItems)
    {
        InitializeComponent();
        var list = existingItems.Where(x => x.NguyenLieuID > 0).ToList();
        CmbIngredient.ItemsSource = list;
        if (list.Count > 0)
            CmbIngredient.SelectedIndex = 0;
        else
            SetNewMode();
    }

    private void TabImport_Click(object sender, RoutedEventArgs e)
    {
        _isNewIngredientMode = false;
        BtnTabImport.Style = (Style)FindResource("PrimaryButton");
        BtnTabNew.Style = (Style)FindResource("SecondaryButton");
        PanelImport.Visibility = Visibility.Visible;
        PanelNew.Visibility = Visibility.Collapsed;
        BtnSave.Content = "Xác nhận nhập kho";
    }

    private void TabNew_Click(object sender, RoutedEventArgs e) => SetNewMode();

    private void SetNewMode()
    {
        _isNewIngredientMode = true;
        BtnTabImport.Style = (Style)FindResource("SecondaryButton");
        BtnTabNew.Style = (Style)FindResource("PrimaryButton");
        PanelImport.Visibility = Visibility.Collapsed;
        PanelNew.Visibility = Visibility.Visible;
        BtnSave.Content = "Lưu nguyên liệu mới";
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (!_isNewIngredientMode)
        {
            if (CmbIngredient.SelectedItem is not StockItemModel selected)
            {
                MessageBox.Show("Vui lòng chọn nguyên liệu cần nhập kho.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (!decimal.TryParse(TxtImportQty.Text.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out var qty) || qty <= 0)
            {
                MessageBox.Show("Số lượng nhập phải là số dương lớn hơn 0 (dùng dấu chấm cho số thập phân).", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            decimal.TryParse(TxtUnitPrice.Text.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out var unitPrice);
            if (unitPrice < 0) unitPrice = 0;

            ReceiptRequest = new StockReceiptRequest(
                selected.NguyenLieuID,
                qty,
                unitPrice,
                string.IsNullOrWhiteSpace(TxtImportNote.Text) ? null : TxtImportNote.Text.Trim());
        }
        else
        {
            if (string.IsNullOrWhiteSpace(TxtMaNL.Text) || string.IsNullOrWhiteSpace(TxtTenNL.Text) || string.IsNullOrWhiteSpace(TxtDonViTinh.Text))
            {
                MessageBox.Show("Vui lòng điền đủ Mã NL, Tên nguyên liệu và Đơn vị tính.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (!decimal.TryParse(TxtInitialQty.Text.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out var initQty) || initQty < 0)
            {
                MessageBox.Show("Số lượng tồn ban đầu không hợp lệ.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (!decimal.TryParse(TxtMinQty.Text.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out var minQty) || minQty < 0)
            {
                MessageBox.Show("Định mức tối thiểu không hợp lệ.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            NewIngredientRequest = new AddIngredientRequest(
                TxtMaNL.Text.Trim().ToUpperInvariant(),
                TxtTenNL.Text.Trim(),
                TxtDonViTinh.Text.Trim(),
                initQty,
                minQty);
        }

        DialogResult = true;
        Close();
    }
}
