using System.Collections.ObjectModel;
using RestaurantModern.Models;
using RestaurantModern.Services;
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

    public RelayCommand AddPromoCommand { get; }

    private string _status = "Đang tải khuyến mãi…";
    public string Status { get => _status; private set => SetProperty(ref _status, value); }

    public PromoViewModel(IApiService api)
    {
        AddPromoCommand = new RelayCommand(() =>
        {
            _allPromos.Add(new PromoItemModel
            {
                MaVoucher = $"VC{_allPromos.Count + 1:D3}",
                TenChuongTrinh = "Chương trình ưu đãi mới",
                HinhThuc = "Giảm 5%",
                DieuKien = "Mọi hóa đơn",
                HanDung = DateTime.Now.AddMonths(1).ToString("dd/MM/yyyy"),
                TrangThai = "Bản nháp"
            });
            ApplyFilters();
        });

        _ = LoadPromosAsync(api);
    }

    private async Task LoadPromosAsync(IApiService api)
    {
        try
        {
            var promotions = await api.GetPromotionsAsync();
            _allPromos.AddRange(promotions.Select(p => new PromoItemModel
            {
                MaVoucher = p.MaKM,
                TenChuongTrinh = p.TenKM,
                HinhThuc = p.LoaiKM switch
                {
                    "Phần trăm" => $"Giảm {p.GiaTri:0.##}%",
                    "Tiền mặt" => $"Giảm {p.GiaTri:N0} đ",
                    _ => p.LoaiKM
                },
                DieuKien = $"Từ {p.DieuKienToiThieu:N0} đ",
                HanDung = p.NgayKetThuc.ToString("dd/MM/yyyy"),
                TrangThai = p.TrangThai
            }));
            Status = promotions.Count == 0 ? "Chưa có mã trên máy chủ." : "Chương trình khuyến mãi";
            ApplyFilters();
        }
        catch
        {
            Status = "Không tải được danh sách khuyến mãi.";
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
