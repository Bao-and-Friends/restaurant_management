using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using RestaurantModern.ViewModels.Common;

namespace RestaurantModern.Styles;

public partial class PasswordField : UserControl, IPasswordInput
{
    public PasswordField()
    {
        InitializeComponent();
        MaskedInput.PasswordChanged += (_, _) => UpdateHint();
        IsVisibleChanged += (_, _) => { if (!IsVisible) Clear(); };
        IsEnabledChanged += (_, _) => { if (!IsEnabled) HidePassword(); };
        DataContextChanged += (_, _) => Clear();
        Unloaded += (_, _) => Clear();
    }

    public string ReadPassword() => MaskedInput.Password;

    // Các màn hình không tùy chỉnh tiếp tục dùng kiểu mặc định của PasswordField.
    public Thickness InputPadding
    {
        get => MaskedInput.Padding;
        set => MaskedInput.Padding = VisibleInput.Padding = Hint.Margin = value;
    }

    public Style RevealButtonStyle
    {
        get => RevealButton.Style;
        set => RevealButton.Style = value;
    }

    public string Placeholder
    {
        get => Hint.Text;
        set
        {
            Hint.Text = value;
            UpdateHint();
        }
    }

    private void UpdateHint()
    {
        if (string.IsNullOrEmpty(Hint.Text))
        {
            Hint.Visibility = Visibility.Collapsed;
            return;
        }
        using var password = MaskedInput.SecurePassword;
        Hint.Visibility = password.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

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

    public void HidePassword()
    {
        RevealButton.IsChecked = false;
        VisibleInput.Visibility = Visibility.Collapsed;
        VisibleInput.Clear();
        MaskedInput.Visibility = Visibility.Visible;
    }
}
