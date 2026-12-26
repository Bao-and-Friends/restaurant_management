using System.Windows;
using System.Windows.Controls;
using RestaurantModern.Dialogs;
using RestaurantModern.Models;
using RestaurantModern.ViewModels;

namespace RestaurantModern.Views;

public partial class TableManagementView : UserControl
{
    public TableManagementView()
    {
        InitializeComponent();
    }

    private void CreateTakeaway_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not TableManagementViewModel { Takeaways: { IsReady: true, IsBusy: false } board }) return;
        var dialog = new OrderModal(board) { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() == true) board.IsSelected = true;
    }

    private void ReserveTable_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: TableItem { CanReserve: true } table } &&
            DataContext is TableManagementViewModel { IsLoading: false } vm)
        {
            var dialog = new ReserveTableModal(table, request => vm.ReserveTableAsync(table.BanID, request))
            {
                Owner = Window.GetWindow(this)
            };
            dialog.ShowDialog();
        }
    }

    private async void AddTable_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is TableManagementViewModel { IsLoading: false } vm)
        {
            var dlg = new AddTableModal
            {
                Owner = Window.GetWindow(this)
            };

            if (dlg.ShowDialog() == true && dlg.ResultTable != null)
            {
                var res = await vm.AddTableAsync(dlg.ResultTable);
                if (res.IsSuccess)
                {
                    MessageBox.Show(res.Message ?? "Tạo bàn thành công!", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                else
                {
                    MessageBox.Show(res.Message ?? "Lỗi khi tạo bàn.", "Lỗi", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }
    }

    private async void EditTable_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is RestaurantModern.Models.TableItem table && DataContext is TableManagementViewModel { IsLoading: false } vm)
        {
            var dlg = new AddTableModal(table)
            {
                Owner = Window.GetWindow(this)
            };

            if (dlg.ShowDialog() == true && dlg.ResultTable != null)
            {
                var res = await vm.UpdateTableAsync(table.BanID, dlg.ResultTable);
                if (res.IsSuccess)
                {
                    MessageBox.Show(res.Message ?? "Cập nhật bàn thành công!", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                else
                {
                    MessageBox.Show(res.Message ?? "Lỗi khi cập nhật bàn.", "Lỗi", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }
    }
}
