using System.Windows;
using System.Windows.Controls;
using RestaurantModern.Dialogs;
using RestaurantModern.ViewModels;

namespace RestaurantModern.Views;

public partial class PaymentView : UserControl
{
    public PaymentView()
    {
        InitializeComponent();
    }

    private void OpenVatSettings_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not PaymentViewModel { IsManager: true, CanEditPayment: true } vm) return;
        new VatSettingsModal(vm.VatEditor) { Owner = Window.GetWindow(this) }.ShowDialog();
    }
}