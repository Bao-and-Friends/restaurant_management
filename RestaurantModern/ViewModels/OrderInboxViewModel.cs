using System.Collections.ObjectModel;
using RestaurantModern.Services;
using RestaurantModern.ViewModels.Common;
using RestaurantShared.DTOs;

namespace RestaurantModern.ViewModels;

public sealed class OrderNoticeItem(OrderNotice notice) : ViewModelBase
{
    public OrderNotice Notice { get; } = notice;
    public string Title => $"New Order · {Notice.TenBan}";
    public string Message => $"Bạn có đơn gọi món mới từ {Notice.TenBan}.";
    public string Caption => $"{Notice.ThoiGian:HH:mm:ss · dd/MM/yyyy}  ·  {(Unread ? "Chưa đọc" : "Đã đọc")}";
    private bool _unread = !notice.IsRead, _top;
    public bool Unread
    {
        get => _unread;
        internal set
        {
            if (SetProperty(ref _unread, value)) OnPropertyChanged(nameof(Caption));
        }
    }
    public bool Top { get => _top; internal set => SetProperty(ref _top, value); }
}

public sealed class OrderInboxViewModel(IApiService api) : ViewModelBase
{
    private readonly Dictionary<int, OrderNoticeItem> _index = [];
    private readonly HashSet<int> _read = [], _saving = [], _shown = [];
    private bool _loading, _pending;
    private int _count;
    private string _status = "";
    public string Status { get => _status; private set => SetProperty(ref _status, value); }
    public ObservableCollection<OrderNoticeItem> Items { get; } = [];
    public ObservableCollection<OrderNoticeItem> Toasts { get; } = [];
    public int UnreadCount
    {
        get => _count;
        private set
        {
            if (SetProperty(ref _count, value)) OnPropertyChanged(nameof(HasUnread));
        }
    }
    public bool HasUnread => UnreadCount > 0;
    private bool IsCashier => api.CurrentStaff?.VaiTro?.Trim() == "Thu ngân";

    public async Task RefreshAsync()
    {
        if (!IsCashier) return;
        if (_loading) { _pending = true; return; }
        _loading = true;
        try
        {
            do
            {
                _pending = false;
                var rows = await api.GetNotificationsAsync();
                // Không ghi đè thông báo hoặc trạng thái đọc nhận qua SignalR trong lúc tải.
                foreach (var row in rows) Merge(row);
                Status = Items.Count == 0 ? "Chưa có thông báo." : "";
            } while (_pending);
        }
        catch (Exception ex) { Status = GetRequestError(ex); }
        finally { _loading = false; }
    }

    private OrderNoticeItem Merge(OrderNotice notice)
    {
        int id = notice.LichSuID;
        if (notice.IsRead) ReceiveRead(id);
        if (_index.TryGetValue(id, out var existing)) return existing;
        var item = new OrderNoticeItem(notice) { Unread = !_read.Contains(id) };
        _index.Add(id, item);
        int index = Items.Count;
        while (index > 0 && Items[index - 1].Notice.LichSuID < id) index--;
        Items.Insert(index, item);
        if (item.Unread) UnreadCount++;
        return item;
    }

    public void Receive(OrderNotice notice)
    {
        if (!IsCashier) return;
        var item = Merge(notice);
        Status = "";
        if (!item.Unread || !_shown.Add(notice.LichSuID)) return;
        if (Toasts.Count == 4) Toasts.RemoveAt(3);
        if (Toasts.Count > 0) Toasts[0].Top = false;
        item.Top = true;
        Toasts.Insert(0, item);
    }

    public void Dismiss(OrderNoticeItem item)
    {
        if (Toasts.Remove(item) && Toasts.Count > 0) Toasts[0].Top = true;
    }

    public void ReceiveRead(int id)
    {
        _read.Add(id);
        if (!_index.TryGetValue(id, out var item) || !item.Unread) return;
        item.Unread = false;
        UnreadCount--;
        Dismiss(item);
    }

    public async Task MarkReadAsync(int id)
    {
        if (!IsCashier || _read.Contains(id) || !_saving.Add(id)) return;
        try
        {
            var result = await api.MarkOrderReadAsync(id);
            if (result.IsSuccess) ReceiveRead(id);
            else Status = result.Message ?? "Chưa lưu được trạng thái đọc.";
        }
        catch (Exception ex) { Status = GetRequestError(ex); }
        finally { _saving.Remove(id); }
    }
}
