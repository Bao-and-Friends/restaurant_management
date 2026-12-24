using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using RestaurantModern.Services;
using RestaurantModern.ViewModels;

namespace RestaurantModern;

public partial class MainWindow : Window
{
    private readonly IApiService _api;
    private readonly MainViewModel _vm;
    private StockAlert? _pendingAlert;
    private int _countdownVersion;

    public MainWindow() : this(new ApiService()) { }

    public MainWindow(IApiService api)
    {
        InitializeComponent();
        _api = api;
        _vm = new MainViewModel(api, OnLogout);
        StockToast.DataContext = null;
        DataContext = _vm;
        _vm.StockAlerts.Changed += OnStockAlert;
        Loaded += async (_, _) => await _vm.StockAlerts.RefreshAsync();
        Activated += (_, _) => ShowPendingAlert();
        Closed += (_, _) =>
        {
            _vm.StockAlerts.Changed -= OnStockAlert;
            HideStockAlert();
            _vm.Dispose();
            if (_api.IsLoggedIn) _api.Logout();
        };
    }

    private void OnStockAlert(StockAlert? alert)
    {
        if (alert == null) { HideStockAlert(); return; }
        if (!alert.RestartCountdown && StockToast.IsVisible && _pendingAlert == null)
        {
            StockToast.DataContext = alert;
            return;
        }
        _pendingAlert = alert;
        ShowPendingAlert();
    }

    private void ShowPendingAlert()
    {
        // Khi có hộp thoại đang mở, đợi quay lại cửa sổ chính mới đếm 5 giây.
        if (!IsActive || _pendingAlert is not { } alert) return;
        _pendingAlert = null;
        StockToast.DataContext = alert;
        StockToast.Visibility = Visibility.Visible;
        StockToast.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(170)));
        var version = ++_countdownVersion;
        var timer = new DoubleAnimation(1, 0, TimeSpan.FromSeconds(5));
        timer.Completed += (_, _) =>
        {
            if (version == _countdownVersion && _pendingAlert == null)
                HideStockAlert();
        };
        StockCountdown.BeginAnimation(ScaleTransform.ScaleXProperty, timer);
    }

    private void DismissStockAlert_Click(object sender, RoutedEventArgs e) => HideStockAlert();

    private void HideStockAlert()
    {
        _countdownVersion++;
        _pendingAlert = null;
        StockToast.Visibility = Visibility.Collapsed;
        StockToast.DataContext = null;
        StockCountdown.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        _vm.StockAlerts.Dismiss();
    }

    private void OnLogout()
    {
        Dispatcher.Invoke(() =>
        {
            var authWindow = new AuthWindow(_api);
            authWindow.Show();
            Close();
        });
    }
}
