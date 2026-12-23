using System.Collections.ObjectModel;
using RestaurantModern.Models;
using RestaurantModern.Services;
using RestaurantModern.ViewModels.Common;

namespace RestaurantModern.ViewModels;

public class OverviewViewModel : ViewModelBase
{
    private readonly IApiService _api;
    private readonly Action<string, object?> _navigate;

    private int _totalTables;
    private int _occupiedTables;
    private int _emptyTables;
    private int _cleaningTables;
    private int _reservedTables;
    private string _dataSourceNote = "Đang tải danh sách bàn...";
    private decimal _todayRevenue;
    private bool _isLoading;

    public int TotalTables { get => _totalTables; set => SetProperty(ref _totalTables, value); }
    public int OccupiedTables { get => _occupiedTables; set => SetProperty(ref _occupiedTables, value); }
    public int EmptyTables { get => _emptyTables; set => SetProperty(ref _emptyTables, value); }
    public int ReservedTables { get => _reservedTables; set => SetProperty(ref _reservedTables, value); }
    public string DataSourceNote { get => _dataSourceNote; private set => SetProperty(ref _dataSourceNote, value); }
    public int CleaningTables { get => _cleaningTables; set => SetProperty(ref _cleaningTables, value); }
    public decimal TodayRevenue { get => _todayRevenue; set => SetProperty(ref _todayRevenue, value); }
    public bool IsLoading { get => _isLoading; set => SetBusy(ref _isLoading, value); }

    public ObservableCollection<TableItem> ActiveTables { get; } = [];

    public AsyncRelayCommand RefreshCommand { get; }
    public bool CanViewFinance =>
        string.Equals(_api.CurrentStaff?.VaiTro?.Trim(), "Quản lý", StringComparison.OrdinalIgnoreCase)
        || string.Equals(_api.CurrentStaff?.VaiTro?.Trim(), "Thu ngân", StringComparison.OrdinalIgnoreCase);

    public string RevenueSourceNote => _api.IsServerConnected
        ? "Cập nhật trực tiếp từ hóa đơn đã thanh toán"
        : "Chế độ ngoại tuyến";

    public RelayCommand ViewAllTablesCommand { get; }
    public RelayCommand SelectTableCommand { get; }

    public RelayCommand OpenTablesCommand { get; }
    public RelayCommand OpenPaymentCommand { get; }
    public RelayCommand OpenChatCommand { get; }
    public RelayCommand OpenInvoicesCommand { get; }

    public OverviewViewModel(IApiService api, Action<string, object?> navigate)
    {
        _api = api;
        _navigate = navigate;

        RefreshCommand = new AsyncRelayCommand(async () => await LoadDataAsync(), () => !IsLoading);
        ViewAllTablesCommand = new RelayCommand(() => _navigate("tables", null));
        SelectTableCommand = new RelayCommand(p =>
        {
            if (p is TableItem item) _navigate("table-detail", item);
        });

        OpenTablesCommand = new RelayCommand(() => _navigate("tables", null));
        OpenPaymentCommand = new RelayCommand(() => _navigate("payment", null));
        OpenChatCommand = new RelayCommand(() => _navigate("chat", null));
        OpenInvoicesCommand = new RelayCommand(() => _navigate("invoices", null));

        _ = LoadDataAsync();
    }

    private bool _reloadRequested;

    public async Task LoadDataAsync()
    {
        if (IsLoading)
        {
            _reloadRequested = true;
            return;
        }
        _reloadRequested = false;
        IsLoading = true;
        try
        {
            var rawTables = (await _api.GetTablesAsync()).ToList();
            var rawBills = (await _api.GetBillsAsync()).ToList();
            OnPropertyChanged(nameof(RevenueSourceNote));

            DataSourceNote = _api.IsServerConnected
                ? "Theo dõi các bàn đang có khách hoặc cần xử lý"
                : "Dữ liệu bàn chưa đồng bộ (mất kết nối API)";

            TotalTables = rawTables.Count;
            OccupiedTables = rawTables.Count(t => string.Equals(t.TrangThai?.Trim(), "Có Khách", StringComparison.OrdinalIgnoreCase));
            EmptyTables = rawTables.Count(t => string.Equals(t.TrangThai?.Trim(), "Trống", StringComparison.OrdinalIgnoreCase));
            ReservedTables = rawTables.Count(t => string.Equals(t.TrangThai?.Trim(), "Đã Đặt", StringComparison.OrdinalIgnoreCase));
            CleaningTables = rawTables.Count(t =>
                string.Equals(t.TrangThai?.Trim(), "Chờ Dọn", StringComparison.OrdinalIgnoreCase)
                || string.Equals(t.TrangThai?.Trim(), "Chưa dọn", StringComparison.OrdinalIgnoreCase));

            var paidBillsToday = rawBills.Where(b => b.TrangThai.Equals("Đã thanh toán", StringComparison.OrdinalIgnoreCase)
                                                  && ((b.ThoiGianRa.HasValue && b.ThoiGianRa.Value.Date == DateTime.Today)
                                                      || (!b.ThoiGianRa.HasValue && b.ThoiGianVao.Date == DateTime.Today))).ToList();
            TodayRevenue = paidBillsToday.Sum(b => b.TongThanhToan);

            ActiveTables.Clear();
            var attentionTables = rawTables
                .Where(t => !string.Equals(t.TrangThai?.Trim(), "Trống", StringComparison.OrdinalIgnoreCase))
                .Take(8)
                .ToList();

            foreach (var t in attentionTables)
            {
                var pendingBill = rawBills.FirstOrDefault(b =>
                    (b.BanID == t.BanID || (!string.IsNullOrEmpty(b.MaBan) && b.MaBan == t.MaBan))
                    && string.Equals(b.TrangThai?.Trim(), "Chưa thanh toán", StringComparison.OrdinalIgnoreCase));

                ActiveTables.Add(new TableItem
                {
                    BanID = t.BanID,
                    MaBan = t.MaBan,
                    TenBan = t.TenBan,
                    SucChua = t.SucChua,
                    TrangThai = t.TrangThai,
                    ThoiGianDat = t.ThoiGianDat,
                    SoLuongKhachDat = t.SoLuongKhachDat,
                    CheckIn = t.CheckIn,
                    TongTienTamTinh = t.TongTienTamTinh > 0 ? t.TongTienTamTinh : (pendingBill?.TongThanhToan ?? 0)
                });
            }
        }
        catch (Exception ex)
        {
            DataSourceNote = GetRequestError(ex);
        }
        finally
        {
            IsLoading = false;
            if (_reloadRequested) _ = LoadDataAsync();
        }
    }
}
