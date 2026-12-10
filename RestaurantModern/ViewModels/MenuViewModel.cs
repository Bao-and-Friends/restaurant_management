using System.Collections.ObjectModel;
using RestaurantModern.Models;
using RestaurantModern.Services;
using RestaurantModern.ViewModels.Common;
using RestaurantShared.DTOs;
using RestaurantShared.Models.SQLData;

namespace RestaurantModern.ViewModels;

public class MenuViewModel : ViewModelBase
{
    private readonly IApiService _api;
    private readonly List<MenuItemModel> _allDishes = [];
    private string _selectedCategory = "Tất cả";
    private string _searchText = string.Empty;
    private bool _isLoading;

    public bool IsLoading
    {
        get => _isLoading;
        set => SetProperty(ref _isLoading, value);
    }

    public ObservableCollection<MenuItemModel> FilteredDishes { get; } = [];
    public List<DishCategoryDATA> Categories { get; private set; } = [];
    public bool IsManager => string.Equals(_api.CurrentStaff?.VaiTro?.Trim(), "Quản lý", StringComparison.OrdinalIgnoreCase);

    public string SelectedCategory
    {
        get => _selectedCategory;
        set { if (SetProperty(ref _selectedCategory, value)) ApplyFilter(); }
    }

    public string SearchText
    {
        get => _searchText;
        set { if (SetProperty(ref _searchText, value)) ApplyFilter(); }
    }

    public RelayCommand FilterCommand { get; }
    public RelayCommand RefreshCommand { get; }
    public RelayCommand ToggleAvailabilityCommand { get; }

    public MenuViewModel(IApiService api)
    {
        _api = api;
        FilterCommand = new RelayCommand(p => { if (p is string cat) SelectedCategory = cat; });
        RefreshCommand = new RelayCommand(async () => await LoadMenuAsync());
        ToggleAvailabilityCommand = new RelayCommand(async p =>
        {
            if (!IsManager || p is not MenuItemModel item) return;

            bool targetAvailable = !item.ConMon;
            if (item.MonID > 0 && _api.IsServerConnected)
            {
                string nextStatus = targetAvailable ? "Đang bán" : "Hết món";
                var res = await _api.UpdateDishAsync(item.MonID, new UpdateDishRequest(
                    item.TenMon,
                    item.DonGia,
                    item.DanhMucID > 0 ? item.DanhMucID : 1,
                    item.DonViTinh,
                    item.MoTa,
                    nextStatus));

                if (!res.IsSuccess)
                {
                    System.Windows.MessageBox.Show(res.Message ?? "Không thể cập nhật trạng thái món.", "Lỗi", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Warning);
                    return;
                }
            }

            item.ConMon = targetAvailable;
            OnPropertyChanged(nameof(FilteredDishes));
            ApplyFilter();
        });

        _ = LoadMenuAsync();
    }

    public void AddDish(MenuItemModel dish)
    {
        _allDishes.Insert(0, dish);
        ApplyFilter();
    }

    public async Task<InsertDishesResponse> AddDishAsync(AddDishRequest request)
    {
        IsLoading = true;
        try
        {
            var res = await _api.InsertDishAsync(request);
            if (res.IsSuccess)
            {
                if (res.Dishes is { Count: > 0 })
                {
                    foreach (var created in res.Dishes)
                    {
                        _allDishes.Insert(0, MapToMenuItemModel(created));
                    }
                    ApplyFilter();
                }
                else
                {
                    await LoadMenuAsync();
                }
            }
            return res;
        }
        finally
        {
            IsLoading = false;
        }
    }

    public async Task<DishActionResponse> UpdateDishAsync(int monId, UpdateDishRequest request)
    {
        IsLoading = true;
        try
        {
            var res = await _api.UpdateDishAsync(monId, request);
            if (res.IsSuccess && res.Dish != null)
            {
                var updatedModel = MapToMenuItemModel(res.Dish);
                int idx = _allDishes.FindIndex(x => x.MonID == monId);
                if (idx >= 0) _allDishes[idx] = updatedModel;
                ApplyFilter();
            }
            return res;
        }
        finally
        {
            IsLoading = false;
        }
    }

    public async Task LoadMenuAsync()
    {
        IsLoading = true;
        try
        {
            var dishesTask = _api.GetDishesAsync();
            var categoriesTask = _api.GetDishCategoriesAsync();
            await Task.WhenAll(dishesTask, categoriesTask);

            Categories = (await categoriesTask).ToList();
            var dishes = await dishesTask;

            _allDishes.Clear();
            foreach (var d in dishes)
            {
                _allDishes.Add(MapToMenuItemModel(d));
            }
            ApplyFilter();
        }
        finally
        {
            IsLoading = false;
        }
    }

    private static MenuItemModel MapToMenuItemModel(DishDATA d)
    {
        return new MenuItemModel
        {
            MonID = d.MonID,
            DanhMucID = d.DanhMucID,
            MaMon = d.MaMon,
            TenMon = d.TenMon,
            DanhMuc = string.IsNullOrWhiteSpace(d.TenDanhMuc) ? "Món chính" : d.TenDanhMuc,
            DonGia = d.DonGia,
            DonViTinh = string.IsNullOrWhiteSpace(d.DonViTinh) ? "Đĩa" : d.DonViTinh,
            MoTa = d.MoTa ?? string.Empty,
            ConMon = !string.Equals(d.TrangThai, "Hết món", StringComparison.OrdinalIgnoreCase) && !string.Equals(d.TrangThai, "Ngừng bán", StringComparison.OrdinalIgnoreCase) && d.TrangThai != "0",
            Icon = ResolveCategoryIcon(d.TenDanhMuc)
        };
    }

    private static string ResolveCategoryIcon(string? category)
    {
        if (string.IsNullOrWhiteSpace(category)) return "🍽";
        var cat = category.ToLower();
        if (cat.Contains("lẩu") || cat.Contains("nướng")) return "🍲";
        if (cat.Contains("hải sản") || cat.Contains("tôm") || cat.Contains("cá") || cat.Contains("mực")) return "🦐";
        if (cat.Contains("khai vị") || cat.Contains("gỏi") || cat.Contains("rau")) return "🥗";
        if (cat.Contains("uống") || cat.Contains("bia") || cat.Contains("nước")) return "🍺";
        if (cat.Contains("bò") || cat.Contains("thịt") || cat.Contains("heo") || cat.Contains("gà")) return "🥩";
        return "🍽";
    }

    public void RefreshDishes() => ApplyFilter();

    private void ApplyFilter()
    {
        FilteredDishes.Clear();
        var q = _allDishes.AsEnumerable();
        if (SelectedCategory != "Tất cả") q = q.Where(x => x.DanhMuc.Equals(SelectedCategory, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(SearchText)) q = q.Where(x => x.TenMon.Contains(SearchText, StringComparison.OrdinalIgnoreCase) || x.MaMon.Contains(SearchText, StringComparison.OrdinalIgnoreCase));
        foreach (var item in q) FilteredDishes.Add(item);
    }
}
