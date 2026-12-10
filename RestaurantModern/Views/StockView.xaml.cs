using System.Windows;
using System.Windows.Controls;
using RestaurantModern.Dialogs;
using RestaurantModern.ViewModels;

namespace RestaurantModern.Views;

public partial class StockView : UserControl
{
    public StockView()
    {
        InitializeComponent();
    }

    private async void ImportStock_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not StockViewModel vm)
            return;

        var dlg = new StockImportModal(vm.StockItems)
        {
            Owner = Window.GetWindow(this)
        };

        if (dlg.ShowDialog() != true)
            return;

        if (dlg.ReceiptRequest != null)
        {
            var res = await vm.ImportStockAsync(dlg.ReceiptRequest);
            MessageBox.Show(
                res.Message ?? (res.IsSuccess ? "Nhập kho thành công!" : "Không thể nhập kho."),
                res.IsSuccess ? "Thông báo" : "Lỗi nhập kho",
                MessageBoxButton.OK,
                res.IsSuccess ? MessageBoxImage.Information : MessageBoxImage.Warning);
        }
        else if (dlg.NewIngredientRequest != null)
        {
            var res = await vm.AddIngredientAsync(dlg.NewIngredientRequest);
            MessageBox.Show(
                res.Message ?? (res.IsSuccess ? "Thêm nguyên liệu thành công!" : "Không thể thêm nguyên liệu."),
                res.IsSuccess ? "Thông báo" : "Lỗi thêm nguyên liệu",
                MessageBoxButton.OK,
                res.IsSuccess ? MessageBoxImage.Information : MessageBoxImage.Warning);
        }
    }
}
