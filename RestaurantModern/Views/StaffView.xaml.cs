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

    private void EditModal_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.NewValue is not true) return;
        Dispatcher.InvokeAsync(() =>
        {
            if (!EditFullName.IsVisible) return;
            EditFields.ScrollToTop();
            EditFullName.Focus();
        });
    }

    private void BirthDate_Invalid(object sender, DatePickerDateValidationErrorEventArgs e)
    {
        e.ThrowException = false;
        if (DataContext is StaffViewModel vm) vm.ReportInvalidBirthDate();
    }

    private void BirthDate_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (DataContext is StaffViewModel vm) vm.BirthDateChanged();
    }
}
