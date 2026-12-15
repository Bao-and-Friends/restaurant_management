using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using RestaurantModern.Models;
using RestaurantModern.Services;
using RestaurantModern.Styles;
using RestaurantModern.ViewModels.Common;
using RestaurantShared.Models.SQLData;

namespace RestaurantModern.Dialogs;

public partial class OrderModal : Window
{
    private readonly Func<Task<DishCatalogResult>> _loadDishes;
    private readonly Func<IEnumerable<OrderDetailItem>, Task<bool>> _submitOrder;
    private readonly Dictionary<int, MenuItemModel> _dishes = [];
    private string _currentCategory = "Tất cả";
    private Task<bool>? _catalogRefresh;
    private bool _refreshAgain;
    private bool _catalogReady;
    private bool _isConfirming;
    private bool _closed;

    public ObservableCollection<OrderDetailItem> SelectedItems { get; } = [];

    public OrderModal(string tableName, Func<Task<DishCatalogResult>> loadDishes,
                      Func<IEnumerable<OrderDetailItem>, Task<bool>> submitOrder)
    {
        _loadDishes = loadDishes;
        _submitOrder = submitOrder;
        InitializeComponent();
        TxtModalTitle.Text = $"Gọi món · {tableName}";

        LstSelectedItems.ItemsSource = SelectedItems;
        SelectedItems.CollectionChanged += (_, _) => UpdateSummary();

        Loaded += async (_, _) => await RefreshDishesAsync();
        Closing += (_, args) => args.Cancel = _isConfirming;
        Closed += (_, _) => _closed = true;
    }

    public void OnDishCatalogChanged()
    {
        _ = Dispatcher.InvokeAsync(async () =>
        {
            if (IsLoaded && !_closed)
                await RefreshDishesAsync(fromNotification: true);
        });
    }

    private Task<bool> RefreshDishesAsync(bool fromNotification = false)
    {
        if (_catalogRefresh is { IsCompleted: false })
        {
            _refreshAgain |= fromNotification;
            return _catalogRefresh;
        }

        return _catalogRefresh = RefreshCatalogAsync();
    }

    private async Task<bool> RefreshCatalogAsync()
    {
        bool loaded;
        do
        {
            _refreshAgain = false;
            loaded = await LoadCatalogAsync();
        } while (_refreshAgain && !_closed);
        return loaded;
    }

    private async Task<bool> LoadCatalogAsync()
    {
        _catalogReady = false;
        ShowCatalogStatus("Đang tải thực đơn…");
        UpdateSummary();

        DishCatalogResult result;
        try
        {
            result = await _loadDishes();
        }
        catch (Exception ex)
        {
            result = new(false, ViewModelBase.GetRequestError(ex), []);
        }
        if (_closed || _refreshAgain) return false;

        if (!result.IsSuccess)
        {
            ShowCatalogStatus(result.Message ?? "Không thể tải thực đơn.", canRetry: true);
            return false;
        }

        _dishes.Clear();
        foreach (var dish in result.Dishes)
        {
            bool isAvailable = DishDATA.IsAvailableForOrdering(dish.TrangThai);
            if (!isAvailable && !string.Equals(dish.TrangThai?.Trim(), "Hết món", StringComparison.OrdinalIgnoreCase))
                continue;

            _dishes[dish.MonID] = new MenuItemModel
            {
                MonID = dish.MonID,
                MaMon = dish.MaMon,
                TenMon = dish.TenMon,
                DanhMuc = string.IsNullOrWhiteSpace(dish.TenDanhMuc) ? "Món chính" : dish.TenDanhMuc,
                DonGia = dish.DonGia,
                DonViTinh = dish.DonViTinh,
                ConMon = isAvailable,
                Icon = ResolveIcon(dish.TenDanhMuc)
            };
        }

        var categories = new List<string> { "Tất cả" };
        categories.AddRange(_dishes.Values
            .Select(dish => dish.DanhMuc)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(category => category));
        if (!categories.Contains(_currentCategory, StringComparer.OrdinalIgnoreCase))
            _currentCategory = "Tất cả";
        LstCategories.ItemsSource = categories;

        _catalogReady = true;
        ShowCatalogStatus(_dishes.Count == 0 ? "Thực đơn chưa có món." : null);
        ApplyFilter();
        UpdateSummary();
        return true;
    }

    private void ShowCatalogStatus(string? message, bool canRetry = false)
    {
        TxtCatalogStatus.Text = message;
        CatalogStatus.Visibility = message is null ? Visibility.Collapsed : Visibility.Visible;
        BtnRetryCatalog.Visibility = canRetry ? Visibility.Visible : Visibility.Collapsed;
    }

    private bool CanOrder(int monId) =>
        _catalogReady && _dishes.TryGetValue(monId, out var dish) && dish.ConMon;

    private async void RetryCatalog_Click(object sender, RoutedEventArgs e) => await RefreshDishesAsync();

    private static string ResolveIcon(string? category)
    {
        if (string.IsNullOrWhiteSpace(category)) return "🍽";
        var cat = category.ToLowerInvariant();
        if (cat.Contains("lẩu") || cat.Contains("nướng")) return "🍲";
        if (cat.Contains("hải sản") || cat.Contains("tôm") || cat.Contains("cá") || cat.Contains("mực")) return "🦐";
        if (cat.Contains("khai vị") || cat.Contains("gỏi") || cat.Contains("rau")) return "🥗";
        if (cat.Contains("uống") || cat.Contains("bia") || cat.Contains("nước")) return "🍺";
        if (cat.Contains("bò") || cat.Contains("thịt") || cat.Contains("heo") || cat.Contains("gà")) return "🥩";
        return "🍽";
    }

    private void ApplyFilter()
    {
        var q = _dishes.Values.AsEnumerable();
        if (_currentCategory != "Tất cả")
            q = q.Where(x => string.Equals(x.DanhMuc, _currentCategory, StringComparison.OrdinalIgnoreCase));

        var search = TxtSearchDish.Text?.Trim() ?? string.Empty;
        if (!string.IsNullOrEmpty(search))
        {
            q = q.Where(x => x.TenMon.Contains(search, StringComparison.OrdinalIgnoreCase)
                             || x.MaMon.Contains(search, StringComparison.OrdinalIgnoreCase));
        }

        LstDishes.ItemsSource = q.ToList();
    }

    private void Category_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string cat)
        {
            _currentCategory = cat;
            ApplyFilter();
        }
    }

    private void SearchDish_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (IsLoaded) ApplyFilter();
    }

    private void PickDish_Click(object sender, RoutedEventArgs e)
    {
        if (!_isConfirming && sender is Button { Tag: MenuItemModel dish } && CanOrder(dish.MonID))
        {
            var existing = SelectedItems.FirstOrDefault(x => x.MonID == dish.MonID);
            if (existing != null)
            {
                existing.SoLuong++;
                UpdateSummary();
            }
            else
            {
                SelectedItems.Add(new OrderDetailItem
                {
                    MonID = dish.MonID,
                    MaMon = dish.MaMon,
                    TenMon = dish.TenMon,
                    DonGia = dish.DonGia,
                    SoLuong = 1
                });
            }
        }
    }

    private void IncreaseQty_Click(object sender, RoutedEventArgs e)
    {
        if (!_isConfirming && sender is Button { Tag: OrderDetailItem item } && CanOrder(item.MonID))
        {
            item.SoLuong++;
            UpdateSummary();
        }
    }

    private void DecreaseQty_Click(object sender, RoutedEventArgs e)
    {
        if (_isConfirming) return;

        if (sender is Button btn && btn.Tag is OrderDetailItem item)
        {
            if (item.SoLuong > 1)
            {
                item.SoLuong--;
                UpdateSummary();
            }
            else
            {
                SelectedItems.Remove(item);
            }
        }
    }

    private void RemoveItem_Click(object sender, RoutedEventArgs e)
    {
        if (_isConfirming) return;

        if (sender is Button btn && btn.Tag is OrderDetailItem item)
        {
            SelectedItems.Remove(item);
        }
    }

    private void UpdateSummary()
    {
        ButtonProgress.SetIsBusy(BtnConfirm, _isConfirming);
        TxtOrderNotes.IsEnabled = !_isConfirming;
        LstSelectedItems.IsEnabled = !_isConfirming;
        BtnCloseOrder.IsEnabled = !_isConfirming;
        BtnCancelOrder.IsEnabled = !_isConfirming;
        foreach (var item in SelectedItems)
            item.CanIncreaseQuantity = !_isConfirming && CanOrder(item.MonID);

        bool hasUnavailableSelection = _catalogReady && SelectedItems.Any(item => !CanOrder(item.MonID));
        TxtOrderStatus.Visibility = hasUnavailableSelection ? Visibility.Visible : Visibility.Collapsed;
        LstDishes.IsEnabled = _catalogReady && !_isConfirming;
        BtnConfirm.IsEnabled = _catalogReady && !_isConfirming && SelectedItems.Count > 0 && !hasUnavailableSelection;
        var totalQty = SelectedItems.Sum(x => x.SoLuong);
        var totalMoney = SelectedItems.Sum(x => x.ThanhTien);
        TxtTotalItems.Text = $"{totalQty} món";
        TxtTotalAmount.Text = $"{totalMoney:N0} đ";
        LstSelectedItems.Items.Refresh();
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        if (_isConfirming) return;
        DialogResult = false;
        Close();
    }

    private async void Confirm_Click(object sender, RoutedEventArgs e)
    {
        if (_isConfirming || !_catalogReady || SelectedItems.Count == 0) return;

        _isConfirming = true;
        try
        {
            if (!await RefreshDishesAsync() || SelectedItems.Count == 0 ||
                SelectedItems.Any(item => !CanOrder(item.MonID))) return;

            var note = TxtOrderNotes.Text.Trim();
            foreach (var item in SelectedItems)
            {
                if (string.IsNullOrWhiteSpace(item.GhiChu))
                    item.GhiChu = note;
            }

            if (!await _submitOrder(SelectedItems))
            {
                ShowCatalogStatus("Thông tin bàn đang được cập nhật. Vui lòng xác nhận lại sau khi tải xong.");
                return;
            }
            _isConfirming = false;
            DialogResult = true;
        }
        catch (Exception ex)
        {
            ShowCatalogStatus(ViewModelBase.GetRequestError(ex), canRetry: true);
        }
        finally
        {
            _isConfirming = false;
            if (!_closed) UpdateSummary();
        }
    }
}
