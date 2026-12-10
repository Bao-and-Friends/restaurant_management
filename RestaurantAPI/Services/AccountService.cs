using ErrorOr;
using Microsoft.Data.SqlClient;
using RestaurantAPI.DAO.Interface;
using RestaurantAPI.Services.Interface;
using RestaurantAPI.Services.Interface.IHubs;
using RestaurantShared.DTOs;

namespace RestaurantAPI.Services
{
    public class AccountService(
        IUnitOfWork uow, 
        IStaffRepository StaffRepo, 
        IAccountRepository AccRepo,
        IAccountNotifier accNotifier,
        ILogger<AccountService> logger) : IAccountService
    {
        private static readonly Error DuplicateUsername = Error.Conflict(
            "Account.DuplicateUsername", "Tên đăng nhập này đã tồn tại, vui lòng chọn tên khác!");

        public async Task<ErrorOr<Success>> RegisterStaffAccountAsync(RegisterAccountRequest request)
        {
            request = request.Normalize();
            var validationError = request.GetValidationError();
            if (validationError != null)
                return Error.Validation("Account.InvalidRegistration", validationError);

            var transactionStarted = false;
            string maNV;
            try
            {
                var passwordHash = BCrypt.Net.BCrypt.HashPassword(request.Password);

                await uow.BeginTransactionAsync();
                transactionStarted = true;

                if (!await AccRepo.TryLockStaffRegistrationAsync())
                    return Error.Failure("Account.RegistrationBusy", "Đang có yêu cầu tạo tài khoản khác. Vui lòng thử lại.");

                if (await AccRepo.CheckUsernameExistsAsync(request.Username))
                    return DuplicateUsername;

                var staff = await StaffRepo.InsertAsync(
                    request.HoTen, request.GioiTinh, request.VaiTro, request.NgaySinh, request.SoDienThoai, request.DiaChi);
                maNV = staff.MaNV;

                if (!await AccRepo.InsertAccountAsync(staff.Id, request.Username, passwordHash))
                {
                    logger.LogError("Không có bản ghi tài khoản được tạo cho nhân viên {MaNV}", maNV);
                    return Error.Failure("Account.RegisterFailed", "Không thể lưu nhân viên và tài khoản.");
                }

                await uow.CommitAsync();
                transactionStarted = false;
            }
            catch (SqlException ex) when (ex.Number is 2601 or 2627
                && ex.Message.Contains("UQ_TAIKHOAN_TENDANGNHAP", StringComparison.OrdinalIgnoreCase))
            {
                return DuplicateUsername;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Lỗi khi tạo nhân viên và tài khoản");
                return Error.Failure("Account.RegisterFailed", "Không thể lưu nhân viên và tài khoản.");
            }
            finally
            {
                if (transactionStarted)
                {
                    try
                    {
                        await uow.RollbackAsync();
                    }
                    catch (Exception ex)
                    {
                        logger.LogError(ex, "Lỗi khi rollback transaction tạo nhân viên và tài khoản");
                    }
                }
            }

            await accNotifier.NotifyAccountCreatedAsync(new NewAccountNotification(
                maNV,
                request.Username,
                request.HoTen,
                request.VaiTro,
                request.SoDienThoai,
                Email: null
            ));

            return Result.Success;
        }

        public async Task<ErrorOr<Success>> ChangePasswordAsync(string username, string newPassword)
        {
            if (string.IsNullOrWhiteSpace(newPassword))
                return Error.Validation("Account.EmptyPassword", "Mật khẩu mới không được để trống!");

            if (newPassword.Length < 6)
                return Error.Validation("Account.ShortPassword", "Mật khẩu mới phải có ít nhất 6 ký tự!");

            string passwordHash = BCrypt.Net.BCrypt.HashPassword(newPassword);
            bool isUpdated = await AccRepo.UpdatePasswordHashAsync(username, passwordHash);
            if (!isUpdated)
                return Error.NotFound("Account.NotFound", "Tài khoản không tồn tại hoặc đổi mật khẩu thất bại!");

            return Result.Success;
        }
    }
}
