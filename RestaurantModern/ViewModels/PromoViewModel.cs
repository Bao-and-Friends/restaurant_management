using System.Collections.ObjectModel;
using RestaurantModern.Models;
using RestaurantModern.Services;
using RestaurantShared.DTOs;
using RestaurantModern.ViewModels.Common;

namespace RestaurantModern.ViewModels;

public class PromoViewModel : ViewModelBase
{
    private readonly List<PromoItemModel> _allPromos = [];
    private string _searchText = string.Empty;

    public ObservableCollection<PromoItemModel> FilteredPromos { get; } = [];

    public string SearchText
    {
        get => _searchText;
        set { if (SetProperty(ref _searchText, value)) ApplyFilters(); }
    }

    private readonly IApiService _api;
    private IReadOnlyList<PromotionDto> _catalog = [];
    private bool _loading, _reloadRequested, _writing;
    public bool IsManager => _api.CurrentStaff?.VaiTro?.Trim() == "Quản lý";
    public bool CanCreate => IsManager && !_loading && !_writing;
    public PromotionEditorViewModel CreateEditor(PromotionDto? source = null) => new(_api, _catalog, source);

    public async Task ChangeAsync(PromotionDto source, bool delete)
    {
        if (!CanCreate || (delete && !source.CanModify)) return;
        _writing = true;
        OnPropertyChanged(nameof(CanCreate));
        try
        {
            var response = delete ? await _api.DeletePromotionAsync(source.KhuyenMaiID)
                : await _api.SetPromotionPausedAsync(source.KhuyenMaiID, !source.IsPaused);
            _writing = false;
            await LoadPromosAsync();
            if (!response.IsSuccess) Status = response.Message ?? "Không cập nhật được mã.";
        }
        catch (Exception ex) { Status = GetRequestError(ex); }
        finally
        {
            _writing = false;
            OnPropertyChanged(nameof(CanCreate));
        }
    }

    private string _status = "Đang tải khuyến mãi…";
    public string Status { get => _status; private set => SetProperty(ref _status, value); }

    public PromoViewModel(IApiService api)
    {
        _api = api;
        _ = LoadPromosAsync();
    }

    public async Task LoadPromosAsync(string? createdCode = null)
    {
        if (_loading || _writing) { _reloadRequested = true; return; }
        _loading = true;
        OnPropertyChanged(nameof(CanCreate));
        try
        {
            do
            {
                _reloadRequested = false;
                _catalog = await _api.GetPromotionsAsync();
            } while (_reloadRequested);
            _allPromos.Clear();
            _allPromos.AddRange(_catalog.OrderByDescending(p => p.MaKM == createdCode).Select(p => new PromoItemModel
            {
                Source = p,
                MaVoucher = p.MaKM,
                TenChuongTrinh = p.TenKM,
                HinhThuc = p.Describe(),
                DieuKien = $"Từ {p.DieuKienToiThieu:N0} đ",
                HanDung = p.NgayKetThuc.ToString("dd/MM/yyyy"),
                TrangThai = p.TrangThai
            }));
            if (createdCode != null) SearchText = "";
            Status = createdCode != null ? $"Đã lưu mã {createdCode}."
                : _catalog.Count == 0 ? "Chưa có mã trên máy chủ." : "Chương trình khuyến mãi";
            ApplyFilters();
        }
        catch
        {
            Status = createdCode == null ? "Không tải được danh sách khuyến mãi."
                : $"Đã lưu mã {createdCode}. Chưa tải lại được danh sách.";
        }
        finally
        {
            _loading = false;
            OnPropertyChanged(nameof(CanCreate));
        }
    }

    private void ApplyFilters()
    {
        FilteredPromos.Clear();
        var q = _allPromos.AsEnumerable();
        var search = new SearchQuery(SearchText);
        if (!search.IsEmpty)
            q = q.Where(x => search.Matches(x.TenChuongTrinh) || search.Matches(x.MaVoucher));

        foreach (var item in q) FilteredPromos.Add(item);
    }
}
