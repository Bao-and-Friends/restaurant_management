using RestaurantModern.Services;
using RestaurantModern.ViewModels.Common;
using RestaurantShared.DTOs;

namespace RestaurantModern.ViewModels;

public sealed class TakeawayViewModel(IApiService api, Action<string, object?> navigate) : ViewModelBase
{
    private bool _selected, _busy, _reload, _failed;
    private Task? _loading;
    private string? _message, _success;
    public OrderInboxViewModel? Inbox { get; set; }
    public string? Success { get => _success; set => SetProperty(ref _success, value); }
    public void MarkRead(int id)
    {
        if (Inbox?.UnreadNoticeId(id) is int noticeId) _ = Inbox.MarkReadAsync(noticeId);
    }

    private decimal _vatRate;
    private TakeawayTicket? _current;
    private bool CanCharge => api.CurrentStaff?.VaiTro?.Trim() is "Quản lý" or "Thu ngân";

    public IReadOnlyList<TakeawayTicket> Active { get; private set; } = [];
    public IReadOnlyList<TakeawayTicket> History { get; private set; } = [];
    public TakeawayTicket? Current { get => _current; set => SetProperty(ref _current, value); }
    public bool IsDineIn { get => !IsSelected; set => IsSelected = !value; }
    public bool IsSelected
    {
        get => _selected;
        set
        {
            if (!SetProperty(ref _selected, value)) return;
            OnPropertyChanged(nameof(IsDineIn));
            if (value && _loading is not { IsCompleted: false }) _ = LoadAsync();
        }
    }
    public bool IsBusy { get => _busy; private set { if (SetBusy(ref _busy, value)) OnPropertyChanged(nameof(CanAct)); } }
    public string? Message { get => _message; private set => SetProperty(ref _message, value); }
    public decimal VatRate { get => _vatRate; private set => SetProperty(ref _vatRate, value); }
    public bool IsReady { get; private set; }
    public bool IsEmpty => IsReady && Active.Count == 0;
    public bool CanRetry { get => _failed; private set => SetProperty(ref _failed, value); }
    public Task EnsureLoadedAsync() => _loading is { IsCompleted: false } ? _loading : LoadAsync();
    public bool CanAct => IsReady && !IsBusy;
    public DateTime Day { get; private set; }
    public static DateTime Today => DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).Date;

    public Task LoadAsync()
    {
        if (_loading is { IsCompleted: false })
        {
            _reload = true;
            return _loading;
        }
        return _loading = RefreshAsync();
    }

    private async Task RefreshAsync()
    {
        do
        {
            _reload = false;
            CanRetry = false;
            if (!IsReady) Message = "Đang tải đơn mang về…";
            try
            {
                var day = Today;
                var board = await api.GetTakeawaysAsync();
                var tickets = board.Orders.Select(order => new TakeawayTicket(order, CanCharge)).ToList();
                Active = tickets.Where(t => t.IsActive).OrderBy(t => t.Order.TaoLuc).ToList();
                History = tickets.Where(t => !t.IsActive).OrderByDescending(t => t.Order.KetThucLuc).ToList();
                if (Current?.Order.HoaDonID is int id)
                    Current = tickets.FirstOrDefault(t => t.Order.HoaDonID == id);
                VatRate = board.VatRate;
                Day = day;
                IsReady = true;
                Message = null;
            }
            catch (Exception ex)
            {
                IsReady = false;
                CanRetry = true;
                Message = GetRequestError(ex);
            }
            foreach (var property in new[] { nameof(Active), nameof(History), nameof(IsReady), nameof(IsEmpty), nameof(CanAct) })
                OnPropertyChanged(property);
        } while (_reload);
    }

    public event Action? CatalogChanged;
    public void RefreshCatalog() => CatalogChanged?.Invoke();
    public Task<DishCatalogResult> GetDishesAsync() => api.GetDishesAsync();

    public async Task<BillWithDetailsResponse> CreateAsync(CreateTakeawayRequest request)
    {
        Success = null;
        var response = await api.CreateTakeawayAsync(request);
        if (response.IsSuccess) Success = $"Đã tạo đơn mang về {response.Bill?.MaHoaDon}.";
        await LoadAsync();
        return response;
    }

    public void Pay(TakeawayTicket ticket)
    {
        if (CanCharge && ticket.CanPay && IsReady && !IsBusy)
        {
            MarkRead(ticket.Order.HoaDonID);
            navigate("payment", ticket.Order.HoaDonID);
        }
    }

    public async Task<string?> ChangeAsync(TakeawayTicket ticket, string action)
    {
        if (IsBusy || !IsReady) return "Vui lòng kiểm tra lại danh sách đơn.";
        IsBusy = true;
        try
        {
            Success = null;
            var response = await api.ChangeTakeawayAsync(ticket.Order.HoaDonID, action);
            if (response.IsSuccess)
            {
                MarkRead(ticket.Order.HoaDonID);
                Success = action switch
                {
                    "ready" => $"Đơn {ticket.Order.MaHoaDon} đã sẵn sàng nhận.",
                    "deliver" => $"Đã giao đơn {ticket.Order.MaHoaDon}.",
                    _ => $"Đã hủy đơn {ticket.Order.MaHoaDon} và hoàn kho."
                };
            }
            await LoadAsync();
            return response.IsSuccess ? null : response.Message ?? "Chưa cập nhật được đơn.";
        }
        catch (Exception ex) { return GetRequestError(ex); }
        finally { IsBusy = false; }
    }
}

public sealed class TakeawayTicket(TakeawayDto order, bool canCharge) : ViewModelBase
{
    public TakeawayDto Order => order;
    public bool IsActive => order.KetThucLuc == null;
    public bool IsPaid => order.TrangThai == "Đã thanh toán";
    public bool CanPay => IsActive && !IsPaid && canCharge;
    public bool CanCancel => IsActive && !IsPaid;
    public bool CanPrepare => order.TrangThaiGiao == TakeawayDto.Preparing;
    public bool ShowReady => CanPrepare && !CanPay;
    public bool CanDeliver => IsPaid && order.TrangThaiGiao == TakeawayDto.Ready;
    public string Name => string.IsNullOrWhiteSpace(order.TenKhach) ? "Khách lẻ" : order.TenKhach;
    public string Payment => IsPaid ? "Đã thanh toán" : IsActive ? "Chưa thu tiền" : "Đã hủy";
    public string HistoryAmount => IsPaid ? $"{order.TongThanhToan:N0} đ" : "—";
    public string EndTime => order.KetThucLuc is { } time ? Time(time) : "";
    public string Summary => string.Join("\n", order.Items.Take(2).Select(i => $"{i.SoLuong} × {i.TenMon}"))
        + (order.Items.Count > 2 ? $"\n+ {order.Items.Count - 2} món khác" : "");
    public string VatLabel => order.VatRate is decimal rate ? $"VAT ({rate * 100:0.##}%)" : "VAT";
    public string TotalLabel => IsPaid ? "Đã thu" : IsActive ? "Phải thu" : "Giá trị đơn đã hủy";
    private int Minutes => Math.Max(0, (int)(DateTimeOffset.UtcNow - order.TaoLuc).TotalMinutes);
    public bool IsLate => IsActive && Minutes >= 20;
    private static string Time(DateTimeOffset t) => t.ToOffset(TimeSpan.FromHours(7)).ToString("HH:mm");
    public string TimeLabel => order.KetThucLuc is { } end
        ? $"Nhận lúc {Time(order.TaoLuc)} · {order.TrangThaiGiao} lúc {Time(end)}"
        : $"{Time(order.TaoLuc)} · Chờ {Minutes} phút";
    public void Tick()
    {
        OnPropertyChanged(nameof(TimeLabel));
        OnPropertyChanged(nameof(IsLate));
    }
}
