using System.Collections.ObjectModel;
using RestaurantModern.Models;
using RestaurantModern.Services;
using RestaurantModern.ViewModels.Common;

namespace RestaurantModern.ViewModels;

public class LogsViewModel : ViewModelBase
{
    private readonly IApiService _api;
    private bool _loading, _reloadPending;
    private string _status = "";
    public string Status { get => _status; private set => SetProperty(ref _status, value); }

    private readonly List<LogItemModel> _allLogs = [];
    private string _searchText = string.Empty;

    public ObservableCollection<LogItemModel> FilteredLogs { get; } = [];

    public string SearchText
    {
        get => _searchText;
        set { if (SetProperty(ref _searchText, value)) ApplyFilters(); }
    }

    public LogsViewModel(IApiService api)
    {
        _api = api;
        _ = LoadAsync();
    }

    public async Task LoadAsync()
    {
        if (_loading)
        {
            _reloadPending = true;
            return;
        }

        _loading = true;
        try
        {
            do
            {
                _reloadPending = false;
                Status = "Đang tải nhật ký…";
                var logs = await _api.GetActivityLogsAsync();
                _allLogs.Clear();
                _allLogs.AddRange(logs.Select(log => new LogItemModel
                {
                    ThoiGian = log.ThoiGian?.ToString("dd/MM/yyyy HH:mm:ss") ?? "—",
                    NguoiThucHien = log.NguoiThucHien,
                    ChucNang = log.ChucNang,
                    HanhDong = log.HanhDong,
                    KetQua = log.KetQua
                }));
                ApplyFilters();
                Status = logs.Count == 0 ? "Chưa có hoạt động nào." : "";
            } while (_reloadPending);
        }
        catch (Exception ex)
        {
            Status = "Không thể cập nhật nhật ký. " + GetRequestError(ex);
        }
        finally { _loading = false; }
    }

    private void ApplyFilters()
    {
        FilteredLogs.Clear();
        var q = _allLogs.AsEnumerable();
        var search = new SearchQuery(SearchText);
        if (!search.IsEmpty)
            q = q.Where(x => search.MatchesAnywhere(x.NguoiThucHien) ||
                             search.MatchesAnywhere(x.ChucNang) ||
                             search.MatchesAnywhere(x.HanhDong));

        foreach (var item in q) FilteredLogs.Add(item);
    }
}
