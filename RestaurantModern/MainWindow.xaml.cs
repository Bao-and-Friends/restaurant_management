using System.Windows;
using System.Windows.Controls;
using RestaurantModern.Dialogs;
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
        Loaded += async (_, _) => await Task.WhenAll(_vm.StockAlerts.RefreshAsync(), _vm.Inbox.RefreshAsync());
        Activated += (_, _) => ShowPendingAlert();
        Closing += async (_, e) =>
        {
            if (!_api.IsLoggedIn || _vm.CurrentViewModel is not TableDetailViewModel { HasPendingQuantities: true }) return;
            e.Cancel = true;
            if (await _vm.SavePendingOrderAsync()) await Dispatcher.InvokeAsync(Close);
        };
        Closed += (_, _) =>
        {
            _vm.StockAlerts.Changed -= OnStockAlert;
            HideStockAlert();
            _vm.Dispose();
            if (_api.IsLoggedIn) _api.Logout();
            _api.FlushPendingLogout();
        };
    }

    private async void Inbox_Opened(object sender, EventArgs e)
    {
        _vm.Inbox.SetOpen(true);
        await _vm.Inbox.RefreshAsync();
    }

    private void Inbox_Closed(object sender, EventArgs e) => _vm.Inbox.SetOpen(false);

    private void OrderCountdown_Loaded(object sender, RoutedEventArgs e)
    {
        if (sender is not Border { DataContext: OrderNoticeItem item } bar) return;
        bar.Loaded -= OrderCountdown_Loaded;
        var scale = new ScaleTransform();
        bar.RenderTransform = scale;
        var timer = new DoubleAnimation(1, 0, TimeSpan.FromSeconds(5));
        timer.Completed += (_, _) => _vm.Inbox.Dismiss(item);
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, timer);
    }

    private void DismissOrder_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: OrderNoticeItem item }) _vm.Inbox.Dismiss(item);
    }

    private async void OrderDetails_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: OrderNoticeItem item }) return;
        Bell.IsChecked = false;
        if (item.IsTakeaway)
        {
            if (!await _vm.SavePendingOrderAsync()) return;
            _vm.Navigate("tables", "takeaway");
            if (_vm.CurrentViewModel is not TableManagementViewModel tables) return;
            var board = tables.Takeaways;
            await board.EnsureLoadedAsync();
            if (!IsLoaded || _vm.CurrentViewModel != tables) return;
            var ticket = board.Active.Concat(board.History).FirstOrDefault(t => t.Order.HoaDonID == item.Notice.HoaDonID);
            if (ticket != null)
            {
                TakeawayDetailsModal.ShowDetails(this, board, ticket);
                return;
            }
        }
        ShowOrderHistory(item.Notice.HoaDonID, this, item.Notice.LichSuID);
    }

    internal void ShowOrderHistory(int billId, Window owner, int? focusId = null)
    {
        if (billId < 1) return;
        new OrderHistoryModal(_api, _vm.Inbox, billId, focusId) { Owner = owner }.ShowDialog();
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
