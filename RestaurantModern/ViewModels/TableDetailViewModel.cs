using System.Collections.ObjectModel;
using System.Windows;
using RestaurantModern.Models;
using RestaurantModern.Services;
using RestaurantModern.ViewModels.Common;
using RestaurantShared.DTOs;
using RestaurantShared.Models.SQLData;

namespace RestaurantModern.ViewModels;

public class TableDetailViewModel : ViewModelBase
{
    private readonly IApiService _api;
    private readonly Action<string, object?> _navigate;

    private TableItem _table;
    private BillDATA? _currentBill;
    private decimal _subTotal;
    private decimal _vat;
    private decimal _discount;
    private decimal _grandTotal;
    private bool _isLoading;
    private string _statusMessage = "Đang tải phiên phục vụ của bàn...";
    private bool _isError;

    public TableItem Table
    {
        get => _table;
        set
        {
            if (SetProperty(ref _table, value))
                NotifyStateProperties();
        }
    }

    public BillDATA? CurrentBill
    {
        get => _currentBill;
        private set
        {
            if (SetProperty(ref _currentBill, value))
            {
                OnPropertyChanged(nameof(VatLabel));
                NotifyStateProperties();
            }
        }
    }

    public ObservableCollection<OrderDetailItem> OrderItems { get; } = [];

    public decimal SubTotal { get => _subTotal; set => SetProperty(ref _subTotal, value); }
    public string VatLabel => CurrentBill?.VatRate is > 0m ? $"VAT ({CurrentBill.VatRate * 100m:0.##}%): " : "VAT: ";
    public decimal Vat { get => _vat; set => SetProperty(ref _vat, value); }
    public decimal Discount { get => _discount; set => SetProperty(ref _discount, value); }
    public decimal GrandTotal { get => _grandTotal; set => SetProperty(ref _grandTotal, value); }

    private bool _reloadRequested;
    private readonly Dictionary<OrderDetailItem, int> _originalQuantities = [];
    private CancellationTokenSource? _quantityDelay;
    public bool HasPendingQuantities => _originalQuantities.Count != 0;

    public bool IsLoading
    {
        get => _isLoading;
        set
        {
            if (!SetBusy(ref _isLoading, value)) return;
            OnPropertyChanged(nameof(CanEditTable));
            if (!value && _reloadRequested) _ = LoadSessionAsync();
        }
    }

    public bool CanEditTable => !IsLoading;

    public string StatusMessage
    {
        get => _statusMessage;
        set => SetProperty(ref _statusMessage, value);
    }

    public bool IsError
    {
        get => _isError;
        set => SetProperty(ref _isError, value);
    }

    private string NormalizedStatus => Table.TrangThai?.Trim() ?? string.Empty;

    public bool CanOpenTable =>
        NormalizedStatus.Equals("Trống", StringComparison.OrdinalIgnoreCase)
        || NormalizedStatus.Equals("Đã Đặt", StringComparison.OrdinalIgnoreCase);

    public bool IsOccupied =>
        NormalizedStatus.Equals("Có Khách", StringComparison.OrdinalIgnoreCase);

    public bool CanFinishCleaning =>
        NormalizedStatus.Equals("Chờ Dọn", StringComparison.OrdinalIgnoreCase)
        || NormalizedStatus.Equals("Chưa dọn", StringComparison.OrdinalIgnoreCase);

    public bool ShowOrderButton => IsOccupied || CanOpenTable;
    public bool CanCancelSession => IsOccupied && OrderItems.Count == 0;
    public bool CanRequestPayment => IsOccupied && OrderItems.Count > 0;

    public string ActiveBillInfo => CurrentBill is not null
        ? $"Hóa đơn: {CurrentBill.MaHoaDon} • Giờ vào: {CurrentBill.ThoiGianVao:HH:mm dd/MM}"
        : (Table.CheckIn.HasValue ? $"Giờ vào: {Table.CheckIn.Value:HH:mm}" : "Chưa mở hóa đơn");

    public RelayCommand BackCommand { get; }
    public AsyncRelayCommand OpenTableCommand { get; }
    public AsyncRelayCommand CancelSessionCommand { get; }
    public AsyncRelayCommand FinishCleaningCommand { get; }
    public RelayCommand PayCommand { get; }
    public RelayCommand IncreaseDishCommand { get; }
    public RelayCommand DecreaseDishCommand { get; }
    public AsyncRelayCommand RemoveDishCommand { get; }

    public TableDetailViewModel(TableItem table, IApiService api, Action<string, object?> navigate)
    {
        _api = api;
        _navigate = navigate;
        _table = table;

        BackCommand = new RelayCommand(() => _navigate("tables", null));
        OpenTableCommand = new AsyncRelayCommand(async () => await OpenTableAsync(), () => !IsLoading);
        CancelSessionCommand = new AsyncRelayCommand(async () => await CancelSessionAsync(), () => !IsLoading);
        FinishCleaningCommand = new AsyncRelayCommand(async () => await FinishCleaningAsync(), () => !IsLoading);
        PayCommand = new RelayCommand(_ =>
        {
            if (!CanRequestPayment) return;
            _navigate("payment", Table);
        }, _ => !IsLoading);

        IncreaseDishCommand = new RelayCommand(p =>
        {
            if (p is OrderDetailItem { CanIncreaseQuantity: true, SoLuong: < int.MaxValue } item)
                QueueQuantity(item, item.SoLuong + 1);
        }, _ => !IsLoading);

        DecreaseDishCommand = new RelayCommand(p =>
        {
            if (p is OrderDetailItem { SoLuong: > 0 } item)
                QueueQuantity(item, item.SoLuong - 1);
        }, _ => !IsLoading);

        RemoveDishCommand = new AsyncRelayCommand(async p =>
        {
            if (p is not OrderDetailItem item || !OrderItems.Contains(item)) return;
            if (HasPendingQuantities)
            {
                QueueQuantity(item, 0);
                await FlushQuantitiesAsync();
            }
            else await RemoveOrderItemAsync(item);
        }, _ => !IsLoading);

        OrderItems.CollectionChanged += (_, _) => NotifyStateProperties();

        _ = LoadSessionAsync();
    }

    public event Action? DishCatalogChanged
    {
        add => _api.DishCatalogChanged += value;
        remove => _api.DishCatalogChanged -= value;
    }

    public Task<DishCatalogResult> GetDishCatalogAsync() => _api.GetDishesAsync();

    public async Task LoadSessionAsync()
    {
        if (IsLoading || HasPendingQuantities)
        {
            _reloadRequested = true;
            return;
        }
        _reloadRequested = false;
        IsLoading = true;
        IsError = false;

        try
        {
            var latestTables = await _api.GetTablesAsync();
            var matched = latestTables.FirstOrDefault(t => t.BanID == Table.BanID);
            if (matched != null)
            {
                ReplaceTableSnapshot(
                    matched.TrangThai,
                    matched.CheckIn,
                    matched.TongTienTamTinh,
                    matched.ThoiGianDat,
                    matched.SoLuongKhachDat);
            }

            if (IsOccupied && Table.BanID > 0)
            {
                var billRes = await _api.GetActiveBillByTableAsync(Table.BanID);
                if (billRes.IsSuccess && billRes.Bill != null)
                {
                    ApplyBillResponse(billRes);
                    StatusMessage = $"Đang phục vụ • {billRes.Bill.MaHoaDon} ({OrderItems.Count} dòng món).";
                }
                else
                {
                    OrderItems.Clear();
                    CurrentBill = null;
                    RecalculateLocalTotals();
                    StatusMessage = billRes.Message ?? "Không thể tải hóa đơn đang mở của bàn.";
                    IsError = true;
                }
            }
            else
            {
                CurrentBill = null;
                OrderItems.Clear();
                RecalculateLocalTotals();
                StatusMessage = NormalizedStatus switch
                {
                    "Đã Đặt" when Table.ReservationSummary is { } info => $"Bàn đã đặt · {info}. Mở bàn khi khách đến.",
                    "Đã Đặt" => "Bàn đã đặt. Mở bàn khi khách đến.",
                    _ when CanFinishCleaning => "Bàn vừa thanh toán xong và đang chờ dọn vệ sinh.",
                    _ => "Bàn sẵn sàng — nhấn 'Mở bàn phục vụ' hoặc '+ Thêm món ngay' để bắt đầu."
                };
            }
        }
        catch (Exception ex)
        {
            IsError = true;
            StatusMessage = GetRequestError(ex);
        }
        finally
        {
            IsLoading = false;
        }
    }

    public async Task<bool> OpenTableAsync()
    {
        if (IsLoading) return false;

        if (Table.BanID <= 0)
        {
            IsError = true;
            StatusMessage = "Bàn hiện chưa có mã định danh trên máy chủ.";
            return false;
        }

        IsLoading = true;
        IsError = false;
        try
        {
            var res = await _api.OpenTableAsync(Table.BanID);
            if (res.IsSuccess && res.Bill != null)
            {
                // Phản hồi mở bàn đã chứa hóa đơn mới. Không tải lại xen giữa mở bàn và thêm món.
                _reloadRequested = false;
                ReplaceTableSnapshot("Có Khách", res.Bill.ThoiGianVao, res.Bill.TongThanhToan);
                ApplyBillResponse(res);
                StatusMessage = $"Đã mở bàn {Table.TenBan} • Hóa đơn {res.Bill.MaHoaDon}.";
                return true;
            }

            IsError = true;
            StatusMessage = res.Message ?? "Không thể mở bàn.";
            MessageBox.Show(StatusMessage, "Không thể mở bàn", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }
        catch (Exception ex)
        {
            IsError = true;
            StatusMessage = GetRequestError(ex);
            return false;
        }
        finally
        {
            IsLoading = false;
        }
    }

    public async Task CancelSessionAsync()
    {
        if (IsLoading) return;

        if (Table.BanID <= 0) return;

        var confirm = MessageBox.Show(
            $"Xác nhận hủy phiên phục vụ tại {Table.TenBan} và trả bàn về trạng thái Trống?",
            "Hủy phiên bàn",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (confirm != MessageBoxResult.Yes)
            return;

        IsLoading = true;
        IsError = false;
        try
        {
            var res = await _api.CancelOpenTableAsync(Table.BanID, "Hủy phiên bàn tại quầy");
            if (res.IsSuccess)
            {
                CurrentBill = null;
                OrderItems.Clear();
                RecalculateLocalTotals();
                ReplaceTableSnapshot("Trống", null, 0);
                StatusMessage = $"Đã hủy phiên bàn {Table.TenBan} và chuyển trạng thái về Trống.";
            }
            else
            {
                IsError = true;
                StatusMessage = res.Message ?? "Không thể hủy phiên bàn.";
                MessageBox.Show(StatusMessage, "Không thể hủy phiên", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
        catch (Exception ex)
        {
            IsError = true;
            StatusMessage = GetRequestError(ex);
        }
        finally
        {
            IsLoading = false;
        }
    }

    public async Task FinishCleaningAsync()
    {
        if (IsLoading) return;

        if (Table.BanID <= 0) return;

        IsLoading = true;
        IsError = false;
        try
        {
            var res = await _api.FinishCleaningTableAsync(Table.BanID);
            if (res.IsSuccess)
            {
                CurrentBill = null;
                OrderItems.Clear();
                RecalculateLocalTotals();
                ReplaceTableSnapshot("Trống", null, 0);
                StatusMessage = $"{Table.TenBan} đã dọn xong và sẵn sàng đón khách.";
            }
            else
            {
                IsError = true;
                StatusMessage = res.Message ?? "Không thể cập nhật trạng thái dọn bàn.";
                MessageBox.Show(StatusMessage, "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
        catch (Exception ex)
        {
            IsError = true;
            StatusMessage = GetRequestError(ex);
        }
        finally
        {
            IsLoading = false;
        }
    }

    public async Task<bool> AddOrderItemsAsync(IEnumerable<OrderDetailItem> items)
    {
        if (IsLoading || !await FlushQuantitiesAsync()) return false;

        var itemList = items.ToList();
        if (itemList.Count == 0) return false;

        if (itemList.Any(item => item.MonID <= 0 || item.SoLuong <= 0))
        {
            IsError = true;
            StatusMessage = "Danh sách có món chưa đồng bộ từ máy chủ hoặc có số lượng không hợp lệ.";
            return false;
        }

        var validRequests = itemList
            .Select(i => new OrderItemRequest(
                i.MonID,
                i.SoLuong,
                string.IsNullOrWhiteSpace(i.GhiChu) ? null : i.GhiChu.Trim()))
            .ToList();

        if (CurrentBill == null && CanOpenTable)
        {
            var opened = await OpenTableAsync();
            if (!opened) return false;
        }

        if (CurrentBill == null)
        {
            var msg = CanFinishCleaning
                ? "Bàn đang Chờ Dọn, vui lòng xác nhận dọn xong trước khi gọi món."
                : "Chưa có hóa đơn đang mở cho bàn này.";
            IsError = true;
            StatusMessage = msg;
            MessageBox.Show(msg, "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }

        IsLoading = true;
        IsError = false;
        try
        {
            var res = await _api.AddOrderItemsAsync(CurrentBill.HoaDonID, validRequests);
            if (res.IsSuccess && res.Bill != null)
            {
                ApplyBillResponse(res);
                StatusMessage = $"Đã thêm {itemList.Sum(x => x.SoLuong)} phần món vào {res.Bill.MaHoaDon}.";
                return true;
            }
            else
            {
                IsError = true;
                StatusMessage = res.Message ?? "Gọi món thất bại.";
                MessageBox.Show(StatusMessage, "Lỗi gọi món", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
        catch (Exception ex)
        {
            IsError = true;
            StatusMessage = GetRequestError(ex);
        }
        finally
        {
            IsLoading = false;
        }
        return false;
    }

    private void QueueQuantity(OrderDetailItem item, int quantity)
    {
        if (IsLoading || CurrentBill == null || item.ChiTietID <= 0 || !OrderItems.Contains(item) ||
            quantity < 0 || quantity == item.SoLuong) return;

        CancelQuantityDelay();
        _originalQuantities.TryAdd(item, item.SoLuong);
        item.SoLuong = quantity;
        if (quantity == _originalQuantities[item]) _originalQuantities.Remove(item);

        IsError = false;
        if (!HasPendingQuantities)
        {
            // Bấm + rồi − về đúng số lượng cũ không tạo request hay lịch sử.
            RestoreBillTotals();
            StatusMessage = "Số lượng không thay đổi.";
            if (_reloadRequested) _ = LoadSessionAsync();
            return;
        }

        SubTotal = OrderItems.Sum(x => x.ThanhTien);
        var quote = VatQuote.Calculate(SubTotal + CurrentBill.PhuThu, Discount, CurrentBill.VatRate ?? 0);
        Vat = quote.Tax;
        GrandTotal = quote.Total;
        StatusMessage = "Số lượng tạm tính. Tự lưu sau 3 giây kể từ lần chỉnh cuối.";
        _ = SaveAfterDelayAsync();
    }

    private async Task SaveAfterDelayAsync()
    {
        using var delay = new CancellationTokenSource();
        _quantityDelay = delay;
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(3), delay.Token);
            if (delay.IsCancellationRequested) return;
            _quantityDelay = null;
            await FlushQuantitiesAsync();
        }
        catch (OperationCanceledException) when (delay.IsCancellationRequested) { }
        finally
        {
            if (ReferenceEquals(_quantityDelay, delay)) _quantityDelay = null;
        }
    }

    public void CancelQuantityDelay()
    {
        var delay = _quantityDelay;
        _quantityDelay = null;
        delay?.Cancel();
    }

    public async Task<bool> FlushQuantitiesAsync()
    {
        if (!HasPendingQuantities) return true;
        if (IsLoading || CurrentBill == null) return false;
        CancelQuantityDelay();
        IsLoading = true;
        IsError = false;
        StatusMessage = "Đang lưu số lượng…";
        string error;
        try
        {
            var changes = _originalQuantities.Select(pair =>
                new OrderQuantityChange(pair.Key.ChiTietID, pair.Value, pair.Key.SoLuong)).ToList();
            var result = await _api.UpdateOrderQuantitiesAsync(CurrentBill.HoaDonID, changes);
            if (result.IsSuccess && result.Bill != null)
            {
                _originalQuantities.Clear();
                ApplyBillResponse(result);
                StatusMessage = $"Đã lưu số lượng cho {changes.Count} dòng món.";
                return true;
            }
            error = result.Message ?? "Không thể lưu số lượng món.";
        }
        catch (Exception ex) { error = GetRequestError(ex); }
        finally
        {
            if (HasPendingQuantities)
            {
                foreach (var (item, original) in _originalQuantities) item.SoLuong = original;
                _originalQuantities.Clear();
                RestoreBillTotals();
                _reloadRequested = false;
            }
            IsLoading = false;
        }

        // Chỉ đọc lại số lượng thật, không gửi lại lệnh ghi nếu chưa biết kết quả.
        await LoadSessionAsync();
        IsError = true;
        StatusMessage = error;
        return false;
    }

    public async Task CommitQuantityAsync(OrderDetailItem item, string text)
    {
        if (IsLoading || !OrderItems.Contains(item)) return;
        var error = MenuCatalog.ValidateQuantityInput(text, out var quantity);
        if (error != null)
        {
            IsError = true;
            StatusMessage = $"{item.TenMon}: {error}";
            return;
        }
        if (quantity == item.SoLuong) return;
        if (!HasPendingQuantities)
        {
            await UpdateItemQuantityAsync(item, quantity);
            return;
        }
        if (quantity > item.SoLuong && !item.CanIncreaseQuantity)
        {
            IsError = true;
            StatusMessage = $"'{item.TenMon}' không còn phục vụ. Chỉ có thể giảm số lượng hoặc bỏ món.";
            return;
        }
        QueueQuantity(item, quantity);
        await FlushQuantitiesAsync();
    }

    private async Task UpdateItemQuantityAsync(OrderDetailItem item, int newQty)
    {
        if (IsLoading || item.ChiTietID <= 0 || !OrderItems.Contains(item) ||
            newQty < 0 || newQty == item.SoLuong) return;

        if (newQty > item.SoLuong && !item.CanIncreaseQuantity)
        {
            IsError = true;
            StatusMessage = $"'{item.TenMon}' không còn phục vụ. Chỉ có thể giảm số lượng hoặc bỏ món.";
            return;
        }

        IsLoading = true;
        IsError = false;
        try
        {
            var lyDo = newQty <= 0 ? "Xóa món trên chi tiết bàn" : (newQty < item.SoLuong ? "Giảm số lượng trên chi tiết bàn" : null);
            var res = await _api.UpdateOrderItemAsync(
                item.ChiTietID,
                new UpdateOrderItemRequest(newQty, LyDo: lyDo));

            if (res.IsSuccess && res.Bill != null)
            {
                ApplyBillResponse(res);
                StatusMessage = newQty <= 0
                    ? $"Đã xóa '{item.TenMon}' khỏi hóa đơn."
                    : $"Đã cập nhật '{item.TenMon}' thành {newQty} phần.";
            }
            else
            {
                IsError = true;
                StatusMessage = res.Message ?? "Không thể cập nhật số lượng món.";
                MessageBox.Show(StatusMessage, "Lỗi cập nhật món", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
        catch (Exception ex)
        {
            IsError = true;
            StatusMessage = GetRequestError(ex);
        }
        finally
        {
            IsLoading = false;
        }
    }

    private async Task RemoveOrderItemAsync(OrderDetailItem item)
    {
        if (IsLoading) return;

        if (item.ChiTietID <= 0) return;

        IsLoading = true;
        IsError = false;
        try
        {
            var res = await _api.RemoveOrderItemAsync(item.ChiTietID, "Xóa món khỏi phiên bàn");
            if (res.IsSuccess && res.Bill != null)
            {
                ApplyBillResponse(res);
                StatusMessage = $"Đã xóa '{item.TenMon}' khỏi hóa đơn.";
            }
            else
            {
                IsError = true;
                StatusMessage = res.Message ?? "Không thể xóa món.";
                MessageBox.Show(StatusMessage, "Lỗi xóa món", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
        catch (Exception ex)
        {
            IsError = true;
            StatusMessage = GetRequestError(ex);
        }
        finally
        {
            IsLoading = false;
        }
    }

    private void ApplyBillResponse(BillWithDetailsResponse res)
    {
        CurrentBill = res.Bill;
        OrderItems.Clear();

        if (res.Items != null)
        {
            foreach (var d in res.Items)
            {
                OrderItems.Add(new OrderDetailItem
                {
                    ChiTietID = d.ChiTietID,
                    MonID = d.MonID,
                    MaMon = d.MaMon,
                    TenMon = d.TenMon,
                    SoLuong = d.SoLuong,
                    DonGia = d.DonGia,
                    GhiChu = d.GhiChu ?? string.Empty,
                    CanIncreaseQuantity = DishDATA.IsAvailableForOrdering(d.TrangThaiMon),
                    TrangThai = "Đang phục vụ"
                });
            }
        }

        RestoreBillTotals();
        NotifyStateProperties();
    }

    private void RestoreBillTotals()
    {
        if (CurrentBill == null) { RecalculateLocalTotals(); return; }
        SubTotal = CurrentBill.TongTienHang;
        Vat = CurrentBill.ThueVAT;
        Discount = CurrentBill.GiamGia;
        GrandTotal = CurrentBill.TongThanhToan;
        Table.TongTienTamTinh = GrandTotal;
    }

    private void RecalculateLocalTotals()
    {
        SubTotal = OrderItems.Sum(x => x.ThanhTien);
        Vat = 0;
        Discount = 0;
        GrandTotal = SubTotal;
        Table.TongTienTamTinh = GrandTotal;
        NotifyStateProperties();
    }

    private void ReplaceTableSnapshot(string trangThai, DateTime? checkIn, decimal tongTienTamTinh,
        DateTime? thoiGianDat = null, int? soLuongKhachDat = null)
    {
        Table = new TableItem
        {
            BanID = _table.BanID,
            MaBan = _table.MaBan,
            TenBan = _table.TenBan,
            SucChua = _table.SucChua,
            TrangThai = trangThai,
            ThoiGianDat = thoiGianDat,
            SoLuongKhachDat = soLuongKhachDat,
            KhuVuc = _table.KhuVuc,
            CheckIn = checkIn,
            TongTienTamTinh = tongTienTamTinh
        };
    }

    private void NotifyStateProperties()
    {
        OnPropertyChanged(nameof(CanOpenTable));
        OnPropertyChanged(nameof(IsOccupied));
        OnPropertyChanged(nameof(CanFinishCleaning));
        OnPropertyChanged(nameof(ShowOrderButton));
        OnPropertyChanged(nameof(CanCancelSession));
        OnPropertyChanged(nameof(CanRequestPayment));
        OnPropertyChanged(nameof(ActiveBillInfo));
    }
}
