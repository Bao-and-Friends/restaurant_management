using System.Collections.ObjectModel;
using System.Globalization;
using RestaurantModern.Models;
using RestaurantModern.Services;
using RestaurantModern.ViewModels.Common;
using RestaurantShared.DTOs;

namespace RestaurantModern.ViewModels;

public sealed class RecipeViewModel : ViewModelBase
{
    private readonly IApiService _api;
    private MenuItemModel? _dish;
    private string _error = "";
    private bool _loading, _refreshAgain, _ready, _valid;
    private readonly Dictionary<int, decimal> _balances = [];

    public sealed class Row(RecipeViewModel owner) : ViewModelBase
    {
        private IngredientDto? _ingredient;
        private string _quantity = "";
        public IngredientDto? Ingredient
        {
            get => _ingredient;
            set
            {
                if (!SetProperty(ref _ingredient, value)) return;
                RefreshStock();
                owner.Recalculate();
            }
        }
        public string Quantity
        {
            get => _quantity;
            set { if (SetProperty(ref _quantity, value)) owner.Recalculate(); }
        }
        public decimal Stock => owner._balances.GetValueOrDefault(Ingredient?.NguyenLieuID ?? 0);
        public string StockText => $"{Stock:0.##} {Ingredient?.DonViTinh}";
        public void RefreshStock() => OnPropertyChanged(nameof(StockText));
        public decimal Amount => decimal.TryParse(Quantity.Trim().Replace(',', '.'), NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture, out var value) ? value : 0;
    }

    public IReadOnlyList<MenuItemModel> Dishes { get; }
    public ObservableCollection<IngredientDto> Ingredients { get; } = [];
    public ObservableCollection<Row> Rows { get; } = [];
    public MenuItemModel? Dish
    {
        get => _dish;
        set { if (SetProperty(ref _dish, value)) Reset(); }
    }
    public string Error { get => _error; private set => SetProperty(ref _error, value); }
    public string Preview { get; private set; } = "";
    public bool CanEdit => _ready && !SaveCommand.IsExecuting;
    public bool CanClose => !SaveCommand.IsExecuting;
    public AsyncRelayCommand SaveCommand { get; }
    public RelayCommand AddCommand { get; }
    public RelayCommand RemoveCommand { get; }
    public RelayCommand ResetCommand { get; }
    public event Action? Saved;

    public RecipeViewModel(IApiService api, IEnumerable<MenuItemModel> dishes)
    {
        _api = api;
        Dishes = dishes.OrderBy(d => d.TenMon).ToList();
        SaveCommand = new AsyncRelayCommand(SaveAsync, () => CanEdit && Dish != null);
        SaveCommand.PropertyChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(CanEdit));
            OnPropertyChanged(nameof(CanClose));
        };
        ResetCommand = new RelayCommand(Reset);
        RemoveCommand = new RelayCommand(p => { if (p is Row row) Rows.Remove(row); });
        AddCommand = new RelayCommand(_ =>
        {
            var next = Ingredients.FirstOrDefault(i => Rows.All(r => r.Ingredient != i));
            if (next != null) Rows.Add(new Row(this) { Ingredient = next, Quantity = "1" });
        }, _ => Rows.Count < Ingredients.Count && CanEdit);
        Rows.CollectionChanged += (_, _) => Recalculate();
    }

    public async Task LoadStockAsync()
    {
        if (_loading) { _refreshAgain = true; return; }
        _loading = true;
        try
        {
            do
            {
                _refreshAgain = false;
                var items = await _api.GetStockAsync();
                if (!_api.IsServerConnected || items.Count == 0)
                {
                    _ready = false;
                    Error = !_api.IsServerConnected ? "Không tải được tồn kho. Hãy mở lại cửa sổ."
                        : "Chưa có nguyên liệu. Hãy thêm nguyên liệu trong Quản lý kho.";
                    return;
                }
                foreach (var item in items)
                {
                    if (!_balances.ContainsKey(item.NguyenLieuID)) Ingredients.Add(item);
                    _balances[item.NguyenLieuID] = item.SoLuongTon;
                }
                _ready = true;
                Dish ??= Dishes.FirstOrDefault();
                foreach (var row in Rows) row.RefreshStock();
                Recalculate();
            } while (_refreshAgain);
        }
        catch (Exception ex) { _ready = false; Error = GetRequestError(ex); }
        finally
        {
            _loading = false;
            OnPropertyChanged(nameof(CanEdit));
            SaveCommand.RaiseCanExecuteChanged();
        }
    }

    private void Reset()
    {
        Rows.Clear();
        foreach (var r in Dish?.DinhLuong ?? [])
            Rows.Add(new Row(this)
            {
                Ingredient = Ingredients.FirstOrDefault(n => n.NguyenLieuID == r.NguyenLieuID),
                Quantity = r.SoLuongCan.ToString("0.##", CultureInfo.GetCultureInfo("vi-VN"))
            });
        Recalculate();
    }

    private void Recalculate()
    {
        Error = "";
        _valid = true;
        Preview = "Chưa có định lượng. Món này sẽ không tự trừ kho.";
        if (Rows.Count > 0)
        {
            var invalid = Rows.FirstOrDefault(r => r.Ingredient == null ||
                !RecipeIngredient.ValidQuantity(r.Amount, r.Ingredient.DonViTinh));
            if (invalid != null) Error = "Nhập lượng dương, tối đa 2 số lẻ. Lon, gói và chai phải là số nguyên.";
            else if (Rows.DistinctBy(r => r.Ingredient!.NguyenLieuID).Count() != Rows.Count)
                Error = "Mỗi nguyên liệu chỉ được chọn một lần.";
            else
            {
                var limit = Rows.MinBy(r => decimal.Floor(r.Stock / r.Amount))!;
                Preview = $"Có thể phục vụ {decimal.Floor(limit.Stock / limit.Amount):0} {Dish?.DonViTinh} · " +
                          $"{limit.Ingredient!.TenNL} còn {limit.StockText}";
            }
        }
        _valid = Error.Length == 0;
        if (!_valid) Preview = "";
        OnPropertyChanged(nameof(Preview));
        AddCommand.RaiseCanExecuteChanged();
    }

    private async Task SaveAsync()
    {
        if (Dish is not { } dish || !_valid) return;
        var request = new UpdateRecipeRequest(
            dish.DinhLuong.Select(r => new RecipeLine(r.NguyenLieuID, r.SoLuongCan)).ToList(),
            Rows.Select(r => new RecipeLine(r.Ingredient!.NguyenLieuID, r.Amount)).ToList());
        try
        {
            var response = await _api.UpdateRecipeAsync(dish.MonID, request);
            if (!response.IsSuccess) { Error = response.Message ?? "Không thể lưu định lượng."; return; }
            Saved?.Invoke();
        }
        catch (Exception ex) { Error = GetRequestError(ex); }
    }

    public event Action? StockChanged
    {
        add => _api.DishCatalogChanged += value;
        remove => _api.DishCatalogChanged -= value;
    }
}
