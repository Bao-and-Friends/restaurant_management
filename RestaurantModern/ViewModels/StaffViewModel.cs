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
    private StaffEditModel? _editingStaff;
    private bool _refreshPending;
    private bool _invalidBirthDate;
    private bool _isBusy;
    private bool _hasLoadedStaff;
    private bool _canRetry;
    private string _statusMessage = string.Empty;
    private bool _isStatusError;

    private string _newUsername = string.Empty;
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

    public StaffEditModel? EditingStaff
    {
        get => _editingStaff;
        private set
        {
            if (!SetProperty(ref _editingStaff, value)) return;
            OnPropertyChanged(nameof(ShowEditModal));
            OnPropertyChanged(nameof(EditingSelf));
            OnPropertyChanged(nameof(CanChangeAccess));
            UpdateStatusBindings();
        }
    }

    public bool ShowEditModal => EditingStaff != null;
    public bool CanUseDirectory => !ShowAddModal && !ShowEditModal;
    public bool EditingSelf => EditingStaff != null &&
        string.Equals(EditingStaff.Item.MaNV, _api.CurrentStaff?.MaNV, StringComparison.OrdinalIgnoreCase);
    public bool CanChangeAccess => ShowEditModal && !EditingSelf;

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (!SetProperty(ref _isBusy, value)) return;

            OnPropertyChanged(nameof(CanEditForm));
            LoadStaffCommand.RaiseCanExecuteChanged();
            OpenAddModalCommand.RaiseCanExecuteChanged();
            CloseModalCommand.RaiseCanExecuteChanged();
            SaveEditCommand.RaiseCanExecuteChanged();
            SubmitAddStaffCommand.RaiseCanExecuteChanged();
        }
    }

    public bool CanEditForm => !IsBusy;

    public string StatusMessage => _statusMessage;
    public bool IsStatusError => _isStatusError;
    public bool ShowFormStatus => !CanUseDirectory && StatusMessage.Length > 0;
    public bool ShowPageStatus => CanUseDirectory && PageStatusMessage.Length > 0;
    public bool ShowRetry => CanUseDirectory && _canRetry;

    public string PageStatusMessage => StatusMessage.Length > 0 ? StatusMessage
        : !_hasLoadedStaff ? string.Empty
        : _allStaff.Count == 0 ? "Danh sách nhân viên đang trống."
        : FilteredStaff.Count == 0 ? "Không tìm thấy nhân viên phù hợp."
        : string.Empty;

    public string NewUsername { get => _newUsername; set => SetProperty(ref _newUsername, value); }
    public string NewFullName { get => _newFullName; set => SetProperty(ref _newFullName, value); }
    public string NewRole { get => _newRole; set => SetProperty(ref _newRole, value); }
    public string NewGender { get => _newGender; set => SetProperty(ref _newGender, value); }
    public string NewPhone { get => _newPhone; set => SetProperty(ref _newPhone, value); }
    public string NewEmail { get => _newEmail; set => SetProperty(ref _newEmail, value); }
    public string NewAddress { get => _newAddress; set => SetProperty(ref _newAddress, value); }

    public RelayCommand FilterCommand { get; }
    public RelayCommand OpenAddModalCommand { get; }
    public RelayCommand OpenEditModalCommand { get; }
    public AsyncRelayCommand CloseModalCommand { get; }
    public AsyncRelayCommand SaveEditCommand { get; }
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
        LoadStaffCommand = new AsyncRelayCommand(LoadStaffAsync, () => IsManager && !IsBusy && CanUseDirectory);
        OpenAddModalCommand = new RelayCommand(_ =>
        {
            SetStatus(string.Empty);
            ShowAddModal = true;
        }, _ => IsManager && _hasLoadedStaff && !IsBusy && CanUseDirectory);
        OpenEditModalCommand = new RelayCommand(p =>
        {
            SetStatus(string.Empty);
            _invalidBirthDate = false;
            EditingStaff = new StaffEditModel((StaffItemModel)p!);
        }, p => IsManager && CanUseDirectory && !IsBusy && p is StaffItemModel item && _allStaff.Contains(item));
        CloseModalCommand = new AsyncRelayCommand(async () =>
        {
            SetStatus(string.Empty);
            ShowAddModal = false;
            EditingStaff = null;
            if (_refreshPending) await LoadStaffAsync();
        }, () => !IsBusy && !CanUseDirectory);
        SaveEditCommand = new AsyncRelayCommand(SaveEditAsync, () => IsManager && ShowEditModal && !IsBusy);
        SubmitAddStaffCommand = new AsyncRelayCommand(p => SubmitAddStaffAsync(p as IPasswordInput), _ => IsManager && ShowAddModal && !IsBusy);

        if (!IsManager)
            SetStatus("Chỉ tài khoản Quản lý có quyền quản lý nhân viên.", isError: true);
    }

    public Task OnDirectoryChangedAsync()
    {
        // Không để SignalR làm mất bản nháp hoặc thông báo lỗi đang hiển thị.
        _refreshPending = true;
        return LoadStaffAsync();
    }

    public async Task LoadStaffAsync()
    {
        if (IsBusy || !IsManager || !CanUseDirectory) return;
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
            if (_refreshPending) await LoadStaffAsync();
        }
    }

    public void ReportInvalidBirthDate()
    {
        _invalidBirthDate = true;
        SetStatus("Ngày sinh không hợp lệ. Vui lòng kiểm tra lại ngày/tháng/năm.", isError: true);
    }

    public void BirthDateChanged() => _invalidBirthDate = false;

    private async Task SaveEditAsync()
    {
        if (IsBusy || EditingStaff is not { } draft) return;
        if (_invalidBirthDate)
        {
            // DatePicker đã khôi phục ngày cũ. Không lưu ngay ở lần bấm gây mất focus.
            _invalidBirthDate = false;
            return;
        }
        var changes = draft.ToData();
        if (changes.ValidationError() is string validationError)
        {
            SetStatus(validationError, isError: true);
            return;
        }
        var original = draft.Item.Details;
        if (EditingSelf && (original.VaiTro != changes.VaiTro || original.TrangThai != changes.TrangThai))
        {
            SetStatus("Bạn không thể tự đổi vai trò hoặc trạng thái làm việc của mình.", isError: true);
            return;
        }

        IsBusy = true;
        SetStatus(string.Empty);
        try
        {
            var result = await _api.UpdateStaffAsync(draft.Item.NhanVienID, new UpdateStaffRequest(original, changes));
            if (!result.IsSuccess)
            {
                _refreshPending = true;
                SetStatus(result.Message ?? "Máy chủ chưa xác nhận cập nhật.", isError: true);
                return;
            }

            EditingStaff = null;
            var error = await RefreshStaffAsync();
            var message = $"Đã cập nhật nhân viên {draft.Item.MaNV}.";
            SetStatus(error == null ? message : $"{message} Tải lại danh sách thất bại. {error}",
                isError: error != null, canRetry: error != null);
        }
        catch (Exception ex)
        {
            _refreshPending = ShowEditModal;
            SetStatus(ShowEditModal ? GetRequestError(ex) : $"Đã lưu. {GetRequestError(ex)}",
                isError: true, canRetry: !ShowEditModal);
        }
        finally
        {
            IsBusy = false;
            if (_refreshPending && CanUseDirectory) await LoadStaffAsync();
        }
    }

    private async Task SubmitAddStaffAsync(IPasswordInput? passwordInput)
    {
        if (IsBusy) return;

        var username = NewUsername.Trim();
        var fullName = NewFullName.Trim();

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

        var password = passwordInput?.ReadPassword();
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
            passwordInput?.Clear();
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
            if (_refreshPending && CanUseDirectory) await LoadStaffAsync();
        }
    }

    private async Task<string?> RefreshStaffAsync()
    {
        _refreshPending = false;
        try
        {
            var staff = await _api.GetStaffAsync();
            _allStaff.Clear();
            _allStaff.AddRange(staff.Select(item => new StaffItemModel(item)));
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
        OnPropertyChanged(nameof(CanUseDirectory));
        OpenEditModalCommand.RaiseCanExecuteChanged();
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
