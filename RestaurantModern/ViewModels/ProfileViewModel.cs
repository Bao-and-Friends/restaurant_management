using RestaurantModern.Services;
using RestaurantModern.ViewModels.Common;
using RestaurantShared.DTOs;
using RestaurantShared.Models.SQLData;

namespace RestaurantModern.ViewModels;

public class ProfileViewModel : ViewModelBase
{
    private readonly IApiService _api;
    private string _hoTen = string.Empty;
    private string _maNV = string.Empty;
    private string _vaiTro = string.Empty;
    private string _soDienThoai = string.Empty;
    private string _email = string.Empty;
    private string _diaChi = string.Empty;
    private string _gioiTinh = "Nam";

    private string _profileMessage = string.Empty;
    private bool _isProfileSuccess;

    private string _currentPassword = string.Empty;
    private string _newPassword = string.Empty;
    private string _confirmPassword = string.Empty;
    private string _message = string.Empty;
    private bool _isSuccess;
    private bool _isBusy;

    public string HoTen { get => _hoTen; set => SetProperty(ref _hoTen, value); }
    public string MaNV { get => _maNV; private set => SetProperty(ref _maNV, value); }
    public string VaiTro { get => _vaiTro; private set => SetProperty(ref _vaiTro, value); }
    public string SoDienThoai { get => _soDienThoai; set => SetProperty(ref _soDienThoai, value); }
    public string Email { get => _email; set => SetProperty(ref _email, value); }
    public string DiaChi { get => _diaChi; set => SetProperty(ref _diaChi, value); }
    public string GioiTinh { get => _gioiTinh; set => SetProperty(ref _gioiTinh, value); }

    public string ProfileMessage
    {
        get => _profileMessage;
        set
        {
            if (SetProperty(ref _profileMessage, value))
                OnPropertyChanged(nameof(HasProfileMessage));
        }
    }

    public bool IsProfileSuccess
    {
        get => _isProfileSuccess;
        set
        {
            if (SetProperty(ref _isProfileSuccess, value))
                OnPropertyChanged(nameof(ProfileMessageColor));
        }
    }

    public bool HasProfileMessage => !string.IsNullOrWhiteSpace(ProfileMessage);
    public string ProfileMessageColor => IsProfileSuccess ? "#15803D" : "#B91C1C";

    public string CurrentPassword { get => _currentPassword; set => SetProperty(ref _currentPassword, value); }
    public string NewPassword { get => _newPassword; set => SetProperty(ref _newPassword, value); }
    public string ConfirmPassword { get => _confirmPassword; set => SetProperty(ref _confirmPassword, value); }

    public string Message
    {
        get => _message;
        set
        {
            if (SetProperty(ref _message, value))
                OnPropertyChanged(nameof(HasPasswordMessage));
        }
    }

    public bool IsSuccess
    {
        get => _isSuccess;
        set
        {
            if (SetProperty(ref _isSuccess, value))
                OnPropertyChanged(nameof(PasswordMessageColor));
        }
    }

    public bool HasPasswordMessage => !string.IsNullOrWhiteSpace(Message);
    public string PasswordMessageColor => IsSuccess ? "#15803D" : "#B91C1C";

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (SetBusy(ref _isBusy, value)) OnPropertyChanged(nameof(CanEditProfile));
        }
    }

    public bool CanEditProfile => !IsBusy;
    public bool CanEditPassword => !ChangePasswordCommand.IsExecuting;

    public AsyncRelayCommand LoadProfileCommand { get; }
    public AsyncRelayCommand SaveProfileCommand { get; }
    public AsyncRelayCommand ChangePasswordCommand { get; }

    public ProfileViewModel(IApiService api)
    {
        _api = api;
        ApplyStaff(_api.CurrentStaff);

        LoadProfileCommand = new AsyncRelayCommand(_ => LoadProfileAsync(), _ => !IsBusy);
        SaveProfileCommand = new AsyncRelayCommand(_ => SaveProfileAsync(), _ => !IsBusy);
        ChangePasswordCommand = new AsyncRelayCommand(async () => await ChangePasswordAsync());
        ChangePasswordCommand.PropertyChanged += (_, _) => OnPropertyChanged(nameof(CanEditPassword));

        _ = LoadProfileAsync();
    }

    private void ApplyStaff(StaffDATA? staff)
    {
        if (staff == null) return;
        HoTen = staff.HoTen ?? string.Empty;
        MaNV = staff.MaNV ?? string.Empty;
        VaiTro = staff.VaiTro ?? string.Empty;
        SoDienThoai = staff.SoDienThoai ?? string.Empty;
        Email = staff.Email ?? string.Empty;
        DiaChi = staff.DiaChi ?? string.Empty;
        GioiTinh = string.IsNullOrWhiteSpace(staff.GioiTinh) ? "Nam" : staff.GioiTinh;
    }

    public async Task LoadProfileAsync()
    {
        if (IsBusy) return;

        IsBusy = true;
        try
        {
            var res = await _api.GetProfileAsync();
            if (res.IsSuccess && res.Staff != null)
            {
                ApplyStaff(res.Staff);
            }
        }
        catch (Exception ex)
        {
            IsProfileSuccess = false;
            ProfileMessage = GetRequestError(ex);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task SaveProfileAsync()
    {
        if (IsBusy) return;

        if (string.IsNullOrWhiteSpace(HoTen))
        {
            IsProfileSuccess = false;
            ProfileMessage = "Họ tên không được để trống.";
            return;
        }

        IsBusy = true;
        ProfileMessage = string.Empty;
        try
        {
            var req = new UpdateProfileRequest(
                HoTen.Trim(),
                string.IsNullOrWhiteSpace(SoDienThoai) ? null : SoDienThoai.Trim(),
                string.IsNullOrWhiteSpace(DiaChi) ? null : DiaChi.Trim(),
                string.IsNullOrWhiteSpace(Email) ? null : Email.Trim(),
                GioiTinh
            );

            var res = await _api.UpdateProfileAsync(req);
            IsProfileSuccess = res.IsSuccess;
            ProfileMessage = res.Message ?? (res.IsSuccess ? "Cập nhật hồ sơ thành công!" : "Cập nhật hồ sơ thất bại.");
            if (res.IsSuccess && res.Staff != null)
            {
                ApplyStaff(res.Staff);
            }
        }
        catch (Exception ex)
        {
            IsProfileSuccess = false;
            ProfileMessage = GetRequestError(ex);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task ChangePasswordAsync()
    {
        if (string.IsNullOrWhiteSpace(CurrentPassword))
        {
            IsSuccess = false;
            Message = "Vui lòng nhập mật khẩu hiện tại.";
            return;
        }

        if (string.IsNullOrWhiteSpace(NewPassword) || NewPassword.Length < 6)
        {
            IsSuccess = false;
            Message = "Mật khẩu mới phải có ít nhất 6 ký tự.";
            return;
        }

        if (NewPassword != ConfirmPassword)
        {
            IsSuccess = false;
            Message = "Mật khẩu xác nhận không trùng khớp!";
            return;
        }

        Message = string.Empty;
        try
        {
            var res = await _api.ChangeOwnPasswordAsync(CurrentPassword, NewPassword);
            IsSuccess = res.IsSuccess;
            Message = res.Message ?? (res.IsSuccess ? "Đổi mật khẩu thành công!" : "Đổi mật khẩu thất bại.");
            if (res.IsSuccess)
            {
                CurrentPassword = string.Empty;
                NewPassword = string.Empty;
                ConfirmPassword = string.Empty;
            }
        }
        catch (Exception ex)
        {
            IsSuccess = false;
            Message = GetRequestError(ex);
        }
    }
}
