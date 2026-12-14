using System.Windows;
using System.Windows.Controls;
using RestaurantModern.Dialogs;
using RestaurantModern.Services;
using RestaurantModern.ViewModels;

namespace RestaurantModern.Views;

public partial class TableDetailView : UserControl
{
    public TableDetailView()
    {
        InitializeComponent();
    }

    private async void OpenOrderModal_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not TableDetailViewModel vm)
            return;

        var dlg = new OrderModal(vm.Table.TenBan, vm.GetDishCatalogAsync)
        {
            Owner = Window.GetWindow(this)
        };

        bool confirmed;
        vm.DishCatalogChanged += dlg.OnDishCatalogChanged;
        try
        {
            confirmed = dlg.ShowDialog() == true;
        }
        finally
        {
            vm.DishCatalogChanged -= dlg.OnDishCatalogChanged;
        }

        if (confirmed)
            await vm.AddOrderItemsAsync(dlg.SelectedItems);
    }

    private void OpenTransferModal_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is TableDetailViewModel vm)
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
        if (DataContext is TableDetailViewModel vm)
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
