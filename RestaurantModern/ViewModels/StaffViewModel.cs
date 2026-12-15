using System.Collections.ObjectModel;
using RestaurantModern.Models;
using RestaurantModern.Services;
using RestaurantModern.ViewModels.Common;
using RestaurantShared.DTOs;

namespace RestaurantModern.ViewModels;

public class StaffViewModel : ViewModelBase
{
    private readonly IApiService _api;
    private readonly List<StaffItemModel> _allStaff = [];
    private string _selectedRole = "Tất cả";
    private string _searchText = string.Empty;
    private bool _showAddModal;
    private bool _isBusy;
    private bool _hasLoadedStaff;
    private bool _canRetry;
    private string _statusMessage = string.Empty;
    private bool _isStatusError;

    private string _newUsername = string.Empty;
    private string _newPassword = string.Empty;
    private string _newFullName = string.Empty;
    private string _newRole = "Phục vụ";
    private string _newGender = "Nam";
    private string _newPhone = string.Empty;
    private string _newEmail = string.Empty;
    private string _newAddress = string.Empty;

    public ObservableCollection<StaffItemModel> FilteredStaff { get; } = [];

    public bool IsManager => string.Equals(_api.CurrentStaff?.VaiTro?.Trim(), "Quản lý", StringComparison.OrdinalIgnoreCase);

    public string SelectedRole
    {
        get => _selectedRole;
        set { if (SetProperty(ref _selectedRole, value)) ApplyFilter(); }
    }

    public string SearchText
    {
        get => _searchText;
        set { if (SetProperty(ref _searchText, value)) ApplyFilter(); }
    }

    public bool ShowAddModal
    {
        get => _showAddModal;
        private set
        {
            if (SetProperty(ref _showAddModal, value))
                UpdateStatusBindings();
        }
    }

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (!SetProperty(ref _isBusy, value)) return;

            OnPropertyChanged(nameof(CanEditForm));
            LoadStaffCommand.RaiseCanExecuteChanged();
            OpenAddModalCommand.RaiseCanExecuteChanged();
            CloseAddModalCommand.RaiseCanExecuteChanged();
            SubmitAddStaffCommand.RaiseCanExecuteChanged();
        }
    }

    public bool CanEditForm => !IsBusy;

    public string StatusMessage => _statusMessage;
    public bool IsStatusError => _isStatusError;
    public bool ShowFormStatus => ShowAddModal && StatusMessage.Length > 0;
    public bool ShowPageStatus => !ShowAddModal && PageStatusMessage.Length > 0;
    public bool ShowRetry => !ShowAddModal && _canRetry;

    public string PageStatusMessage => StatusMessage.Length > 0 ? StatusMessage
        : !_hasLoadedStaff ? string.Empty
        : _allStaff.Count == 0 ? "Danh sách nhân viên đang trống."
        : FilteredStaff.Count == 0 ? "Không tìm thấy nhân viên phù hợp."
        : string.Empty;

    public string NewUsername { get => _newUsername; set => SetProperty(ref _newUsername, value); }
    public string NewPassword { get => _newPassword; set => SetProperty(ref _newPassword, value); }
    public string NewFullName { get => _newFullName; set => SetProperty(ref _newFullName, value); }
    public string NewRole { get => _newRole; set => SetProperty(ref _newRole, value); }
    public string NewGender { get => _newGender; set => SetProperty(ref _newGender, value); }
    public string NewPhone { get => _newPhone; set => SetProperty(ref _newPhone, value); }
    public string NewEmail { get => _newEmail; set => SetProperty(ref _newEmail, value); }
    public string NewAddress { get => _newAddress; set => SetProperty(ref _newAddress, value); }

    public RelayCommand FilterCommand { get; }
    public RelayCommand OpenAddModalCommand { get; }
    public RelayCommand CloseAddModalCommand { get; }
    public AsyncRelayCommand LoadStaffCommand { get; }
    public AsyncRelayCommand SubmitAddStaffCommand { get; }

    public StaffViewModel(IApiService api)
    {
        _api = api;

        FilterCommand = new RelayCommand(parameter =>
        {
            if (parameter is string role)
                SelectedRole = role;
        });
        LoadStaffCommand = new AsyncRelayCommand(_ => LoadStaffAsync(), _ => IsManager && !IsBusy && !ShowAddModal);
        OpenAddModalCommand = new RelayCommand(_ =>
        {
            SetStatus(string.Empty);
            ShowAddModal = true;
        }, _ => IsManager && _hasLoadedStaff && !IsBusy);
        CloseAddModalCommand = new RelayCommand(_ =>
        {
            NewPassword = string.Empty;
            SetStatus(string.Empty);
            ShowAddModal = false;
        }, _ => !IsBusy);
        SubmitAddStaffCommand = new AsyncRelayCommand(_ => SubmitAddStaffAsync(), _ => IsManager && ShowAddModal && !IsBusy);

        if (!IsManager)
            SetStatus("Chỉ tài khoản Quản lý có quyền quản lý nhân viên.", isError: true);
    }

    public async Task LoadStaffAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        SetStatus("Đang tải danh sách nhân viên…");

        try
        {
            var error = await RefreshStaffAsync();
            SetStatus(error ?? string.Empty, isError: error != null, canRetry: error != null);
        }
        catch (Exception ex)
        {
            SetStatus(GetRequestError(ex), isError: true, canRetry: true);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task SubmitAddStaffAsync()
    {
        if (IsBusy) return;

        var username = NewUsername.Trim();
        var fullName = NewFullName.Trim();
        var password = NewPassword;

        if (string.IsNullOrWhiteSpace(fullName))
        {
            SetStatus("Vui lòng nhập họ và tên nhân viên.", isError: true);
            return;
        }

        if (string.IsNullOrWhiteSpace(username))
        {
            SetStatus("Vui lòng nhập tên đăng nhập.", isError: true);
            return;
        }

        if (string.IsNullOrWhiteSpace(password) || password.Length < 6)
        {
            SetStatus("Mật khẩu khởi tạo phải có tối thiểu 6 ký tự.", isError: true);
            return;
        }

        var email = string.IsNullOrWhiteSpace(NewEmail) ? null : NewEmail.Trim();
        var phone = string.IsNullOrWhiteSpace(NewPhone) ? null : NewPhone.Trim();
        var address = string.IsNullOrWhiteSpace(NewAddress) ? null : NewAddress.Trim();

        var request = new RegisterAccountRequest(
            username,
            password,
            fullName,
            NewRole,
            NewGender,
            NgaySinh: null,
            SoDienThoai: phone,
            Email: email,
            DiaChi: address);

        IsBusy = true;
        SetStatus("Đang tạo nhân viên và tài khoản…");

        try
        {
            var response = await _api.RegisterStaffAsync(request);
            if (!response.IsSuccess)
            {
                SetStatus(response.Message ?? "Máy chủ chưa xác nhận việc tạo tài khoản.", isError: true);
                return;
            }

            NewFullName = string.Empty;
            NewUsername = string.Empty;
            NewPassword = string.Empty;
            NewRole = "Phục vụ";
            NewGender = "Nam";
            NewPhone = string.Empty;
            NewEmail = string.Empty;
            NewAddress = string.Empty;
            ShowAddModal = false;

            SetStatus("Đã tạo nhân viên và tài khoản. Đang tải lại danh sách…");
            var error = await RefreshStaffAsync();
            if (error != null)
            {
                SetStatus($"Đã tạo nhân viên và tài khoản. Tải lại danh sách thất bại. {error}", isError: true, canRetry: true);
                return;
            }

            SetStatus("Đã tạo nhân viên và tài khoản.");
        }
        catch (Exception ex)
        {
            SetStatus(GetRequestError(ex), isError: true, canRetry: !ShowAddModal);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task<string?> RefreshStaffAsync()
    {
        try
        {
            var staff = await _api.GetStaffAsync();
            _allStaff.Clear();
            _allStaff.AddRange(staff.Select(item => new StaffItemModel
            {
                MaNV = item.MaNV,
                HoTen = item.HoTen,
                VaiTro = item.VaiTro,
                SoDienThoai = string.IsNullOrWhiteSpace(item.SoDienThoai) ? "—" : item.SoDienThoai,
                Email = string.IsNullOrWhiteSpace(item.Email) ? "—" : item.Email,
                TrangThai = string.IsNullOrWhiteSpace(item.TrangThai) ? "Đang làm" : item.TrangThai
            }));
            _hasLoadedStaff = true;
            ApplyFilter();
            return null;
        }
        catch (InvalidOperationException ex)
        {
            _hasLoadedStaff = false;
            _allStaff.Clear();
            ApplyFilter();
            return ex.Message;
        }
    }

    private void SetStatus(string message, bool isError = false, bool canRetry = false)
    {
        _statusMessage = message;
        _isStatusError = isError;
        _canRetry = canRetry;
        OnPropertyChanged(nameof(StatusMessage));
        OnPropertyChanged(nameof(IsStatusError));
        UpdateStatusBindings();
    }

    private void UpdateStatusBindings()
    {
        OnPropertyChanged(nameof(PageStatusMessage));
        OnPropertyChanged(nameof(ShowPageStatus));
        OnPropertyChanged(nameof(ShowFormStatus));
        OnPropertyChanged(nameof(ShowRetry));
    }

    private void ApplyFilter()
    {
        FilteredStaff.Clear();
        var staff = _allStaff.AsEnumerable();
        if (SelectedRole != "Tất cả")
            staff = staff.Where(item => item.VaiTro.Equals(SelectedRole, StringComparison.OrdinalIgnoreCase));

        var search = SearchText.Trim();
        if (search.Length > 0)
        {
            staff = staff.Where(item => item.HoTen.Contains(search, StringComparison.OrdinalIgnoreCase)
                || item.MaNV.Contains(search, StringComparison.OrdinalIgnoreCase));
        }

        foreach (var item in staff)
            FilteredStaff.Add(item);

        OnPropertyChanged(nameof(PageStatusMessage));
        OnPropertyChanged(nameof(ShowPageStatus));
    }
}
