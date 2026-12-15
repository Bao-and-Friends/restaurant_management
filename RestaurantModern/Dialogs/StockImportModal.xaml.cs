using System.Globalization;
using System.Windows;
using RestaurantModern.Styles;
using RestaurantModern.ViewModels;
using RestaurantModern.ViewModels.Common;
using RestaurantShared.DTOs;

namespace RestaurantModern.Dialogs;

public partial class StockImportModal : Window
{
    private bool _isNewIngredientMode;
    private bool _allowClose;
    private readonly Func<StockReceiptRequest, Task<StockActionResponse>> _import;
    private readonly Func<AddIngredientRequest, Task<StockActionResponse>> _addIngredient;

    public AsyncRelayCommand SaveCommand { get; }

    public StockImportModal(IEnumerable<StockItemModel> existingItems,
                            Func<StockReceiptRequest, Task<StockActionResponse>> import,
                            Func<AddIngredientRequest, Task<StockActionResponse>> addIngredient)
    {
        _import = import;
        _addIngredient = addIngredient;
        InitializeComponent();
        SaveCommand = new AsyncRelayCommand(SaveAsync);
        DataContext = this;
        ButtonProgress.SetBusyText(BtnSave, "Đang nhập kho…");
        SaveCommand.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName != nameof(AsyncRelayCommand.IsExecuting)) return;
            BtnTabImport.IsEnabled = BtnTabNew.IsEnabled = PanelImport.IsEnabled = PanelNew.IsEnabled = !SaveCommand.IsExecuting;
        };
        Closing += (_, args) => args.Cancel = SaveCommand.IsExecuting && !_allowClose;
        var list = existingItems.Where(x => x.NguyenLieuID > 0).ToList();
        CmbIngredient.ItemsSource = list;
        if (list.Count > 0)
            CmbIngredient.SelectedIndex = 0;
        else
            SetNewMode();
    }

    private void TabImport_Click(object sender, RoutedEventArgs e)
    {
        if (SaveCommand.IsExecuting) return;
        _isNewIngredientMode = false;
        BtnTabImport.Style = (Style)FindResource("PrimaryButton");
        BtnTabNew.Style = (Style)FindResource("SecondaryButton");
        PanelImport.Visibility = Visibility.Visible;
        PanelNew.Visibility = Visibility.Collapsed;
        BtnSave.Content = "Xác nhận nhập kho";
        ButtonProgress.SetBusyText(BtnSave, "Đang nhập kho…");
    }

    private void TabNew_Click(object sender, RoutedEventArgs e)
    {
        if (!SaveCommand.IsExecuting) SetNewMode();
    }

    private void SetNewMode()
    {
        _isNewIngredientMode = true;
        BtnTabImport.Style = (Style)FindResource("SecondaryButton");
        BtnTabNew.Style = (Style)FindResource("PrimaryButton");
        PanelImport.Visibility = Visibility.Collapsed;
        PanelNew.Visibility = Visibility.Visible;
        BtnSave.Content = "Lưu nguyên liệu mới";
        ButtonProgress.SetBusyText(BtnSave, "Đang lưu…");
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        if (SaveCommand.IsExecuting) return;
        DialogResult = false;
        Close();
    }

    private async Task SaveAsync()
    {
        StockActionResponse result;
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

            var request = new StockReceiptRequest(
                selected.NguyenLieuID,
                qty,
                unitPrice,
                string.IsNullOrWhiteSpace(TxtImportNote.Text) ? null : TxtImportNote.Text.Trim());
            result = await _import(request);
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

            var request = new AddIngredientRequest(
                TxtMaNL.Text.Trim().ToUpperInvariant(),
                TxtTenNL.Text.Trim(),
                TxtDonViTinh.Text.Trim(),
                initQty,
                minQty);
            result = await _addIngredient(request);
        }

        var success = _isNewIngredientMode ? "Thêm nguyên liệu thành công!" : "Nhập kho thành công!";
        var failure = _isNewIngredientMode ? "Không thể thêm nguyên liệu." : "Không thể nhập kho.";
        MessageBox.Show(this, result.Message ?? (result.IsSuccess ? success : failure),
            result.IsSuccess ? "Thông báo" : "Lỗi lưu kho", MessageBoxButton.OK,
            result.IsSuccess ? MessageBoxImage.Information : MessageBoxImage.Warning);
        _allowClose = true;
        DialogResult = true;
    }
}
