using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using RestaurantModern.Models;
using RestaurantModern.ViewModels;
using RestaurantShared.DTOs;
using RestaurantModern.Services;
using RestaurantModern.Styles;
using RestaurantModern.ViewModels.Common;

namespace RestaurantModern.Dialogs;

public partial class OrderModal : Window
{
    private readonly Func<Task<DishCatalogResult>> _loadDishes;
    private readonly Func<IEnumerable<OrderDetailItem>, Task<bool>>? _submitOrder;
    private readonly TakeawayViewModel? _takeaway;
    private readonly Guid _requestId = Guid.NewGuid();
    private MenuCatalog _catalog = MenuCatalog.Empty;
    private int _currentCategoryId;
    private HwndSource? _windowSource;
    private bool _priceChanged;
    private Task<bool>? _catalogRefresh;
    private bool _refreshAgain;
    private bool _catalogReady;
    private bool _isConfirming;
    private bool _closed;
    private readonly Dictionary<OrderDetailItem, string> _quantityErrors = [];

    public ObservableCollection<OrderDetailItem> SelectedItems { get; } = [];

    public OrderModal(string tableName, Func<Task<DishCatalogResult>> loadDishes,
                      Func<IEnumerable<OrderDetailItem>, Task<bool>> submitOrder) : this(loadDishes)
    {
        _submitOrder = submitOrder;
        TxtModalTitle.Text = $"Gọi món · {tableName}";
    }

    public OrderModal(TakeawayViewModel board) : this(board.GetDishesAsync)
    {
        _takeaway = board;
        Title = TxtModalTitle.Text = "Tạo đơn mang về";
        TxtSubtitle.Text = "Chọn món và điền thông tin nhận món nếu có.";
        BtnConfirm.Content = "Tạo đơn";
        ButtonProgress.SetBusyText(BtnConfirm, "Đang tạo đơn…");
        TotalLabel.Text = "Phải thu";
        TxtOrderNotes.MaxLength = 100;
        PickupFields.Visibility = PickupSummary.Visibility = Visibility.Visible;
        Packaging.Content = $"Thêm phí đóng gói · {CreateTakeawayRequest.PackagingFee:N0} đ";
        Packaging.Checked += (_, _) => UpdateSummary();
        Packaging.Unchecked += (_, _) => UpdateSummary();
        board.PropertyChanged += BoardChanged;
        board.CatalogChanged += OnDishCatalogChanged;
        Closed += (_, _) =>
        {
            board.PropertyChanged -= BoardChanged;
            board.CatalogChanged -= OnDishCatalogChanged;
        };
    }

    private void BoardChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(TakeawayViewModel.VatRate)) UpdateSummary();
    }

    private OrderModal(Func<Task<DishCatalogResult>> loadDishes)
    {
        _loadDishes = loadDishes;
        InitializeComponent();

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
        _catalogReady && _catalog.Dishes.TryGetValue(monId, out var dish) && dish.CanPick &&
        !SelectedItems.Any(i => i.MonID == monId && i.SoLuong == int.MaxValue);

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
                _quantityErrors.Remove(existing);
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

    private void Quantity_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        e.Handled = true;
        CommitQuantity((TextBox)sender);
    }

    private void Quantity_LostFocus(object sender, KeyboardFocusChangedEventArgs e)
        => CommitQuantity((TextBox)sender);

    private void Quantity_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (sender is not TextBox { IsKeyboardFocused: true, DataContext: OrderDetailItem item } box ||
            _isConfirming || !_catalogReady || !SelectedItems.Contains(item)) return;
        var error = _catalog.ValidateQuantity(SelectedItems, item, box.Text, out _);
        SetQuantityError(item, error);
        UpdateConfirmation();
    }

    private void SetQuantityError(OrderDetailItem item, string? error)
    {
        if (error == null) _quantityErrors.Remove(item);
        else _quantityErrors[item] = $"{item.TenMon}: {error}";
    }

    private void CommitQuantity(TextBox box)
    {
        if (_isConfirming || _closed || box.DataContext is not OrderDetailItem item ||
            !SelectedItems.Contains(item)) return;
        var error = _catalog.ValidateQuantity(SelectedItems, item, box.Text, out var quantity);
        SetQuantityError(item, error);
        if (error != null)
        {
            if (box.IsKeyboardFocused) box.SelectAll();
            UpdateConfirmation();
            return;
        }
        if (quantity == 0) { SelectedItems.Remove(item); return; }
        var changed = item.SoLuong != quantity;
        item.SoLuong = quantity;
        box.GetBindingExpression(TextBox.TextProperty)?.UpdateTarget();
        if (changed) UpdateSummary();
        else UpdateConfirmation();
    }

    private void IncreaseQty_Click(object sender, RoutedEventArgs e)
    {
        if (!_isConfirming && sender is Button { Tag: OrderDetailItem item } && CanOrder(item.MonID))
        {
            _quantityErrors.Remove(item);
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
                _quantityErrors.Remove(item);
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

    private void UpdateConfirmation()
    {
        foreach (var removed in _quantityErrors.Keys.Where(i => !SelectedItems.Contains(i)).ToArray())
            _quantityErrors.Remove(removed);
        QtyError.Text = _quantityErrors.Values.FirstOrDefault() ?? "";
        QtyError.Visibility = _quantityErrors.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        BtnConfirm.IsEnabled = _catalogReady && !_isConfirming && SelectedItems.Count > 0
            && TxtOrderStatus.Visibility != Visibility.Visible && _quantityErrors.Count == 0;
    }

    private void UpdateSummary()
    {
        ButtonProgress.SetIsBusy(BtnConfirm, _isConfirming);
        TxtOrderNotes.IsEnabled = !_isConfirming;
        LstSelectedItems.IsEnabled = !_isConfirming;
        BtnCloseOrder.IsEnabled = !_isConfirming;
        BtnCancelOrder.IsEnabled = !_isConfirming;
        var valid = _catalog.UpdateAvailability(SelectedItems);
        LstDishes.Items.Refresh();
        foreach (var item in SelectedItems)
            item.CanIncreaseQuantity = !_isConfirming && CanOrder(item.MonID);

        bool hasUnavailableSelection = _catalogReady && !valid;
        TxtOrderStatus.Visibility = hasUnavailableSelection ? Visibility.Visible : Visibility.Collapsed;
        LstDishes.IsEnabled = _catalogReady && !_isConfirming;
        UpdateConfirmation();
        var totalQty = SelectedItems.Sum(x => (long)x.SoLuong);
        var totalMoney = SelectedItems.Sum(x => x.ThanhTien);
        TxtTotalItems.Text = $"{totalQty} món";
        if (_takeaway != null)
        {
            PickupFields.IsEnabled = Packaging.IsEnabled = !_isConfirming;
            FoodAmount.Text = $"{totalMoney:N0} đ";
            var quote = Quote(totalMoney);
            VatLabel.Text = $"VAT ({_takeaway.VatRate * 100:0.##}%)";
            VatAmount.Text = $"{quote.Tax:N0} đ";
            totalMoney = quote.Total;
        }
        TxtTotalAmount.Text = $"{totalMoney:N0} đ";
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        if (_isConfirming) return;
        DialogResult = false;
        Close();
    }

    private VatQuote Quote(decimal amount) => VatQuote.Calculate(
        amount + (Packaging.IsChecked == true ? CreateTakeawayRequest.PackagingFee : 0), 0, _takeaway!.VatRate);

    private async void Confirm_Click(object sender, RoutedEventArgs e)
    {
        if (_isConfirming || !_catalogReady || SelectedItems.Count == 0 || _quantityErrors.Count != 0) return;

        CreateTakeawayRequest? draft = null;
        if (_takeaway != null)
        {
            draft = new(_requestId, CustomerName.Text, Phone.Text, TxtOrderNotes.Text, Packaging.IsChecked == true,
                SelectedItems.Select(i => new OrderItemRequest(i.MonID, i.SoLuong)).ToList(),
                Quote(SelectedItems.Sum(i => i.ThanhTien)).Total);
            if (draft.Validate() is string error)
            {
                ShowCatalogStatus(error);
                return;
            }
        }

        _isConfirming = true;
        try
        {
            _priceChanged = false;
            if (!await RefreshDishesAsync() || _priceChanged || SelectedItems.Count == 0 ||
                !_catalog.UpdateAvailability(SelectedItems)) return;

            if (_takeaway != null && draft != null)
            {
                if (draft.TongDuKien != Quote(SelectedItems.Sum(i => i.ThanhTien)).Total)
                {
                    ShowCatalogStatus("Tổng tiền đã thay đổi. Vui lòng kiểm tra lại.");
                    return;
                }
                var response = await _takeaway.CreateAsync(draft);
                if (!response.IsSuccess)
                {
                    await RefreshDishesAsync();
                    ShowCatalogStatus(response.Message ?? "Chưa xác nhận được đơn mang về.");
                    return;
                }
                _isConfirming = false;
                DialogResult = true;
                return;
            }

            var note = TxtOrderNotes.Text.Trim();
            foreach (var item in SelectedItems)
            {
                if (string.IsNullOrWhiteSpace(item.GhiChu))
                    item.GhiChu = note;
            }

            if (!await _submitOrder!(SelectedItems))
            {
                await RefreshDishesAsync();
                ShowCatalogStatus("Chưa xác nhận thêm món. Hãy kiểm tra hóa đơn và tồn kho trước khi thử lại.");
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
