using System.Windows;
using System.Windows.Controls;
using RestaurantModern.Dialogs;
using RestaurantModern.Models;
using RestaurantModern.ViewModels;

namespace RestaurantModern.Views;

public partial class MenuView : UserControl
{
    public MenuView()
    {
        InitializeComponent();
    }

    private async void AddDish_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is MenuViewModel vm)
        {
            var dlg = new DishModal(vm.Categories)
            {
                Owner = Window.GetWindow(this)
            };

            if (dlg.ShowDialog() == true && dlg.ResultRequest != null)
            {
                var res = await vm.AddDishAsync(dlg.ResultRequest);
                if (res.IsSuccess)
                {
                    MessageBox.Show(res.Message ?? "Tạo món thành công!", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                else
                {
                    MessageBox.Show(res.Message ?? "Lỗi khi thêm món.", "Lỗi", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }
    }

    private void EditDish_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is MenuItemModel item && DataContext is MenuViewModel vm)
        {
            var dlg = new DishModal(item, vm.Categories)
            {
                Owner = Window.GetWindow(this)
            };

            if (dlg.ShowDialog() == true && dlg.ResultDish != null)
            {
                item.TenMon = dlg.ResultDish.TenMon;
                item.DanhMuc = dlg.ResultDish.DanhMuc;
                item.DonGia = dlg.ResultDish.DonGia;
                item.DonViTinh = dlg.ResultDish.DonViTinh;
                item.ConMon = dlg.ResultDish.ConMon;
                item.Icon = dlg.ResultDish.Icon;
                item.MoTa = dlg.ResultDish.MoTa;
                item.PreviewImage = dlg.ResultDish.PreviewImage;
                vm.RefreshDishes();
            }
        }
    }
}
