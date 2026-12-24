using RestaurantModern.Models;
using RestaurantModern.Services;
using RestaurantModern.ViewModels.Common;
using RestaurantShared.DTOs;
using RestaurantShared.Models.SQLData;

namespace RestaurantModern.ViewModels;

public class MenuViewModel : ViewModelBase
{
    private readonly IApiService _api;
    private MenuCatalog _catalog = MenuCatalog.Empty;
    private int _selectedCategoryId;
    private string _searchText = string.Empty;
    private bool _isLoading;
    private bool _reloadRequested;
    private string? _loadError;

    public bool IsLoading
    {
        get => _isLoading;
        private set
        {
            if (SetBusy(ref _isLoading, value)) OnPropertyChanged(nameof(CanManageDishes));
        }
    }

    public string? LoadError
    {
        get => _loadError;
        private set
        {
            if (SetProperty(ref _loadError, value)) OnPropertyChanged(nameof(HasLoadError));
        }
    }

    public RecipeViewModel CreateRecipeEditor() => new(_api, _catalog.Dishes.Values);
    public bool HasLoadError => LoadError != null;
    public bool IsManager => string.Equals(_api.CurrentStaff?.VaiTro?.Trim(), "Quản lý", StringComparison.OrdinalIgnoreCase);
    public bool CanManageDishes => IsManager && !IsLoading && Categories.Count > 0;
    public IReadOnlyList<DishCategoryDATA> Categories => _catalog.Categories;
    public IReadOnlyList<DishCategoryDATA> CategoryFilters => _catalog.Filters;
    public string SelectedCategory => _catalog.FindFilter(_selectedCategoryId).TenDanhMuc;
    public IEnumerable<MenuItemModel> FilteredDishes => _catalog.Filter(_selectedCategoryId, SearchText);

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetProperty(ref _searchText, value)) OnPropertyChanged(nameof(FilteredDishes));
        }
    }

    public RelayCommand FilterCommand { get; }
    public AsyncRelayCommand RefreshCommand { get; }
    public AsyncRelayCommand ToggleAvailabilityCommand { get; }

    public MenuViewModel(IApiService api)
    {
        _api = api;
        FilterCommand = new RelayCommand(p =>
        {
            if (p is not int id || id == _selectedCategoryId) return;
            _selectedCategoryId = _catalog.FindFilter(id).DanhMucID;
            OnPropertyChanged(nameof(SelectedCategory));
            if (SearchText.Length == 0) OnPropertyChanged(nameof(FilteredDishes));
            else SearchText = string.Empty;
        });
        RefreshCommand = new AsyncRelayCommand(LoadMenuAsync, () => !IsLoading);
        ToggleAvailabilityCommand = new AsyncRelayCommand(async p =>
        {
            if (p is not MenuItemModel { MonID: > 0 } item) return;

            var res = await UpdateDishAsync(item.MonID, new UpdateDishRequest(
                item.TenMon,
                item.DonGia,
                item.DanhMucID,
                item.DonViTinh,
                item.MoTa,
                item.ConMon ? "Hết món" : "Đang bán"));

            if (!res.IsSuccess)
                System.Windows.MessageBox.Show(res.Message ?? "Không thể cập nhật trạng thái món.", "Lỗi", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Warning);
        }, _ => CanManageDishes);

        _ = LoadMenuAsync();
    }

    public Task<InsertDishesResponse> AddDishAsync(AddDishRequest request) =>
        SaveDishAsync(request.DanhMucID, () => _api.InsertDishAsync(request),
            result => result.IsSuccess, error => new InsertDishesResponse(false, error));

    public Task<DishActionResponse> UpdateDishAsync(int monId, UpdateDishRequest request) =>
        SaveDishAsync(request.DanhMucID, () => _api.UpdateDishAsync(monId, request),
            result => result.IsSuccess, error => new DishActionResponse(false, error));

    private async Task<T> SaveDishAsync<T>(int categoryId, Func<Task<T>> save, Func<T, bool> succeeded,
                                          Func<string, T> failure)
    {
        if (IsLoading) return failure("Đang xử lý thao tác thực đơn.");
        if (!IsManager) return failure("Chỉ Quản lý mới được chỉnh sửa thực đơn.");
        if (!Categories.Any(c => c.DanhMucID == categoryId))
            return failure("Danh mục không còn hợp lệ. Vui lòng tải lại thực đơn.");

        IsLoading = true;
        try
        {
            var result = await save();
            if (succeeded(result))
                await LoadMenuCoreAsync();
            return result;
        }
        catch (Exception ex)
        {
            return failure(GetRequestError(ex));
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
            LoadError = null;
            try
            {
                var result = await _api.GetDishesAsync();
                if (_reloadRequested) continue;

                if (!result.IsSuccess || result.Categories.Count == 0)
                {
                    _catalog = MenuCatalog.Empty;
                    LoadError = result.Message ?? "Chưa có danh mục món ăn. Vui lòng kiểm tra và tải lại.";
                }
                else
                {
                    _catalog = new MenuCatalog(result.Dishes, result.Categories);
                    _selectedCategoryId = _catalog.FindFilter(_selectedCategoryId).DanhMucID;
                }
            }
            catch (Exception ex)
            {
                _catalog = MenuCatalog.Empty;
                LoadError = GetRequestError(ex);
            }

            OnPropertyChanged(nameof(Categories));
            OnPropertyChanged(nameof(CategoryFilters));
            OnPropertyChanged(nameof(SelectedCategory));
            OnPropertyChanged(nameof(FilteredDishes));
        } while (_reloadRequested);
    }
}
