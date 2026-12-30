using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using RestaurantModern.Services;
using RestaurantModern.ViewModels;
using RestaurantModern.ViewModels.Common;

namespace RestaurantModern;

public partial class AuthWindow : Window
{
    private readonly IApiService _api;
    private readonly AuthViewModel _vm;

    public AuthWindow() : this(new ApiService()) { }

    public AuthWindow(IApiService api)
    {
        InitializeComponent();
        Width = Math.Min(Width, SystemParameters.WorkArea.Width);
        Height = Math.Min(Height, SystemParameters.WorkArea.Height);
        _api = api;
        _vm = new AuthViewModel(_api, OnLoginSuccessAsync);
        DataContext = _vm;
        ResetPasswordButton.CommandParameter = new PasswordChangeInputs(TxtNewPassword, TxtConfirmPassword);

        _vm.PropertyChanged += (s, e) =>
        {
            if (e.PropertyName == nameof(AuthViewModel.CurrentStep))
            {
                UpdateStepVisibility(_vm.CurrentStep);
            }
        };

        LoginUsername.TextChanged += ClearInputError;
        ForgotUsername.TextChanged += ClearInputError;
        TxtPassword.AddHandler(PasswordBox.PasswordChangedEvent, new RoutedEventHandler(ClearInputError));
        Loaded += (_, _) => LoginUsername.Focus();
        Closed += (_, _) =>
        {
            _vm.StopOtpTimer();
            _api.FlushPendingLogout();
        };
    }

    private void AuthLayout_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        // Khi cửa sổ rộng, dành phần chiều ngang dư cho form để hình luôn giữ đúng tỉ lệ.
        if (e.HeightChanged)
            SceneColumn.MaxWidth = e.NewSize.Height * Scene.Width / Scene.Height;
    }

    private void ClearInputError(object sender, RoutedEventArgs e)
    {
        if (!_vm.IsLoading && _vm.CurrentStep is "Login" or "Forgot")
            _vm.ErrorMessage = string.Empty;
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (e.Key != Key.Escape || _vm.IsLoading) return;
        if (_vm.CurrentStep == "Forgot") GoLogin_Click(this, e);
        else if (_vm.CurrentStep == "Login") TxtPassword.HidePassword();
        else return;
        e.Handled = true;
    }

    private void UpdateStepVisibility(string step)
    {
        LoginPanel.Visibility = step == "Login" ? Visibility.Visible : Visibility.Collapsed;
        ForgotPanel.Visibility = step == "Forgot" ? Visibility.Visible : Visibility.Collapsed;
        OtpPanel.Visibility = step == "Otp" ? Visibility.Visible : Visibility.Collapsed;
        ResetPanel.Visibility = step == "Reset" ? Visibility.Visible : Visibility.Collapsed;
        SuccessPanel.Visibility = step == "Success" ? Visibility.Visible : Visibility.Collapsed;
    }

    private async Task OnLoginSuccessAsync()
    {
        // Dành thời gian đọc thông báo mà vẫn cho phép đóng cửa sổ.
        if (IsVisible) await Task.Delay(TimeSpan.FromMilliseconds(1800));
        if (!IsVisible)
        {
            _api.Logout();
            return;
        }
        if (!_api.IsLoggedIn || _api.IsSessionExpired)
        {
            _api.Logout();
            _vm.ErrorMessage = "Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.";
            return;
        }

        var mainWindow = new MainWindow(_api);
        mainWindow.Show();
        Close();
    }

    private void GoForgot_Click(object sender, RoutedEventArgs e)
    {
        if (_vm.IsLoading) return;

        _vm.CurrentStep = "Forgot";
        _vm.ErrorMessage = string.Empty;
        ForgotUsername.Focus();
    }

    private void GoLogin_Click(object sender, RoutedEventArgs e)
    {
        if (_vm.IsLoading) return;

        _vm.CurrentStep = "Login";
        _vm.ErrorMessage = string.Empty;
        LoginUsername.Focus();
    }

}
