using System.Collections.ObjectModel;
using RestaurantModern.Models;
using RestaurantModern.Services;
using RestaurantModern.ViewModels.Common;

namespace RestaurantModern.ViewModels;

public class TableManagementViewModel : ViewModelBase
{
    private readonly IApiService _api;
    private readonly Action<string, object?> _navigate;
    private readonly List<TableItem> _allTables = [];

    private string _selectedFilter = "Tất cả";
    private string _selectedArea = "Tất cả";
    private string _searchText = string.Empty;
    private bool _isLoading;

    public ObservableCollection<TableItem> FilteredTables { get; } = [];

    // KPI count all tables, independently of the current search/filter.
    public int TotalTables => _allTables.Count;
    public int EmptyTables => CountStatus("Trống");
    public int OccupiedTables => CountStatus("Có Khách");
    public int ReservedTables => CountStatus("Đã Đặt");
    public int CleaningTables => CountStatus("Chờ Dọn");

    private string _dataSourceNote = "Đang tải danh sách bàn...";
    public string DataSourceNote { get => _dataSourceNote; private set => SetProperty(ref _dataSourceNote, value); }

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

    public bool IsLoading { get => _isLoading; set => SetProperty(ref _isLoading, value); }

    public RelayCommand FilterCommand { get; }
    public RelayCommand AreaCommand { get; }
    public RelayCommand RefreshCommand { get; }
    public RelayCommand SelectTableCommand { get; }

    public TableManagementViewModel(IApiService api, Action<string, object?> navigate)
    {
        _api = api;
        _navigate = navigate;

        FilterCommand = new RelayCommand(p => { if (p is string s) SelectedFilter = s; });
        AreaCommand = new RelayCommand(p => { if (p is string s) SelectedArea = s; });
        RefreshCommand = new RelayCommand(async () => await LoadTablesAsync());
        SelectTableCommand = new RelayCommand(p =>
        {
            if (p is TableItem item) _navigate("table-detail", item);
        });

        _ = LoadTablesAsync();
    }

    public void AddTable(TableItem table)
    {
        _allTables.Add(table);
        DataSourceNote = "Có thay đổi cục bộ chưa lưu vào máy chủ.";
        NotifyMetricsChanged();
        ApplyFilters();
    }

    public async Task LoadTablesAsync()
    {
        if (IsLoading) return;
        IsLoading = true;
        try
        {
            var raw = await _api.GetTablesAsync();
            DataSourceNote = _api.IsServerConnected ? "Dữ liệu từ API." : "Đang hiển thị dữ liệu demo (mất kết nối API).";
            _allTables.Clear();
            foreach (var t in raw)
            {
                var khuVuc = "Tầng 1";
                if (t.MaBan.StartsWith("VIP", StringComparison.OrdinalIgnoreCase))
                    khuVuc = "VIP";
                else if (int.TryParse(t.MaBan.TrimStart('B'), out var num) && num > 4)
                    khuVuc = "Tầng 2";

                _allTables.Add(new TableItem
                {
                    MaBan = t.MaBan,
                    TenBan = t.TenBan,
                    SucChua = t.SucChua,
                    TrangThai = t.TrangThai,
                    KhuVuc = khuVuc,
                    CheckIn = t.CheckIn
                });
            }

            NotifyMetricsChanged();
            ApplyFilters();
        }
        finally
        {
            IsLoading = false;
        }
    }

    private void ApplyFilters()
    {
        FilteredTables.Clear();
        var query = _allTables.AsEnumerable();

        if (SelectedFilter != "Tất cả")
        {
            query = query.Where(t => string.Equals(t.TrangThai?.Trim(), SelectedFilter, StringComparison.OrdinalIgnoreCase));
        }

        if (SelectedArea != "Tất cả")
        {
            query = query.Where(t => t.KhuVuc.Equals(SelectedArea, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(SearchText))
        {
            query = query.Where(t => t.TenBan.Contains(SearchText, StringComparison.OrdinalIgnoreCase) ||
                                     t.MaBan.Contains(SearchText, StringComparison.OrdinalIgnoreCase));
        }

        foreach (var table in query)
        {
            FilteredTables.Add(table);
        }
    }
}
