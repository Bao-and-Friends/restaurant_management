using System.Windows;
using System.Windows.Controls;
using RestaurantModern.Dialogs;
using RestaurantModern.ViewModels;

namespace RestaurantModern.Views;

public partial class TableDetailView : UserControl
{
    public TableDetailView()
    {
        InitializeComponent();
    }

    private void OrderHistory_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is TableDetailViewModel { CurrentBill: { } bill } && Window.GetWindow(this) is MainWindow main)
            main.ShowOrderHistory(bill.HoaDonID, main);
    }

    private void OpenOrderModal_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not TableDetailViewModel vm || vm.IsLoading)
            return;

        var dlg = new OrderModal(vm.Table.TenBan, vm.GetDishCatalogAsync, vm.AddOrderItemsAsync)
        {
            Owner = Window.GetWindow(this)
        };

        vm.DishCatalogChanged += dlg.OnDishCatalogChanged;
        try
        {
            dlg.ShowDialog();
        }
        finally
        {
            vm.DishCatalogChanged -= dlg.OnDishCatalogChanged;
        }
    }

    private void OpenTransferModal_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is TableDetailViewModel { IsLoading: false } vm)
        {
            var dlg = new TableActionModal(vm.Table.TenBan, vm.Table.SucChua, startInMergeMode: false)
            {
                Owner = Window.GetWindow(this)
            };

            if (dlg.ShowDialog() == true)
            {
                // Action logged
            }
        }
    }

    private void OpenMergeModal_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is TableDetailViewModel { IsLoading: false } vm)
        {
            var dlg = new TableActionModal(vm.Table.TenBan, vm.Table.SucChua, startInMergeMode: true)
            {
                Owner = Window.GetWindow(this)
            };

            if (dlg.ShowDialog() == true)
            {
                // Action logged
            }
        }
    }
}
