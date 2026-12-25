using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using RestaurantModern.Services;
using RestaurantModern.ViewModels;
using RestaurantModern.ViewModels.Common;
using RestaurantShared.DTOs;

namespace RestaurantModern.Dialogs;

public partial class OrderHistoryModal : Window
{
    private readonly IApiService _api;
    private readonly OrderInboxViewModel _inbox;
    private readonly int _billId;
    private int? _focusId;
    private readonly ObservableCollection<OrderHistoryItem> _rows = [];
    private readonly HashSet<int> _known = [];
    private bool _loading, _pending, _opened;

    public OrderHistoryModal(IApiService api, OrderInboxViewModel inbox, int billId, int? focusId)
    {
        InitializeComponent();
        _api = api;
        _inbox = inbox;
        _billId = billId;
        _focusId = focusId;
        Timeline.ItemsSource = _rows;
        Loaded += async (_, _) =>
        {
            _api.BillOrderUpdated += BillChanged;
            _api.RealtimeConnectionChanged += ConnectionChanged;
            await ReloadAsync();
        };
        Closed += (_, _) =>
        {
            _api.BillOrderUpdated -= BillChanged;
            _api.RealtimeConnectionChanged -= ConnectionChanged;
        };
    }

    private void BillChanged(BillOrderUpdatedNotification update) => ConnectionChanged(update.HoaDonID == _billId);

    private void ConnectionChanged(bool refresh)
    {
        if (refresh) Dispatcher.InvokeAsync(async () => { if (IsVisible) await ReloadAsync(); });
    }

    private async Task ReloadAsync()
    {
        if (_loading) { _pending = true; return; }
        _loading = true;
        try
        {
            do
            {
                _pending = false;
                var entries = await _api.GetOrderHistoryAsync(_billId);
                if (!IsVisible) return;
                foreach (var entry in entries.Reverse())
                    if (_known.Add(entry.LichSuID)) _rows.Insert(0, new(entry));
                Status.Text = _rows.Count == 0 ? "Chưa có lịch sử gọi món cho hóa đơn này." : "";
                if (_rows.Count > 0)
                    BillLabel.Text = $"{_rows[0].Entry.MaHoaDon}  ·  {_rows.Count} lượt thay đổi";

                // Chỉ đánh dấu khi đã tải được nội dung. Tự làm mới không đọc hộ lượt mới.
                if (!_opened)
                {
                    _opened = true;
                    if (_rows.FirstOrDefault(r => r.IsOrder) is { } latest)
                        await _inbox.MarkReadAsync(latest.Entry.LichSuID);
                }
            } while (_pending);
        }
        catch (Exception ex) { Status.Text = ViewModelBase.GetRequestError(ex); }
        finally { _loading = false; }
    }

    private void Entry_Loaded(object sender, RoutedEventArgs e)
    {
        if (sender is not Expander { DataContext: OrderHistoryItem item } row || item.Entry.LichSuID != _focusId) return;
        _focusId = null;
        row.IsExpanded = true;
        Dispatcher.InvokeAsync(() => row.BringIntoView(), System.Windows.Threading.DispatcherPriority.Loaded);
    }

    private async void Entry_Expanded(object sender, RoutedEventArgs e)
    {
        if (_opened && sender is Expander { DataContext: OrderHistoryItem { IsOrder: true } item } &&
            _inbox.UnreadNoticeId(_billId) == item.Entry.LichSuID)
            await _inbox.MarkReadAsync(item.Entry.LichSuID);
    }
}
