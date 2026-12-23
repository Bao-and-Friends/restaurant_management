using System.Windows;
using System.Windows.Controls;
using RestaurantModern.Dialogs;
using RestaurantModern.ViewModels;

namespace RestaurantModern.Views;

public partial class PromoView : UserControl
{
    public PromoView()
    {
        InitializeComponent();
    }

    private async void CreatePromotion_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not PromoViewModel { CanCreate: true } vm) return;
        var editor = vm.CreateEditor();
        var modal = new PromotionModal(editor) { Owner = Window.GetWindow(this) };
        if (modal.ShowDialog() == true) await vm.LoadPromosAsync(editor.Code);
    }
}
