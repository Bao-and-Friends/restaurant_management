using System.Windows.Threading;
using RestaurantModern.Services;
using RestaurantModern.ViewModels.Common;

namespace RestaurantModern.ViewModels;

public class AuthViewModel : ViewModelBase
{
    private const int OtpExpirySeconds = 120;

    private readonly IApiService _api;
    private readonly Func<Task> _onLoginSuccessAsync;
    private readonly DispatcherTimer _otpTimer;

    private string _currentStep = "Login"; // "Login", "Forgot", "Otp", "Reset", "Success"
    private string _username = "";
    private string _otpCode = "";
    private string _errorMessage = "";
    private bool _isSuccessMessage;
    private bool _isLoading;
    private bool _loginSucceeded;
    private int _otpSecondsRemaining;

    public string CurrentStep
    {
        get => _currentStep;
        set
        {
            if (SetProperty(ref _currentStep, value) && value != "Otp")
            {
                StopOtpTimer();
            }
        }
    }

    public string Username { get => _username; set => SetProperty(ref _username, value); }
    public string OtpCode { get => _otpCode; set => SetProperty(ref _otpCode, value); }

    public int OtpSecondsRemaining
    {
        get => _otpSecondsRemaining;
        private set
        {
            if (SetProperty(ref _otpSecondsRemaining, value))
            {
                OnPropertyChanged(nameof(IsOtpExpired));
                OnPropertyChanged(nameof(CanResendOtp));
                OnPropertyChanged(nameof(OtpStatusText));
                OnPropertyChanged(nameof(OtpStatusColor));
                OnPropertyChanged(nameof(ResendOtpColor));
                ResendOtpCommand?.RaiseCanExecuteChanged();
            }
        }
    }

    public bool IsOtpExpired => OtpSecondsRemaining <= 0;
    public bool CanResendOtp => OtpSecondsRemaining <= 0 && !IsLoading;
    public string OtpStatusText => OtpSecondsRemaining > 0
        ? $"Mã hết hạn sau {OtpSecondsRemaining} giây"
        : "Mã OTP đã hết hạn";
    public string OtpStatusColor => OtpSecondsRemaining > 0 ? "#6B7B90" : "#EF4444";
    public string ResendOtpColor => CanResendOtp ? "#2867BB" : "#93A1B2";

    public string ErrorMessage
    {
        get => _errorMessage;
        set
        {
            if (SetProperty(ref _errorMessage, value))
            {
                OnPropertyChanged(nameof(HasAlert));
                OnPropertyChanged(nameof(AlertBackground));
                OnPropertyChanged(nameof(AlertBorder));
                OnPropertyChanged(nameof(AlertForeground));
                OnPropertyChanged(nameof(AlertIcon));
            }
        }
    }

    public bool IsSuccessMessage
    {
        get => _isSuccessMessage;
        set
        {
            if (SetProperty(ref _isSuccessMessage, value))
            {
                OnPropertyChanged(nameof(AlertBackground));
                OnPropertyChanged(nameof(AlertBorder));
                OnPropertyChanged(nameof(AlertForeground));
                OnPropertyChanged(nameof(AlertIcon));
            }
        }
    }

    public bool HasAlert => !string.IsNullOrWhiteSpace(ErrorMessage);
    public string AlertBackground => IsSuccessMessage ? "#DCFCE7" : "#FEE2E2";
    public string AlertBorder => IsSuccessMessage ? "#86EFAC" : "#FCA5A5";
    public string AlertForeground => IsSuccessMessage ? "#15803D" : "#B91C1C";
    public string AlertIcon => IsSuccessMessage ? "✓" : "⚠";

    public bool CanEditForm => !IsLoading;

    public bool LoginSucceeded
    {
        get => _loginSucceeded;
        private set => SetProperty(ref _loginSucceeded, value);
    }

    public bool IsLoading
    {
        get => _isLoading;
        set
        {
            if (SetBusy(ref _isLoading, value))
            {
                OnPropertyChanged(nameof(CanEditForm));
                OnPropertyChanged(nameof(CanResendOtp));
                OnPropertyChanged(nameof(ResendOtpColor));
            }
        }
    }

    public AsyncRelayCommand LoginCommand { get; }
    public AsyncRelayCommand SendOtpCommand { get; }
    public AsyncRelayCommand ResendOtpCommand { get; }
    public AsyncRelayCommand VerifyOtpCommand { get; }
    public AsyncRelayCommand ResetPasswordCommand { get; }
    public RelayCommand SwitchStepCommand { get; }
    public RelayCommand FillDemoCommand { get; }

    public AuthViewModel(IApiService api, Func<Task> onLoginSuccessAsync)
    {
        _api = api;
        _onLoginSuccessAsync = onLoginSuccessAsync;

        _otpTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _otpTimer.Tick += (_, _) =>
        {
            if (OtpSecondsRemaining > 0)
            {
                OtpSecondsRemaining--;
            }
            if (OtpSecondsRemaining <= 0)
            {
                _otpTimer.Stop();
            }
        };

        SwitchStepCommand = new RelayCommand(p =>
        {
            if (p is string step)
            {
                CurrentStep = step;
                ErrorMessage = string.Empty;
                IsSuccessMessage = false;
            }
        });

        FillDemoCommand = new RelayCommand(p =>
        {
            if (p is string role)
            {
                Username = role switch
                {
                    "Quản lý" => "QL01",
                    "Thu ngân" => "TN01",
                    _ => "nguyenvana"
                };
                ErrorMessage = string.Empty;
            }
        });

        LoginCommand = new AsyncRelayCommand(async parameter =>
        {
            var input = parameter as IPasswordInput;
            var password = input?.ReadPassword() ?? string.Empty;
            var inputError = (string.IsNullOrWhiteSpace(Username), string.IsNullOrWhiteSpace(password)) switch
            {
                (true, true) => "Vui lòng nhập tên đăng nhập và mật khẩu!",
                (true, false) => "Vui lòng nhập tên đăng nhập!",
                (false, true) => "Vui lòng nhập mật khẩu!",
                _ => null
            };

            if (inputError is not null)
            {
                IsSuccessMessage = false;
                ErrorMessage = inputError;
                return;
            }

            IsLoading = true;
            IsSuccessMessage = false;
            ErrorMessage = string.Empty;
            try
            {
                var res = await _api.LoginAsync(Username, password);
                if (!res.IsSuccess)
                {
                    ErrorMessage = res.Message ?? "Đăng nhập thất bại. Vui lòng kiểm tra lại tài khoản hoặc mật khẩu.";
                    return;
                }
                if (string.IsNullOrWhiteSpace(res.AccessToken) || res.Staff == null || !_api.IsLoggedIn || _api.IsSessionExpired)
                {
                    _api.Logout();
                    ErrorMessage = "Không thể khởi tạo phiên đăng nhập. Vui lòng thử lại.";
                    return;
                }

                input?.Clear();
                LoginSucceeded = true;
                // Giữ lệnh và biểu mẫu ở trạng thái bận cho tới khi chuyển cửa sổ.
                await _onLoginSuccessAsync();
            }
            catch (Exception ex)
            {
                if (LoginSucceeded) _api.Logout();
                ErrorMessage = GetRequestError(ex);
            }
            finally
            {
                LoginSucceeded = false;
                IsLoading = false;
            }
        }, _ => !IsLoading && CurrentStep == "Login");

        SendOtpCommand = new AsyncRelayCommand(_ => SendOtpCoreAsync(isResend: false), _ => !IsLoading && CurrentStep == "Forgot");
        ResendOtpCommand = new AsyncRelayCommand(_ => SendOtpCoreAsync(isResend: true), _ => CurrentStep == "Otp" && CanResendOtp);

        VerifyOtpCommand = new AsyncRelayCommand(async _ =>
        {
            if (string.IsNullOrWhiteSpace(OtpCode) || OtpCode.Trim().Length < 6)
            {
                IsSuccessMessage = false;
                ErrorMessage = "Vui lòng nhập đủ mã OTP gồm 6 chữ số.";
                return;
            }

            IsLoading = true;
            ErrorMessage = string.Empty;
            try
            {
                var res = await _api.VerifyOtpAsync(Username, OtpCode.Trim());
                if (res.IsSuccess)
                {
                    StopOtpTimer();
                    CurrentStep = "Reset";
                    IsSuccessMessage = true;
                    ErrorMessage = "Xác thực mã OTP thành công! Vui lòng thiết lập mật khẩu mới.";
                }
                else
                {
                    IsSuccessMessage = false;
                    ErrorMessage = res.Message ?? "Mã OTP không hợp lệ hoặc đã hết hạn.";
                }
            }
            catch (Exception ex)
            {
                IsSuccessMessage = false;
                ErrorMessage = GetRequestError(ex);
            }
            finally
            {
                IsLoading = false;
            }
        }, _ => !IsLoading && CurrentStep == "Otp");

        ResetPasswordCommand = new AsyncRelayCommand(async parameter =>
        {
            var fields = parameter as PasswordChangeInputs;
            var newPassword = fields?.NewPassword.ReadPassword();
            if (fields == null || string.IsNullOrWhiteSpace(newPassword))
            {
                IsSuccessMessage = false;
                ErrorMessage = "Vui lòng nhập mật khẩu mới.";
                return;
            }

            if (newPassword.Length < 6)
            {
                IsSuccessMessage = false;
                ErrorMessage = "Mật khẩu mới phải có ít nhất 6 ký tự.";
                return;
            }

            if (newPassword != fields.Confirmation.ReadPassword())
            {
                IsSuccessMessage = false;
                ErrorMessage = "Mật khẩu xác nhận không trùng khớp.";
                return;
            }

            IsLoading = true;
            ErrorMessage = string.Empty;
            try
            {
                var res = await _api.ResetPasswordAsync(Username, newPassword);
                if (res.IsSuccess)
                {
                    fields.Clear();
                    CurrentStep = "Success";
                    ErrorMessage = string.Empty;
                }
                else
                {
                    IsSuccessMessage = false;
                    ErrorMessage = res.Message ?? "Đổi mật khẩu thất bại. Vui lòng thử lại.";
                }
            }
            catch (Exception ex)
            {
                IsSuccessMessage = false;
                ErrorMessage = GetRequestError(ex);
            }
            finally
            {
                IsLoading = false;
            }
        }, _ => !IsLoading && CurrentStep == "Reset");
    }

    private async Task SendOtpCoreAsync(bool isResend)
    {
        if (IsLoading || (isResend && !CanResendOtp)) return;

        if (string.IsNullOrWhiteSpace(Username))
        {
            IsSuccessMessage = false;
            ErrorMessage = "Vui lòng nhập tên đăng nhập.";
            return;
        }

        IsLoading = true;
        ErrorMessage = string.Empty;
        try
        {
            var res = await _api.ForgotPasswordAsync(Username);
            if (res.IsSuccess)
            {
                OtpCode = string.Empty;
                CurrentStep = "Otp";
                StartOtpTimer();
                IsSuccessMessage = true;
                ErrorMessage = res.Message ?? (isResend
                    ? "Mã OTP mới đã được gửi đến email đăng ký của bạn."
                    : "Mã OTP đã được gửi đến email đăng ký của bạn.");
            }
            else
            {
                IsSuccessMessage = false;
                ErrorMessage = res.Message ?? "Không thể gửi mã OTP. Vui lòng kiểm tra lại tài khoản.";
            }
        }
        catch (Exception ex)
        {
            IsSuccessMessage = false;
            ErrorMessage = GetRequestError(ex);
        }
        finally
        {
            IsLoading = false;
        }
    }

    private void StartOtpTimer()
    {
        _otpTimer.Stop();
        OtpSecondsRemaining = OtpExpirySeconds;
        _otpTimer.Start();
    }

    public void StopOtpTimer()
    {
        _otpTimer.Stop();
    }
}
