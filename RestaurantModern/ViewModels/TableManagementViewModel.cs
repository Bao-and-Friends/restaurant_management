using System.Collections.ObjectModel;
using RestaurantModern.Models;
using RestaurantModern.Services;
using RestaurantModern.ViewModels.Common;
using RestaurantShared.DTOs;
using RestaurantShared.Models.SQLData;

namespace RestaurantModern.ViewModels;

public class TableManagementViewModel : ViewModelBase
{
    public TakeawayViewModel Takeaways { get; }
    private readonly IApiService _api;
    private readonly Action<string, object?> _navigate;
    private readonly List<TableItem> _allTables = [];

    private string _selectedFilter = "Tất cả";
    private string _selectedArea = "Tất cả";
    private string _searchText = string.Empty;
    private bool _isLoading;
    private bool _reloadRequested;
    private string _dataSourceNote = "Đang tải danh sách bàn...";

    public ObservableCollection<TableItem> FilteredTables { get; } = [];
    public bool IsManager => string.Equals(_api.CurrentStaff?.VaiTro?.Trim(), "Quản lý", StringComparison.OrdinalIgnoreCase);

    public int TotalTables => _allTables.Count;
    public int EmptyTables => CountStatus("Trống");
    public int OccupiedTables => CountStatus("Có Khách");
    public int ReservedTables => CountStatus("Đã Đặt");
    public int CleaningTables => _allTables.Count(t =>
        string.Equals(t.TrangThai?.Trim(), "Chờ Dọn", StringComparison.OrdinalIgnoreCase)
        || string.Equals(t.TrangThai?.Trim(), "Chưa dọn", StringComparison.OrdinalIgnoreCase));

    public string DataSourceNote
    {
        get => _dataSourceNote;
        private set => SetProperty(ref _dataSourceNote, value);
    }

    private int CountStatus(string status) => _allTables.Count(t =>
        string.Equals(t.TrangThai?.Trim(), status, StringComparison.OrdinalIgnoreCase));

    private void NotifyMetricsChanged()
    {
        OnPropertyChanged(nameof(TotalTables));
        OnPropertyChanged(nameof(EmptyTables));
        OnPropertyChanged(nameof(OccupiedTables));
        OnPropertyChanged(nameof(ReservedTables));
        OnPropertyChanged(nameof(CleaningTables));
    }

    public string SelectedFilter
    {
        get => _selectedFilter;
        set
        {
            if (SetProperty(ref _selectedFilter, value)) ApplyFilters();
        }
    }

    public string SelectedArea
    {
        get => _selectedArea;
        set
        {
            if (SetProperty(ref _selectedArea, value)) ApplyFilters();
        }
    }

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetProperty(ref _searchText, value)) ApplyFilters();
        }
    }

    public bool IsLoading
    {
        get => _isLoading;
        set
        {
            if (SetBusy(ref _isLoading, value) && !value && _reloadRequested)
                _ = LoadTablesAsync();
        }
    }

    public RelayCommand FilterCommand { get; }
    public RelayCommand AreaCommand { get; }
    public RelayCommand SelectTableCommand { get; }
    public AsyncRelayCommand DeleteTableCommand { get; }

    public TableManagementViewModel(IApiService api, Action<string, object?> navigate)
    {
        _api = api;
        _navigate = navigate;
        Takeaways = new(api, navigate);
        _ = Takeaways.LoadAsync();

        FilterCommand = new RelayCommand(p => { if (p is string s) SelectedFilter = s; });
        AreaCommand = new RelayCommand(p => { if (p is string s) SelectedArea = s; });
        SelectTableCommand = new RelayCommand(p =>
        {
            if (p is TableItem item) _navigate("table-detail", item);
        });
        DeleteTableCommand = new AsyncRelayCommand(async p =>
        {
            if (IsManager && p is TableItem item)
                await DeleteTableAsync(item);
        }, _ => !IsLoading);

        _ = LoadTablesAsync();
    }

    public void AddTable(TableItem table)
    {
        _allTables.Add(table);
        DataSourceNote = "Có thay đổi cục bộ chưa lưu vào máy chủ.";
        NotifyMetricsChanged();
        ApplyFilters();
    }

    public async Task<InsertTablesResponse> AddTableAsync(TableItem table)
    {
        if (IsLoading) return new(false, "Đang xử lý thao tác bàn.");
        IsLoading = true;
        try
        {
            var req = new AddTableRequest(
                table.TenBan,
                table.SucChua,
                string.IsNullOrWhiteSpace(table.MaBan) ? null : table.MaBan
            );
            var res = await _api.InsertTableAsync(req);
            if (res.IsSuccess)
            {
                if (res.Tables is { Count: > 0 })
                {
                    foreach (var created in res.Tables)
                    {
                        _allTables.Add(MapToTableItem(created));
                    }
                    DataSourceNote = "Dữ liệu từ API.";
                    NotifyMetricsChanged();
                    ApplyFilters();
                }
                else
                {
                    await LoadTablesCoreAsync();
                }
            }
            return res;
        }
        catch (Exception ex)
        {
            return new(false, GetRequestError(ex));
        }
        finally
        {
            IsLoading = false;
        }
    }

    public async Task<ApiResponse> ReserveTableAsync(int banId, ReserveTableRequest request)
    {
        if (IsLoading) return new(false, "Đang cập nhật danh sách bàn. Vui lòng đợi.");
        var table = _allTables.FirstOrDefault(t => t.BanID == banId);
        if (table is not { CanReserve: true })
            return new(false, "Bàn không còn trống. Vui lòng chọn bàn khác.");
        if (request.Validate(table.SucChua) is { } error) return new(false, error);

        IsLoading = true;
        try
        {
            var result = await _api.ReserveTableAsync(banId, request);
            if (result.IsSuccess && SelectedFilter == "Trống") SelectedFilter = "Tất cả";
            // Đọc lại cả khi có tranh chấp hoặc mất phản hồi. Không gửi lại lệnh đặt.
            await LoadTablesCoreAsync();
            if (result.IsSuccess)
                DataSourceNote = _api.IsServerConnected
                    ? $"Đã đặt {table.TenBan} lúc {request.ThoiGianDat:HH:mm dd/MM/yyyy} · {request.SoLuongKhach} khách."
                    : "Đặt bàn thành công. Chưa tải lại được danh sách bàn.";
            return result;
        }
        catch (Exception ex)
        {
            return new(false, GetRequestError(ex));
        }
        finally
        {
            IsLoading = false;
        }
    }

    public async Task<TableActionResponse> UpdateTableAsync(int banId, TableItem table)
    {
        if (IsLoading) return new(false, "Đang xử lý thao tác bàn.");
        IsLoading = true;
        try
        {
            var req = new UpdateTableRequest(
                table.TenBan,
                table.SucChua,
                string.IsNullOrWhiteSpace(table.MaBan) ? null : table.MaBan);
            var res = await _api.UpdateTableAsync(banId, req);
            if (res.IsSuccess && res.Table != null)
            {
                var updated = MapToTableItem(res.Table);
                int idx = _allTables.FindIndex(t => t.BanID == banId);
                if (idx >= 0) _allTables[idx] = updated;
                DataSourceNote = "Dữ liệu từ API.";
                NotifyMetricsChanged();
                ApplyFilters();
            }
            return res;
        }
        catch (Exception ex)
        {
            return new(false, GetRequestError(ex));
        }
        finally
        {
            IsLoading = false;
        }
    }

    public async Task DeleteTableAsync(TableItem table)
    {
        if (IsLoading) return;
        if (table.BanID <= 0) return;

        var confirm = System.Windows.MessageBox.Show(
            $"Xác nhận xóa '{table.TenBan}' ({table.MaBan}) khỏi hệ thống?",
            "Xóa bàn ăn",
            System.Windows.MessageBoxButton.YesNo,
            System.Windows.MessageBoxImage.Warning);

        if (confirm != System.Windows.MessageBoxResult.Yes) return;

        IsLoading = true;
        try
        {
            var res = await _api.DeleteTableAsync(table.BanID);
            if (res.IsSuccess)
            {
                _allTables.RemoveAll(t => t.BanID == table.BanID);
                DataSourceNote = "Dữ liệu từ API.";
                NotifyMetricsChanged();
                ApplyFilters();
                System.Windows.MessageBox.Show(res.Message ?? "Đã xóa bàn thành công!", "Thông báo", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Information);
            }
            else
            {
                System.Windows.MessageBox.Show(res.Message ?? "Không thể xóa bàn.", "Lỗi", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Warning);
            }
        }
        catch (Exception ex)
        {
            DataSourceNote = GetRequestError(ex);
        }
        finally
        {
            IsLoading = false;
        }
    }

    public async Task LoadTablesAsync()
    {
        if (IsLoading)
        {
            _reloadRequested = true;
            return;
        }
        IsLoading = true;
        try
        {
            await LoadTablesCoreAsync();
        }
        catch (Exception ex)
        {
            DataSourceNote = GetRequestError(ex);
        }
        finally
        {
            IsLoading = false;
        }
    }

    private async Task LoadTablesCoreAsync()
    {
        _reloadRequested = false;
        var raw = await _api.GetTablesAsync();
        if (!_api.IsServerConnected)
        {
            DataSourceNote = "Chưa đồng bộ được danh sách bàn. Vui lòng kiểm tra kết nối.";
            return;
        }
        DataSourceNote = "Dữ liệu từ API.";
        _allTables.Clear();
        foreach (var t in raw)
        {
            _allTables.Add(MapToTableItem(t));
        }

        NotifyMetricsChanged();
        ApplyFilters();
    }

    private static TableItem MapToTableItem(TableDATA t)
    {
        var khuVuc = "Tầng 1";
        if (t.MaBan.StartsWith("VIP", StringComparison.OrdinalIgnoreCase))
            khuVuc = "VIP";
        else if (int.TryParse(t.MaBan.TrimStart('B'), out var num) && num > 4)
            khuVuc = "Tầng 2";

        return new TableItem
        {
            BanID = t.BanID,
            MaBan = t.MaBan,
            TenBan = t.TenBan,
            SucChua = t.SucChua,
            TrangThai = t.TrangThai,
            ThoiGianDat = t.ThoiGianDat,
            SoLuongKhachDat = t.SoLuongKhachDat,
            KhuVuc = khuVuc,
            CheckIn = t.CheckIn,
            TongTienTamTinh = t.TongTienTamTinh
        };
    }

    private void ApplyFilters()
    {
        FilteredTables.Clear();
        var query = _allTables.AsEnumerable();

        if (SelectedFilter != "Tất cả")
        {
            if (SelectedFilter.Equals("Chờ Dọn", StringComparison.OrdinalIgnoreCase) || SelectedFilter.Equals("Chưa dọn", StringComparison.OrdinalIgnoreCase))
            {
                query = query.Where(t =>
                    string.Equals(t.TrangThai?.Trim(), "Chờ Dọn", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(t.TrangThai?.Trim(), "Chưa dọn", StringComparison.OrdinalIgnoreCase));
            }
            else
            {
                query = query.Where(t => string.Equals(t.TrangThai?.Trim(), SelectedFilter, StringComparison.OrdinalIgnoreCase));
            }
        }

        if (SelectedArea != "Tất cả")
        {
            query = query.Where(t => t.KhuVuc.Equals(SelectedArea, StringComparison.OrdinalIgnoreCase));
        }

        var search = new SearchQuery(SearchText);
        if (!search.IsEmpty)
        {
            query = query.Where(t => search.Matches(t.TenBan) ||
                                     search.Matches(t.MaBan));
        }

        foreach (var table in query)
        {
            FilteredTables.Add(table);
        }
    }
}
