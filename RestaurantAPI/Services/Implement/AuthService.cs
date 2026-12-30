using ErrorOr;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using RestaurantAPI.DAO.Interface;
using RestaurantAPI.Models.Configuration;
using RestaurantAPI.Services.Interface;
using RestaurantAPI.Services.Interface.IHubs;
using RestaurantShared.DTOs;
using RestaurantShared.Models.SQLData;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace RestaurantAPI.Services.Implement
{
    
    public class AuthService(
        IOptions<JwtConfig> config,
        IAccountRepository AccRepo,
        IStaffRepository StaffRepo,
        IRefreshTokenRepository RefreshTokenRepo,
        IUnitOfWork unitOfWork,
        IActivityLogRepository activityLog,
        IBillNotifier notifier,
        OTPService otpService,
        MailService mailService) : IAuthService
    {
        private static readonly Error InvalidCredentials = Error.Unauthorized(
            "Auth.InvalidCredentials", "Tên đăng nhập hoặc mật khẩu không chính xác!");

        private static readonly string DummyPasswordHash = BCrypt.Net.BCrypt.HashPassword(
            Convert.ToHexString(RandomNumberGenerator.GetBytes(32)));

        // 1. NGHIỆP VỤ ĐĂNG NHẬP
        public async Task<ErrorOr<LoginResponse>> LoginAsync(string username, string password)
        {
            if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
                return Error.Validation("Auth.MissingCredentials", "Vui lòng nhập tên đăng nhập và mật khẩu!");

            var account = await AccRepo.GetByUsernameAsync(username);
            bool isPasswordValid = VerifyPassword(password, account?.MatKhau?.Trim());
            string? trangThai = account?.TrangThai?.Trim();
            if (account is null || !isPasswordValid || trangThai == "0"
                || string.Equals(trangThai, "Bị khóa", StringComparison.OrdinalIgnoreCase)
                || string.Equals(trangThai, "Khóa", StringComparison.OrdinalIgnoreCase))
                return InvalidCredentials;

            var staff = await StaffRepo.GetActiveByIdAsync(account.NhanVienID);
            if (staff is null)
                return InvalidCredentials;

            string accessToken = GenerateToken(staff, account.TenDangNhap);
            var (refreshToken, refreshTokenHash) = GenerateRefreshTokenPair();
            DateTime refreshExpiresAt = DateTime.UtcNow.AddDays(config.Value.RefreshTokenDays);

            await RefreshTokenRepo.InsertAsync(account.TaiKhoanID, refreshTokenHash, refreshExpiresAt);
            await activityLog.WriteAsync(staff.NhanVienID, "Hệ thống", "Đăng nhập thành công vào hệ thống");
            await notifier.NotifyActivityLogChangedAsync();
            return new LoginResponse(true, accessToken, refreshToken, staff, "Đăng nhập thành công!");
        }

        // 1B. LÀM MỚI ACCESS TOKEN BẰNG REFRESH TOKEN (ROTATION + PHÁT HIỆN TÁI SỬ DỤNG)
        public async Task<ErrorOr<LoginResponse>> RefreshTokenAsync(string refreshToken)
        {
            if (string.IsNullOrWhiteSpace(refreshToken))
                return Error.Unauthorized("Auth.InvalidRefreshToken", "Refresh token không hợp lệ!");

            string tokenHash = ComputeSha256Hex(refreshToken.Trim());
            var stored = await RefreshTokenRepo.GetByTokenHashAsync(tokenHash);
            if (stored is null)
                return Error.Unauthorized("Auth.InvalidRefreshToken", "Refresh token không hợp lệ!");

            // Nếu token đã bị thu hồi trước đó mà vẫn được gửi lại -> nghi ngờ bị lộ, thu hồi toàn bộ phiên của tài khoản.
            if (stored.RevokedAt.HasValue)
            {
                await RefreshTokenRepo.RevokeAllByAccountIdAsync(stored.TaiKhoanID);
                return Error.Unauthorized("Auth.RefreshTokenReused", "Phiên đăng nhập đã bị thu hồi để bảo mật. Vui lòng đăng nhập lại!");
            }

            if (stored.ExpiresAt <= DateTime.UtcNow)
                return Error.Unauthorized("Auth.RefreshTokenExpired", "Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại!");

            var account = await AccRepo.GetByIdAsync(stored.TaiKhoanID);
            if (account is null || IsAccountLocked(account.TrangThai))
            {
                await RefreshTokenRepo.RevokeAllByAccountIdAsync(stored.TaiKhoanID);
                return Error.Unauthorized("Auth.AccountInactive", "Tài khoản không còn hoạt động!");
            }

            var staff = await StaffRepo.GetActiveByIdAsync(account.NhanVienID);
            if (staff is null)
            {
                await RefreshTokenRepo.RevokeAllByAccountIdAsync(stored.TaiKhoanID);
                return Error.Unauthorized("Auth.StaffInactive", "Nhân viên không còn hoạt động!");
            }

            string newAccessToken = GenerateToken(staff, account.TenDangNhap);
            var (newRefreshToken, newRefreshTokenHash) = GenerateRefreshTokenPair();
            DateTime newExpiresAt = DateTime.UtcNow.AddDays(config.Value.RefreshTokenDays);

            await unitOfWork.BeginTransactionAsync();
            try
            {
                bool rotated = await RefreshTokenRepo.MarkRevokedAndReplacedAsync(stored.RefreshTokenID, newRefreshTokenHash);
                if (!rotated)
                {
                    await unitOfWork.RollbackAsync();
                    await RefreshTokenRepo.RevokeAllByAccountIdAsync(stored.TaiKhoanID);
                    return Error.Unauthorized("Auth.RefreshTokenReused", "Refresh token đã được sử dụng trước đó. Vui lòng đăng nhập lại!");
                }

                await RefreshTokenRepo.InsertAsync(account.TaiKhoanID, newRefreshTokenHash, newExpiresAt);
                await unitOfWork.CommitAsync();
            }
            catch
            {
                await unitOfWork.RollbackAsync();
                throw;
            }

            return new LoginResponse(true, newAccessToken, newRefreshToken, staff, "Làm mới phiên đăng nhập thành công!");
        }

        // 1C. THU HỒI REFRESH TOKEN KHI ĐĂNG XUẤT
        public async Task<ErrorOr<Success>> RevokeTokenAsync(string refreshToken)
        {
            if (string.IsNullOrWhiteSpace(refreshToken))
                return Error.Validation("Auth.MissingRefreshToken", "Thiếu refresh token cần thu hồi!");

            string tokenHash = ComputeSha256Hex(refreshToken.Trim());
            await RefreshTokenRepo.RevokeByTokenHashAsync(tokenHash);
            return Result.Success;
        }

        private static bool IsAccountLocked(string? trangThai)
        {
            string? normalized = trangThai?.Trim();
            return normalized == "0"
                || string.Equals(normalized, "Bị khóa", StringComparison.OrdinalIgnoreCase)
                || string.Equals(normalized, "Khóa", StringComparison.OrdinalIgnoreCase);
        }

        private static bool VerifyPassword(string password, string? storedHash)
        {
            if (storedHash is { Length: 60 }
                && Regex.IsMatch(storedHash, @"^\$2[aby]\$(?:0[4-9]|[12][0-9]|3[01])\$[./A-Za-z0-9]{53}$"))
            {
                try
                {
                    return BCrypt.Net.BCrypt.Verify(password, storedHash);
                }
                catch (Exception ex) when (ex is BCrypt.Net.SaltParseException or ArgumentException or FormatException)
                {
                    // Một hash cũ bị lỗi vẫn cần thực hiện bước BCrypt bên dưới.
                }
            }

            // Dùng cùng work factor mặc định với BCrypt.HashPassword khi tạo tài khoản.
            _ = BCrypt.Net.BCrypt.Verify(password, DummyPasswordHash);
            return false;
        }

        // 2. NGHIỆP VỤ GỬI OTP QUÊN MẬT KHẨU
        public async Task<ErrorOr<Success>> SendForgotPasswordOtpAsync(string username)
        {
            string? email = await AccRepo.GetEmailByUsernameAsync(username);
            if (string.IsNullOrEmpty(email))
                return Error.NotFound("Account.NoEmail", "Tài khoản không tồn tại hoặc chưa cập nhật email!");

            if (otpService.IsOtpSent(username))
                return Error.Conflict("Otp.Cooldown", "Mã OTP vừa được gửi. Vui lòng chờ 2 phút!");

            string otp = otpService.GenerateOTP();
            otpService.SaveOTP(username, otp);

            string htmlBody = $@"
                <div style='font-family: Arial, sans-serif; padding: 20px;'>
                    <h2 style='color: #d9534f;'>THE GOURMET RESTAURANT</h2>
                    <p>Mã OTP xác thực tài khoản của bạn là:</p>
                    <h1 style='color: #0275d8; letter-spacing: 5px;'>{otp}</h1>
                    <p>Mã này có hiệu lực trong vòng <b>2 phút</b>.</p>
                </div>";

            bool isSent = await mailService.SendEmailAsync(email, "Mã OTP Xác Thực - The Gourmet Restaurant", htmlBody);
            if (!isSent)
                return Error.Failure("Email.SendFailed", "Không thể gửi email OTP, vui lòng thử lại sau!");

            return Result.Success;
        }

        // 3. NGHIỆP VỤ XÁC THỰC OTP
        public ErrorOr<Success> VerifyOtp(string username, string otp)
        {
            bool isValid = otpService.VerifyOTP(username, otp);
            if (!isValid)
                return Error.Validation("Otp.Invalid", "Mã OTP không chính xác hoặc đã hết hạn!");

            return Result.Success;
        }

        public async Task<ErrorOr<Success>> ResetPasswordWithOtpAsync(string username, string newPassword)
        {
            if (string.IsNullOrWhiteSpace(username))
                return Error.Validation("Account.EmptyUsername", "Tên đăng nhập không được để trống!");

            if (string.IsNullOrWhiteSpace(newPassword))
                return Error.Validation("Account.EmptyPassword", "Mật khẩu mới không được để trống!");

            if (newPassword.Length < 6)
                return Error.Validation("Account.ShortPassword", "Mật khẩu mới phải có ít nhất 6 ký tự!");

            if (!otpService.ConsumeOtpVerified(username))
                return Error.Unauthorized("Account.OtpNotVerified", "Vui lòng xác thực OTP trước khi đặt lại mật khẩu!");

            string passwordHash = BCrypt.Net.BCrypt.HashPassword(newPassword);
            bool isUpdated = await AccRepo.UpdatePasswordHashAsync(username, passwordHash);
            if (!isUpdated)
                return Error.NotFound("Account.NotFound", "Tài khoản không tồn tại hoặc đặt lại mật khẩu thất bại!");

            var account = await AccRepo.GetByUsernameAsync(username);
            if (account is not null)
                await RefreshTokenRepo.RevokeAllByAccountIdAsync(account.TaiKhoanID);

            return Result.Success;
        }


        // 5. HÀM SINH TOKEN (Dùng nội bộ)
        public string GenerateToken(StaffDATA staff, string username)
        {
            var jwt = config.Value;
            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SecretKey));
            var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

            var claims = new[]
            {
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N")),
                new Claim(ClaimTypes.NameIdentifier, staff.MaNV),
                new Claim("NhanVienID", staff.NhanVienID.ToString()),
                new Claim(ClaimTypes.Name, username),
                new Claim("FullName", staff.HoTen),
                new Claim(ClaimTypes.Role, staff.VaiTro.Trim())
            };

            var token = new JwtSecurityToken(
                issuer: jwt.Issuer,
                audience: jwt.Audience,
                claims: claims,
                expires: DateTime.UtcNow.AddMinutes(jwt.AccessTokenMinutes),
                signingCredentials: creds
            );

            return new JwtSecurityTokenHandler().WriteToken(token);
        }

        private static (string RawToken, string TokenHash) GenerateRefreshTokenPair()
        {
            byte[] randomBytes = RandomNumberGenerator.GetBytes(64);
            string rawToken = Convert.ToBase64String(randomBytes)
                .Replace('+', '-')
                .Replace('/', '_')
                .TrimEnd('=');
            return (rawToken, ComputeSha256Hex(rawToken));
        }

        private static string ComputeSha256Hex(string input)
        {
            byte[] bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
            return Convert.ToHexString(bytes);
        }

    }
}
