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
}
