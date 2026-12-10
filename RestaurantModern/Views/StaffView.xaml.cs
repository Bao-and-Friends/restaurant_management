using System.Windows;
using System.Windows.Controls;
using RestaurantModern.ViewModels;

namespace RestaurantModern.Views;

public partial class StaffView : UserControl
{
    public StaffView()
    {
        InitializeComponent();
    }

    private void StaffView_Loaded(object sender, RoutedEventArgs e)
    {
        if (DataContext is StaffViewModel viewModel)
            viewModel.LoadStaffCommand.Execute(null);
    }

    private void StaffPassword_PasswordChanged(object sender, RoutedEventArgs e)
    {
        if (sender is PasswordBox passwordBox && DataContext is StaffViewModel viewModel)
            viewModel.NewPassword = passwordBox.Password;
    }

    private void StaffPassword_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (sender is PasswordBox { IsVisible: false } passwordBox)
            passwordBox.Clear();
    }
}
