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

    private void ImportStock_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not StockViewModel vm || vm.IsLoading)
            return;

        var dlg = new StockImportModal(vm.StockItems, vm.ImportStockAsync, vm.AddIngredientAsync)
        {
            Owner = Window.GetWindow(this)
        };

        dlg.ShowDialog();
    }
}
