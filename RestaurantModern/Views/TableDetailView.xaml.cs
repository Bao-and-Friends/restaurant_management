using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using RestaurantModern.Models;
using RestaurantModern.Dialogs;
using RestaurantModern.ViewModels;

namespace RestaurantModern.Views;

public partial class TableDetailView : UserControl
{
    public TableDetailView()
    {
        InitializeComponent();
    }

    private void Quantity_MouseDown(object sender, MouseButtonEventArgs e)
    {
        var box = (TextBox)sender;
        if (box.IsKeyboardFocused || !box.Focus()) return;
        box.SelectAll();
        e.Handled = true;
    }

    private async void Quantity_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Enter or Key.Escape)) return;
        e.Handled = true;
        var box = (TextBox)sender;
        if (e.Key == Key.Enter)
            await CommitQuantityAsync(box);
        else
            box.GetBindingExpression(TextBox.TextProperty)?.UpdateTarget();
        if (box.IsKeyboardFocused) box.SelectAll();
    }

    private async void Quantity_LostFocus(object sender, KeyboardFocusChangedEventArgs e)
        => await CommitQuantityAsync((TextBox)sender);

    private async Task CommitQuantityAsync(TextBox box)
    {
        if (!box.IsLoaded || !box.IsVisible || box.DataContext is not OrderDetailItem item ||
            DataContext is not TableDetailViewModel { IsLoading: false } vm) return;

        // Giữ nguyên số lượng đã chốt cho tới khi API trả lại hóa đơn.
        await vm.CommitQuantityAsync(item, box.Text);
        if (ReferenceEquals(box.DataContext, item))
            box.GetBindingExpression(TextBox.TextProperty)?.UpdateTarget();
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
