using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using RestaurantModern.ViewModels.Common;

namespace RestaurantModern.Controls;

public partial class PasswordField : UserControl, IPasswordInput
{
    public PasswordField()
    {
        InitializeComponent();
        IsVisibleChanged += (_, _) => { if (!IsVisible) Clear(); };
        IsEnabledChanged += (_, _) => { if (!IsEnabled) HidePassword(); };
        DataContextChanged += (_, _) => Clear();
        Unloaded += (_, _) => Clear();
    }

    public string ReadPassword() => MaskedInput.Password;

    public void Clear()
    {
        HidePassword();
        MaskedInput.Clear();
    }

    private void RevealButton_Click(object sender, RoutedEventArgs e)
    {
        if (RevealButton.IsChecked == true)
        {
            VisibleInput.Text = MaskedInput.Password;
            MaskedInput.Visibility = Visibility.Collapsed;
            VisibleInput.Visibility = Visibility.Visible;
            VisibleInput.Focus();
            VisibleInput.CaretIndex = VisibleInput.Text.Length;
        }
        else
        {
            HidePassword();
            MaskedInput.Focus();
            if (EditingCommands.MoveToDocumentEnd.CanExecute(null, MaskedInput))
                EditingCommands.MoveToDocumentEnd.Execute(null, MaskedInput);
        }
    }

    private void VisibleInput_TextChanged(object sender, TextChangedEventArgs e)
    {
        // Đồng bộ cả khi nhấn Enter ngay sau khi nhập, bỏ qua lúc xóa ô hiển thị.
        if (VisibleInput.Visibility == Visibility.Visible)
            MaskedInput.Password = VisibleInput.Text;
    }

    private void HidePassword()
    {
        RevealButton.IsChecked = false;
        VisibleInput.Visibility = Visibility.Collapsed;
        VisibleInput.Clear();
        MaskedInput.Visibility = Visibility.Visible;
    }
}
