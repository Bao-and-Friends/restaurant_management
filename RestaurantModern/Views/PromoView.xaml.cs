using System.Windows;
using System.Windows.Controls;
using RestaurantModern.Dialogs;
using RestaurantModern.Models;
using RestaurantModern.ViewModels;

namespace RestaurantModern.Views;

public partial class PromoView : UserControl
{
    public PromoView()
    {
        InitializeComponent();
    }

    private async void ChangePromotion_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: PromoItemModel item } button ||
            DataContext is not PromoViewModel { CanCreate: true } vm) return;
        bool delete = button.Tag as string == "Delete";
        if (delete && MessageBox.Show(Window.GetWindow(this),
                $"Xóa mã {item.MaVoucher} · {item.TenChuongTrinh}? Thao tác này không thể hoàn tác.",
                "Xác nhận xóa mã", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No)
            != MessageBoxResult.Yes) return;
        await vm.ChangeAsync(item.Source, delete);
    }

    private async void CreatePromotion_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not PromoViewModel { CanCreate: true } vm) return;
        var item = (sender as Button)?.DataContext as PromoItemModel;
        if (item is { Source.CanModify: false }) return;
        var editor = vm.CreateEditor(item?.Source);
        var modal = new PromotionModal(editor) { Owner = Window.GetWindow(this) };
        if (modal.ShowDialog() == true) await vm.LoadPromosAsync(editor.Code);
    }
}
