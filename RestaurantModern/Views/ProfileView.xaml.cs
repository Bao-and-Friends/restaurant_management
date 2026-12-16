using System.Windows.Controls;
using RestaurantModern.ViewModels.Common;

namespace RestaurantModern.Views;

public partial class ProfileView : UserControl
{
    public ProfileView()
    {
        InitializeComponent();
        ChangePasswordButton.CommandParameter =
            new PasswordChangeInputs(TxtNewPassword, TxtConfirmPassword, TxtCurrentPassword);
    }
}
