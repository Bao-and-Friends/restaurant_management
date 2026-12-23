using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using RestaurantModern.Models;
using RestaurantModern.Services;
using RestaurantModern.Styles;
using RestaurantModern.ViewModels.Common;

namespace RestaurantModern.Dialogs;

public partial class OrderModal : Window
{
    private readonly Func<Task<DishCatalogResult>> _loadDishes;
    private readonly Func<IEnumerable<OrderDetailItem>, Task<bool>> _submitOrder;
    private MenuCatalog _catalog = MenuCatalog.Empty;
    private int _currentCategoryId;
    private HwndSource? _windowSource;
    private bool _priceChanged;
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

        SourceInitialized += (_, _) =>
        {
            _windowSource = HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);
            _windowSource?.AddHook(HandleHorizontalWheel);
        };
        Loaded += async (_, _) => await RefreshDishesAsync();
        Closing += (_, args) => args.Cancel = _isConfirming;
        Closed += (_, _) =>
        {
            _closed = true;
            if (_windowSource is { IsDisposed: false })
                _windowSource.RemoveHook(HandleHorizontalWheel);
        };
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

        try
        {
            var result = await _loadDishes();
            if (_closed || _refreshAgain) return false;
            if (!result.IsSuccess)
            {
                ShowCatalogStatus(result.Message ?? "Không thể tải thực đơn.", canRetry: true);
                return false;
            }

            _catalog = new MenuCatalog(result.Dishes, result.Categories);
        }
        catch (Exception ex)
        {
            if (!_closed) ShowCatalogStatus(ViewModelBase.GetRequestError(ex), canRetry: true);
            return false;
        }

        _currentCategoryId = _catalog.FindFilter(_currentCategoryId).DanhMucID;
        LstCategories.ItemsSource = _catalog.Filters;
        LstCategories.SelectedValue = _currentCategoryId;

        // Chỉ cập nhật các phần đang chọn trong popup, không sửa giá món đã lên hóa đơn.
        foreach (var item in SelectedItems)
        {
            if (!_catalog.Dishes.TryGetValue(item.MonID, out var dish)) continue;
            _priceChanged |= item.DonGia != dish.DonGia;
            item.DonGia = dish.DonGia;
            item.TenMon = dish.TenMon;
        }

        _catalogReady = true;
        ApplyFilter();
        UpdateSummary();
        return true;
    }

    private void ShowCatalogStatus(string? message, bool canRetry = false)
    {
        TxtCatalogStatus.Text = message ?? string.Empty;
        CatalogStatus.Visibility = message is null ? Visibility.Collapsed : Visibility.Visible;
        BtnRetryCatalog.Visibility = canRetry ? Visibility.Visible : Visibility.Collapsed;
    }

    private bool CanOrder(int monId) =>
        _catalogReady && _catalog.Dishes.TryGetValue(monId, out var dish) && dish.ConMon;

    private async void RetryCatalog_Click(object sender, RoutedEventArgs e) => await RefreshDishesAsync();

    private void ApplyFilter()
    {
        LstDishes.ItemsSource = _catalog.Filter(_currentCategoryId, TxtSearchDish.Text)
            .Where(dish => dish.ConMon || dish.HetMon)
            .ToList();

        if (_catalogReady)
            ShowCatalogStatus(_priceChanged ? "Giá món đã thay đổi. Vui lòng kiểm tra tổng tiền trước khi xác nhận."
                : LstDishes.Items.Count == 0 ? "Không có món phù hợp." : null);
    }

    private void Category_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (LstCategories.SelectedValue is not int categoryId || categoryId == _currentCategoryId) return;

        _currentCategoryId = categoryId;
        LstCategories.ScrollIntoView(LstCategories.SelectedItem);
        if (TxtSearchDish.Text.Length == 0) ApplyFilter();
        else TxtSearchDish.Text = string.Empty;
    }

    private void CategoryScroll_ScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        // So với cả thanh để hai nút không tự chiếm chỗ khi các danh mục đã vừa.
        var overflow = CategoryScroll.ExtentWidth > CategoryBar.ActualWidth + 0.5;
        BtnCategoryLeft.Visibility = BtnCategoryRight.Visibility = overflow ? Visibility.Visible : Visibility.Collapsed;
        BtnCategoryLeft.IsEnabled = CategoryScroll.HorizontalOffset > 0.5;
        BtnCategoryRight.IsEnabled = CategoryScroll.HorizontalOffset < CategoryScroll.ScrollableWidth - 0.5;
    }

    private void ScrollCategories(double distance)
    {
        var target = Math.Clamp(CategoryScroll.HorizontalOffset + distance, 0, CategoryScroll.ScrollableWidth);
        CategoryScroll.ScrollToHorizontalOffset(target);
    }

    private void ScrollCategories_Click(object sender, RoutedEventArgs e) =>
        ScrollCategories(CategoryScroll.ViewportWidth * (sender == BtnCategoryLeft ? -0.75 : 0.75));

    private void CategoryBar_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (CategoryScroll.ScrollableWidth <= 0) return;
        ScrollCategories(-e.Delta);
        e.Handled = true;
    }

    // WPF không chuyển WM_MOUSEHWHEEL của touchpad/chuột ngang thành PreviewMouseWheel.
    private IntPtr HandleHorizontalWheel(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        const int WmMouseHWheel = 0x020E;
        if (message == WmMouseHWheel && CategoryBar.IsMouseOver && CategoryScroll.ScrollableWidth > 0)
        {
            var delta = unchecked((short)(wParam.ToInt64() >> 16));
            ScrollCategories(delta);
            handled = true;
        }
        return IntPtr.Zero;
    }

    private void SearchDish_TextChanged(object? sender, EventArgs e)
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
            _priceChanged = false;
            if (!await RefreshDishesAsync() || _priceChanged || SelectedItems.Count == 0 ||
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
