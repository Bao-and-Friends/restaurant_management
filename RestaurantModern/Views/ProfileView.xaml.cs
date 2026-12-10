using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using RestaurantModern.ViewModels;

namespace RestaurantModern.Views;

public partial class ProfileView : UserControl
{
    public ProfileView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.OldValue is ProfileViewModel oldVm)
            oldVm.PropertyChanged -= Vm_PropertyChanged;
        if (e.NewValue is ProfileViewModel newVm)
            newVm.PropertyChanged += Vm_PropertyChanged;
    }

    private void Vm_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is not ProfileViewModel vm) return;

        if (e.PropertyName == nameof(ProfileViewModel.CurrentPassword) && string.IsNullOrEmpty(vm.CurrentPassword))
            TxtCurrentPassword.Clear();
        else if (e.PropertyName == nameof(ProfileViewModel.NewPassword) && string.IsNullOrEmpty(vm.NewPassword))
            TxtNewPassword.Clear();
        else if (e.PropertyName == nameof(ProfileViewModel.ConfirmPassword) && string.IsNullOrEmpty(vm.ConfirmPassword))
            TxtConfirmPassword.Clear();
    }

    private void CurrentPassword_Changed(object sender, RoutedEventArgs e)
    {
        if (DataContext is ProfileViewModel vm && sender is PasswordBox pb && vm.CurrentPassword != pb.Password)
            vm.CurrentPassword = pb.Password;
    }

    private void NewPassword_Changed(object sender, RoutedEventArgs e)
    {
        if (DataContext is ProfileViewModel vm && sender is PasswordBox pb && vm.NewPassword != pb.Password)
            vm.NewPassword = pb.Password;
    }

    private void ConfirmPassword_Changed(object sender, RoutedEventArgs e)
    {
        if (DataContext is ProfileViewModel vm && sender is PasswordBox pb && vm.ConfirmPassword != pb.Password)
            vm.ConfirmPassword = pb.Password;
    }
}
