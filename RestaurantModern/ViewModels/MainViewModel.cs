using System.Collections.ObjectModel;
using System.Windows;
using RestaurantModern.Models;
using RestaurantModern.Services;
using RestaurantModern.ViewModels.Common;
using RestaurantShared.DTOs;

namespace RestaurantModern.ViewModels;

public class MainViewModel : ViewModelBase, IDisposable
{
    private readonly IApiService _api;
    private readonly Action _onLogout;
    private bool _disposed;

    private ViewModelBase _currentViewModel;
    private NavigationItem? _selectedNavItem;
    private string _activePageTitle = "Tổng quan hoạt động";
    private string _activePageSubtitle = "Tình hình nhà hàng theo vai trò hiện tại.";

    public ObservableCollection<NavigationItem> NavItems { get; } = [];

    public ViewModelBase CurrentViewModel
    {
        get => _currentViewModel;
        set => SetProperty(ref _currentViewModel, value);
    }

    public NavigationItem? SelectedNavItem
    {
        get => _selectedNavItem;
        set
        {
            if (SetProperty(ref _selectedNavItem, value) && value != null)
            {
                Navigate(value.Tag, null);
            }
        }
    }

    public string ActivePageTitle
    {
        get => _activePageTitle;
        set => SetProperty(ref _activePageTitle, value);
    }

    public string ActivePageSubtitle
    {
        get => _activePageSubtitle;
        set => SetProperty(ref _activePageSubtitle, value);
    }

    public string CurrentStaffName => _api.CurrentStaff?.HoTen ?? "Trần Quốc Huy";
    public string CurrentStaffRole => _api.CurrentStaff?.VaiTro ?? "Quản lý";
    public string CurrentStaffCode => _api.CurrentStaff?.MaNV ?? "NV001";
    public bool IsRealtimeConnected => _api.IsRealtimeConnected;
    public bool IsManager => CurrentStaffRole.Trim().Equals("Quản lý", StringComparison.OrdinalIgnoreCase);
    public bool IsCashier => CurrentStaffRole.Trim().Equals("Thu ngân", StringComparison.OrdinalIgnoreCase);

    private bool IsNavTagAllowed(string tag)
    {
        return tag.ToLowerInvariant() switch
        {
            "home" or "tables" or "table-detail" or "menu" or "shifts" or "chat" or "profile" => true,
            "payment" or "invoices" or "promo" or "reports" => IsManager || IsCashier,
            "stock" or "staff" or "logs" => IsManager,
            _ => IsManager
        };
    }

    public RelayCommand LogoutCommand { get; }
    public RelayCommand NavigateCommand { get; }

    public MainViewModel(IApiService api, Action onLogout)
    {
        _api = api;
        _onLogout = onLogout;

        LogoutCommand = new RelayCommand(() =>
        {
            Dispose();
            _api.Logout();
            _onLogout();
        });

        NavigateCommand = new RelayCommand(p =>
        {
            if (p is string tag) Navigate(tag, null);
        });

        _api.TableStatusChanged += OnTableStatusChanged;
        _api.BillOrderUpdated += OnBillOrderUpdated;
        _api.DishCatalogChanged += OnDishCatalogChanged;
        _api.NewAccountCreated += OnNewAccountCreated;
        _api.StaffUpdated += OnStaffUpdated;
        _api.ChatMessageReceived += OnChatMessageReceived;
        _api.ChatPresenceChanged += OnChatPresenceChanged;
        _api.RealtimeConnectionChanged += OnRealtimeConnectionChanged;
        _api.CurrentStaffUpdated += OnCurrentStaffUpdated;
        _api.SessionExpired += OnSessionExpired;

        InitNavigation();

        // Default to Overview
        _currentViewModel = new OverviewViewModel(_api, Navigate);
        _selectedNavItem = NavItems.FirstOrDefault(x => x.Tag == "home");
    }

    private void OnTableStatusChanged(TableStatusNotification notification)
    {
        Application.Current?.Dispatcher.InvokeAsync(async () =>
        {
            if (CurrentViewModel is OverviewViewModel overview)
                await overview.LoadDataAsync();
            else if (CurrentViewModel is TableManagementViewModel tables)
                await tables.LoadTablesAsync();
            else if (CurrentViewModel is TableDetailViewModel detail && detail.Table.BanID == notification.BanID)
                await detail.LoadSessionAsync();
            else if (CurrentViewModel is PaymentViewModel payment)
                await payment.LoadInvoicesAsync(null);
        });
    }

    private void OnBillOrderUpdated(BillOrderUpdatedNotification notification)
    {
        Application.Current?.Dispatcher.InvokeAsync(async () =>
        {
            if (CurrentViewModel is OverviewViewModel overview)
                await overview.LoadDataAsync();
            else if (CurrentViewModel is TableManagementViewModel tables)
                await tables.LoadTablesAsync();
            else if (CurrentViewModel is TableDetailViewModel detail && detail.Table.BanID == notification.BanID)
                await detail.LoadSessionAsync();
            else if (CurrentViewModel is PaymentViewModel payment)
                await payment.LoadInvoicesAsync(null);
            else if (CurrentViewModel is InvoiceViewModel invoices)
                await invoices.LoadInvoicesAsync();
            else if (CurrentViewModel is RevenueStatsViewModel stats)
                await stats.LoadStatsAsync();
        });
    }

    private void OnDishCatalogChanged()
    {
        Application.Current?.Dispatcher.InvokeAsync(async () =>
        {
            if (CurrentViewModel is MenuViewModel menu)
                await menu.LoadMenuAsync();
            else if (CurrentViewModel is TableDetailViewModel detail)
                await detail.LoadSessionAsync();
        });
    }

    private void OnNewAccountCreated(NewAccountNotification notification) => OnStaffUpdated();

    private void OnStaffUpdated()
    {
        Application.Current?.Dispatcher.InvokeAsync(async () =>
        {
            if (CurrentViewModel is StaffViewModel staff && staff.IsManager)
                await staff.OnDirectoryChangedAsync();
        });
    }

    private void OnChatMessageReceived(ChatMessageNotification notification)
    {
        Application.Current?.Dispatcher.InvokeAsync(() =>
        {
            if (!_disposed && CurrentViewModel is ChatViewModel chat)
                chat.ReceiveRealtimeMessage(notification);
        });
    }

    private void OnChatPresenceChanged(ChatPresenceNotification notification)
    {
        Application.Current?.Dispatcher.InvokeAsync(() =>
        {
            if (!_disposed && CurrentViewModel is ChatViewModel chat)
                chat.ReceivePresence(notification);
        });
    }

    private void OnRealtimeConnectionChanged(bool connected)
    {
        Application.Current?.Dispatcher.InvokeAsync(() =>
        {
            if (_disposed) return;
            OnPropertyChanged(nameof(IsRealtimeConnected));
            if (CurrentViewModel is ChatViewModel chat)
                chat.OnRealtimeConnectionChanged(connected);
        });
    }

    private void OnCurrentStaffUpdated()
    {
        Application.Current?.Dispatcher.InvokeAsync(() =>
        {
            OnPropertyChanged(nameof(CurrentStaffName));
            OnPropertyChanged(nameof(CurrentStaffRole));
            OnPropertyChanged(nameof(CurrentStaffCode));
            OnPropertyChanged(nameof(IsManager));
        });
    }

    private void OnSessionExpired(string message)
    {
        Application.Current?.Dispatcher.InvokeAsync(() =>
        {
            if (_disposed) return;
            Dispose();
            _api.Logout();
            MessageBox.Show(message, "Phiên đăng nhập hết hạn", MessageBoxButton.OK, MessageBoxImage.Warning);
            _onLogout();
        });
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _api.TableStatusChanged -= OnTableStatusChanged;
        _api.BillOrderUpdated -= OnBillOrderUpdated;
        _api.DishCatalogChanged -= OnDishCatalogChanged;
        _api.NewAccountCreated -= OnNewAccountCreated;
        _api.StaffUpdated -= OnStaffUpdated;
        _api.ChatMessageReceived -= OnChatMessageReceived;
        _api.ChatPresenceChanged -= OnChatPresenceChanged;
        _api.RealtimeConnectionChanged -= OnRealtimeConnectionChanged;
        _api.CurrentStaffUpdated -= OnCurrentStaffUpdated;
        _api.SessionExpired -= OnSessionExpired;
        GC.SuppressFinalize(this);
    }

    private void InitNavigation()
    {
        var allItems = new List<NavigationItem>
        {
            new() { Tag = "home", Title = "Tổng quan", Icon = "🏠", Subtitle = "Tình hình nhà hàng tổng quan" },
            new() { Tag = "tables", Title = "Quản lý bàn", Icon = "🪑", Subtitle = "Theo dõi trạng thái bàn theo thời gian thực" },
            new() { Tag = "payment", Title = "Thanh toán", Icon = "💳", Subtitle = "Thanh toán hóa đơn bàn đang dùng" },
            new() { Tag = "invoices", Title = "Hóa đơn", Icon = "📄", Subtitle = "Lịch sử hóa đơn và chứng từ thanh toán" },
            new() { Tag = "menu", Title = "Thực đơn", Icon = "🍲", Subtitle = "Danh sách món ăn và giá bán" },
            new() { Tag = "stock", Title = "Quản lý kho", Icon = "📦", Subtitle = "Tồn kho nguyên vật liệu và cảnh báo" },
            new() { Tag = "staff", Title = "Nhân viên", Icon = "👥", Subtitle = "Danh sách nhân sự và tài khoản" },
            new() { Tag = "shifts", Title = "Ca làm việc", Icon = "⏱", Subtitle = "Phân chia ca trực nhân viên" },
            new() { Tag = "promo", Title = "Khuyến mãi", Icon = "🎁", Subtitle = "Chương trình ưu đãi và giảm giá" },
            new() { Tag = "reports", Title = "Thống kê", Icon = "📊", Subtitle = "Báo cáo doanh thu & hóa đơn" },
            new() { Tag = "chat", Title = "Chat nội bộ", Icon = "💬", Subtitle = "Trao đổi công việc giữa các nhân viên" },
            new() { Tag = "logs", Title = "Nhật ký", Icon = "📋", Subtitle = "Lịch sử hoạt động hệ thống" },
            new() { Tag = "profile", Title = "Hồ sơ", Icon = "👤", Subtitle = "Thông tin cá nhân & đổi mật khẩu" }
        };

        NavItems.Clear();
        foreach (var item in allItems.Where(i => IsNavTagAllowed(i.Tag)))
            NavItems.Add(item);
    }

    public void Navigate(string tag, object? parameter)
    {
        if (!IsNavTagAllowed(tag))
        {
            if (tag.Equals("payment", StringComparison.OrdinalIgnoreCase) && parameter is TableItem tableItem)
            {
                MessageBox.Show(
                    $"{tableItem.TenBan} đã sẵn sàng thanh toán.\nVai trò '{CurrentStaffRole}' không có quyền thu tiền trực tiếp; vui lòng báo Thu ngân xử lý tại quầy.",
                    "Yêu cầu thanh toán",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            else
            {
                MessageBox.Show(
                    $"Vai trò '{CurrentStaffRole}' không có quyền truy cập chức năng này.",
                    "Phân quyền truy cập",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
            return;
        }

        switch (tag.ToLower())
        {
            case "home":
                ActivePageTitle = "Tổng quan hoạt động";
                ActivePageSubtitle = "Tình hình nhà hàng theo vai trò hiện tại.";
                CurrentViewModel = new OverviewViewModel(_api, Navigate);
                break;
            case "tables":
                ActivePageTitle = "Quản lý bàn";
                ActivePageSubtitle = "Theo dõi trạng thái bàn theo thời gian thực.";
                CurrentViewModel = new TableManagementViewModel(_api, Navigate);
                break;
            case "table-detail":
                if (parameter is TableItem table)
                {
                    ActivePageTitle = $"Chi tiết bàn • {table.TenBan}";
                    ActivePageSubtitle = "Các thao tác được gắn với phiên phục vụ hiện tại.";
                    CurrentViewModel = new TableDetailViewModel(table, _api, Navigate);
                }
                break;
            case "payment":
                ActivePageTitle = "Thanh toán";
                ActivePageSubtitle = "Xử lý thanh toán tiền mặt & chuyển khoản VietQR.";
                CurrentViewModel = new PaymentViewModel(_api, Navigate, parameter as TableItem);
                break;
            case "invoices":
                ActivePageTitle = "Quản lý hóa đơn";
                ActivePageSubtitle = "Lịch sử hóa đơn, chứng từ thanh toán và xuất hóa đơn.";
                CurrentViewModel = new InvoiceViewModel(_api, Navigate);
                break;
            case "menu":
                ActivePageTitle = "Quản lý thực đơn";
                ActivePageSubtitle = "Danh mục các món ăn, đồ uống và tình trạng phục vụ.";
                CurrentViewModel = new MenuViewModel(_api);
                break;
            case "stock":
                ActivePageTitle = "Quản lý kho";
                ActivePageSubtitle = "Theo dõi tồn kho thực phẩm, nước giải khát và cảnh báo định mức.";
                CurrentViewModel = new StockViewModel(_api);
                break;
            case "staff":
                ActivePageTitle = "Nhân viên";
                ActivePageSubtitle = "Quản lý danh sách nhân sự, phân quyền và cấp tài khoản.";
                CurrentViewModel = new StaffViewModel(_api);
                break;
            case "shifts":
                ActivePageTitle = "Ca làm việc";
                ActivePageSubtitle = "Phân công ca trực cho nhân viên các bộ phận.";
                CurrentViewModel = new ShiftsViewModel();
                break;
            case "promo":
                ActivePageTitle = "Chương trình khuyến mãi";
                ActivePageSubtitle = "Theo dõi chương trình ưu đãi, mã giảm giá và áp dụng cho khách.";
                CurrentViewModel = new PromoViewModel();
                break;
            case "reports":
                ActivePageTitle = "Thống kê doanh thu";
                ActivePageSubtitle = "Báo cáo doanh thu, sản lượng bán hàng và hiệu suất ca trực.";
                CurrentViewModel = new RevenueStatsViewModel(_api);
                break;
            case "chat":
                ActivePageTitle = "Chat nội bộ";
                ActivePageSubtitle = "Trao đổi công việc giữa các nhân viên trong nhà hàng.";
                CurrentViewModel = new ChatViewModel(_api);
                break;
            case "logs":
                ActivePageTitle = "Nhật ký hoạt động";
                ActivePageSubtitle = "Lịch sử thao tác người dùng và kiểm toán hệ thống.";
                CurrentViewModel = new LogsViewModel();
                break;
            case "profile":
                ActivePageTitle = "Hồ sơ";
                ActivePageSubtitle = "Thông tin tài khoản nhân viên và đổi mật khẩu bảo mật.";
                CurrentViewModel = new ProfileViewModel(_api);
                break;
        }

        var navMatch = NavItems.FirstOrDefault(x => x.Tag.Equals(tag, StringComparison.OrdinalIgnoreCase));
        if (navMatch != null && _selectedNavItem != navMatch)
        {
            _selectedNavItem = navMatch;
            OnPropertyChanged(nameof(SelectedNavItem));
        }
    }
}
