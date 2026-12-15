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
    private bool _reloadRequested;

    public bool IsLoading
    {
        get => _isLoading;
        set => SetBusy(ref _isLoading, value);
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
    public AsyncRelayCommand RefreshCommand { get; }
    public AsyncRelayCommand ToggleAvailabilityCommand { get; }

    public MenuViewModel(IApiService api)
    {
        _api = api;
        FilterCommand = new RelayCommand(p => { if (p is string cat) SelectedCategory = cat; });
        RefreshCommand = new AsyncRelayCommand(async () => await LoadMenuAsync(), () => !IsLoading);
        ToggleAvailabilityCommand = new AsyncRelayCommand(async p =>
        {
            if (!IsManager || IsLoading || p is not MenuItemModel { MonID: > 0 } item) return;

            var res = await UpdateDishAsync(item.MonID, new UpdateDishRequest(
                item.TenMon,
                item.DonGia,
                item.DanhMucID,
                item.DonViTinh,
                item.MoTa,
                item.ConMon ? "Hết món" : "Đang bán"));

            if (!res.IsSuccess)
                System.Windows.MessageBox.Show(res.Message ?? "Không thể cập nhật trạng thái món.", "Lỗi", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Warning);
        }, _ => !IsLoading);

        _ = LoadMenuAsync();
    }

    public void AddDish(MenuItemModel dish)
    {
        _allDishes.Insert(0, dish);
        ApplyFilter();
    }

    public async Task<InsertDishesResponse> AddDishAsync(AddDishRequest request)
    {
        if (IsLoading) return new(false, "Đang xử lý thao tác thực đơn.");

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
                    await LoadMenuCoreAsync();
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
            if (_reloadRequested) await LoadMenuAsync();
        }
    }

    public async Task<DishActionResponse> UpdateDishAsync(int monId, UpdateDishRequest request)
    {
        if (IsLoading) return new(false, "Đang xử lý thao tác thực đơn.");

        IsLoading = true;
        try
        {
            var res = await _api.UpdateDishAsync(monId, request);
            if (res.IsSuccess)
            {
                int idx = _allDishes.FindIndex(x => x.MonID == monId);
                if (idx >= 0 && res.Dish != null)
                {
                    _allDishes[idx] = MapToMenuItemModel(res.Dish);
                    ApplyFilter();
                }
                await LoadMenuCoreAsync();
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
            if (_reloadRequested) await LoadMenuAsync();
        }
    }

    public async Task LoadMenuAsync()
    {
        if (IsLoading)
        {
            _reloadRequested = true;
            return;
        }

        IsLoading = true;
        try
        {
            await LoadMenuCoreAsync();
        }
        finally
        {
            IsLoading = false;
        }
    }

    private async Task LoadMenuCoreAsync()
    {
        do
        {
            _reloadRequested = false;
            try
            {
                var dishesTask = _api.GetDishesAsync();
                var categoriesTask = _api.GetDishCategoriesAsync();
                await Task.WhenAll(dishesTask, categoriesTask);

                var categories = await categoriesTask;
                if (categories.Any()) Categories = categories.ToList();
                var catalog = await dishesTask;
                if (!catalog.IsSuccess) return;

                _allDishes.Clear();
                _allDishes.AddRange(catalog.Dishes.Select(MapToMenuItemModel));
                ApplyFilter();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(GetRequestError(ex));
                return;
            }
        } while (_reloadRequested);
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
            ConMon = DishDATA.IsAvailableForOrdering(d.TrangThai),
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

    private void ApplyFilter()
    {
        FilteredDishes.Clear();
        var q = _allDishes.AsEnumerable();
        if (SelectedCategory != "Tất cả") q = q.Where(x => x.DanhMuc.Equals(SelectedCategory, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(SearchText)) q = q.Where(x => x.TenMon.Contains(SearchText, StringComparison.OrdinalIgnoreCase) || x.MaMon.Contains(SearchText, StringComparison.OrdinalIgnoreCase));
        foreach (var item in q) FilteredDishes.Add(item);
    }
}
