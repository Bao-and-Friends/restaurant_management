using System.Windows;
using System.Windows.Controls;
using RestaurantModern.Dialogs;
using RestaurantModern.ViewModels;

namespace RestaurantModern.Views;

public partial class TableManagementView : UserControl
{
    public TableManagementView()
    {
        InitializeComponent();
    }

    private async void AddTable_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is TableManagementViewModel vm)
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
}
