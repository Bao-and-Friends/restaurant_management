using ErrorOr;
using Microsoft.Data.SqlClient;
using System.Text;
using RestaurantAPI.DAO.Interface;
using RestaurantAPI.Services.Interface;
using RestaurantAPI.Services.Interface.IHubs;
using RestaurantShared.DTOs;
using RestaurantShared.Models.SQLData;

namespace RestaurantAPI.Services.Implement
{
    public class AccountService(
        IUnitOfWork uow,
        IStaffRepository StaffRepo,
        IAccountRepository AccRepo,
        IAccountNotifier accNotifier) : IAccountService
    {
        public async Task<ErrorOr<StaffDATA>> RegisterStaffAccountAsync(RegisterAccountRequest request)
        {
            var result = await RegisterStaffAccountsAsync([request]);
            if (result.IsError)
                return result.Errors;

            return result.Value[0];
        }

        public async Task<ErrorOr<List<StaffDATA>>> RegisterStaffAccountsAsync(IReadOnlyList<RegisterAccountRequest> requests)
        {
            if (requests is null || requests.Count == 0)
                return Error.Validation("Account.EmptyList", "Danh sách nhân viên cần thêm không được rỗng!");

            var seenUsernames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var seenEmails = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var seenPhones = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var ValidGenders = new HashSet<string>(StringComparer.Ordinal)
            {
                "Nam", "Nữ", "Khác"
            };
            var ValidRoles = new HashSet<string>(StringComparer.Ordinal)
            {
                "Quản lý", "Phục vụ", "Thu ngân"
            };
            // 1. Kiểm tra tính hợp lệ và trùng lặp ngay trong danh sách gửi lên
            for (int i = 0; i < requests.Count; i++)
            {
                var item = requests[i];
                int stt = i + 1;

                if (string.IsNullOrWhiteSpace(item.Username))
                    return Error.Validation("Account.EmptyUsername", $"Nhân viên thứ {stt}: Tên đăng nhập không được để trống!");

                if (string.IsNullOrWhiteSpace(item.Password) || item.Password.Length < 6)
                    return Error.Validation("Account.InvalidPassword", $"Nhân viên '{item.Username.Trim()}': Mật khẩu phải có ít nhất 6 ký tự!");

                if (string.IsNullOrWhiteSpace(item.HoTen))
                    return Error.Validation("Account.EmptyHoTen", $"Nhân viên '{item.Username.Trim()}': Họ tên không được để trống!");

                if (Encoding.UTF8.GetByteCount(item.Password) > 72)
                    return Error.Validation("Account.InvalidPassword", $"Nhân viên thứ {stt}: Mật khẩu BCrypt tối đa 72 byte UTF-8.");

                if (item.Username.Trim().Length > 50 || item.HoTen.Trim().Length > 100
                    || item.Email?.Trim().Length > 255 || item.SoDienThoai?.Trim().Length > 15
                    || item.DiaChi?.Trim().Length > 200)
                    return Error.Validation("Account.FieldTooLong", $"Nhân viên thứ {stt}: Tên đăng nhập, họ tên, email, điện thoại và địa chỉ lần lượt tối đa 50, 100, 255, 15 và 200 ký tự.");

                var vaiTro = item.VaiTro?.Trim() ?? string.Empty;
                if (!ValidRoles.Contains(vaiTro))
                    return Error.Validation("Account.InvalidRole", $"Nhân viên '{item.HoTen.Trim()}': Vai trò phải là Quản lý, Phục vụ hoặc Thu ngân!");

                if (!string.IsNullOrWhiteSpace(item.GioiTinh) && !ValidGenders.Contains(item.GioiTinh.Trim()))
                    return Error.Validation("Account.InvalidGender", $"Nhân viên '{item.HoTen.Trim()}': Giới tính phải là Nam, Nữ hoặc Khác!");

                var username = item.Username.Trim();
                if (!seenUsernames.Add(username))
                    return Error.Conflict("Account.DuplicateUsernameInRequest", $"Tên đăng nhập '{username}' bị lặp lại trong danh sách gửi lên!");

                if (!string.IsNullOrWhiteSpace(item.Email))
                {
                    var email = item.Email.Trim();
                    if (!seenEmails.Add(email))
                        return Error.Conflict("Account.DuplicateEmailInRequest", $"Email '{email}' bị lặp lại trong danh sách gửi lên!");
                }

                if (!string.IsNullOrWhiteSpace(item.SoDienThoai))
                {
                    var phone = item.SoDienThoai.Trim();
                    if (!seenPhones.Add(phone))
                        return Error.Conflict("Account.DuplicatePhoneInRequest", $"Số điện thoại '{phone}' bị lặp lại trong danh sách gửi lên!");
                }
            }

            // 2. Kiểm tra trùng lặp dữ liệu với database
            var (existingUsernames, existingEmails) = await AccRepo.GetExistingConflictsAsync(
                seenUsernames.ToList(),
                seenEmails.ToList());

            if (existingUsernames.Count > 0)
                return Error.Conflict("Account.DuplicateUsername", $"Tên đăng nhập đã tồn tại: {string.Join(", ", existingUsernames)}");

            if (existingEmails.Count > 0)
                return Error.Conflict("Account.DuplicateEmail", $"Email đã được sử dụng: {string.Join(", ", existingEmails)}");

            var existingPhones = await StaffRepo.GetExistingPhoneConflictsAsync(seenPhones.ToList());
            if (existingPhones.Count > 0)
                return Error.Conflict("Account.DuplicatePhone", $"Số điện thoại đã tồn tại: {string.Join(", ", existingPhones)}");

            // 3. Băm mật khẩu và lưu vào DB trong Transaction qua Unit of Work
            var createdStaffs = new List<StaffDATA>(requests.Count);
            var notifications = new List<NewAccountNotification>(requests.Count);

            await uow.BeginTransactionAsync();
            try
            {
                foreach (var item in requests)
                {
                    string passwordHash = BCrypt.Net.BCrypt.HashPassword(item.Password);
                    string hoTen = item.HoTen.Trim();
                    string gioiTinh = item.GioiTinh?.Trim() ?? string.Empty;
                    string vaiTro = item.VaiTro.Trim();
                    string? sdt = string.IsNullOrWhiteSpace(item.SoDienThoai) ? null : item.SoDienThoai.Trim();
                    string? email = string.IsNullOrWhiteSpace(item.Email) ? null : item.Email.Trim();
                    string? diaChi = string.IsNullOrWhiteSpace(item.DiaChi) ? null : item.DiaChi.Trim();
                    string username = item.Username.Trim();

                    var (nvId, maNV) = await StaffRepo.InsertAsync(hoTen, gioiTinh, vaiTro, item.NgaySinh, sdt, diaChi);
                    if (!await AccRepo.InsertAccountAsync(nvId, username, passwordHash, email))
                        return Error.Failure("Account.RegisterFailed", "Không thể lưu tài khoản cho nhân viên mới.");

                    createdStaffs.Add(new StaffDATA
                    {
                        NhanVienID = nvId,
                        MaNV = maNV,
                        HoTen = hoTen,
                        NgaySinh = item.NgaySinh is { } ngaySinh
                            ? new DateTimeOffset(ngaySinh.Date, TimeSpan.Zero)
                            : DateTimeOffset.MinValue,
                        GioiTinh = gioiTinh,
                        SoDienThoai = sdt ?? string.Empty,
                        DiaChi = diaChi ?? string.Empty,
                        VaiTro = vaiTro,
                        Email = email,
                        TrangThai = "Đang làm"
                    });

                    notifications.Add(new NewAccountNotification(maNV, username, hoTen, vaiTro, sdt, email));
                }

                await uow.CommitAsync();
            }
            catch (SqlException ex) when (ex.Number is 2601 or 2627 &&
                (ex.Message.Contains("UQ_TAIKHOAN_TENDANGNHAP", StringComparison.OrdinalIgnoreCase)
                    || ex.Message.Contains("UQ_TAIKHOAN_EMAIL", StringComparison.OrdinalIgnoreCase)
                    || ex.Message.Contains("UQ_NHANVIEN_SODIENTHOAI", StringComparison.OrdinalIgnoreCase)))
            {
                return Error.Conflict("Account.DuplicateStaffAccount", "Tên đăng nhập, email hoặc số điện thoại vừa được sử dụng.");
            }
            catch (Exception ex)
            {
                return Error.Failure("Account.RegisterFailed", $"Lỗi khi lưu dữ liệu nhân viên: {ex.Message}");
            }
            finally
            {
                await uow.RollbackAsync();
            }

            // 4. Gửi thông báo realtime qua SignalR tới nhóm Quản lý (sau khi transaction đã commit)
            foreach (var notification in notifications)
            {
                await accNotifier.NotifyAccountCreatedAsync(notification);
            }

            return createdStaffs;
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

        public async Task<ErrorOr<Success>> ChangeOwnPasswordAsync(string username, string currentPassword, string newPassword)
        {
            if (string.IsNullOrWhiteSpace(currentPassword))
                return Error.Validation("Account.EmptyCurrentPassword", "Vui lòng nhập mật khẩu hiện tại!");

            if (string.IsNullOrWhiteSpace(newPassword) || newPassword.Length < 6)
                return Error.Validation("Account.ShortPassword", "Mật khẩu mới phải có ít nhất 6 ký tự!");

            var account = await AccRepo.GetByUsernameAsync(username);
            if (account == null)
                return Error.NotFound("Account.NotFound", "Không tìm thấy thông tin tài khoản!");

            string hashPwd = account.MatKhau?.Trim() ?? string.Empty;
            if (!BCrypt.Net.BCrypt.Verify(currentPassword, hashPwd))
                return Error.Unauthorized("Account.InvalidCurrentPassword", "Mật khẩu hiện tại không chính xác!");

            string newHash = BCrypt.Net.BCrypt.HashPassword(newPassword);
            bool updated = await AccRepo.UpdatePasswordHashAsync(username, newHash);
            if (!updated)
                return Error.Failure("Account.UpdateFailed", "Không thể cập nhật mật khẩu!");

            return Result.Success;
        }

        public async Task<ErrorOr<StaffDATA>> GetProfileAsync(string maNV)
        {
            if (string.IsNullOrWhiteSpace(maNV))
                return Error.Unauthorized("Account.Unauthorized", "Không xác định được mã nhân viên hiện tại.");

            var staff = await StaffRepo.GetByMaNVAsync(maNV);
            if (staff == null)
                return Error.NotFound("Staff.NotFound", "Không tìm thấy thông tin hồ sơ nhân viên!");

            return staff;
        }

        public async Task<ErrorOr<StaffDATA>> UpdateProfileAsync(string maNV, UpdateProfileRequest request)
        {
            if (string.IsNullOrWhiteSpace(maNV))
                return Error.Unauthorized("Account.Unauthorized", "Không xác định được mã nhân viên hiện tại.");

            if (string.IsNullOrWhiteSpace(request.HoTen))
                return Error.Validation("Account.EmptyHoTen", "Họ tên không được để trống!");

            var staff = await StaffRepo.GetByMaNVAsync(maNV);
            if (staff == null)
                return Error.NotFound("Staff.NotFound", "Không tìm thấy hồ sơ nhân viên!");

            if (!string.IsNullOrWhiteSpace(request.GioiTinh))
            {
                var gender = request.GioiTinh.Trim();
                if (gender is not ("Nam" or "Nữ" or "Khác"))
                    return Error.Validation("Account.InvalidGender", "Giới tính phải là Nam, Nữ hoặc Khác.");
            }

            if (!string.IsNullOrWhiteSpace(request.SoDienThoai)
                && await StaffRepo.IsPhoneUsedByOtherAsync(request.SoDienThoai, staff.NhanVienID))
            {
                return Error.Conflict("Account.DuplicatePhone", "Số điện thoại đã được nhân viên khác sử dụng!");
            }

            if (!string.IsNullOrWhiteSpace(request.Email)
                && await AccRepo.IsEmailUsedByOtherAsync(request.Email, staff.NhanVienID))
            {
                return Error.Conflict("Account.DuplicateEmail", "Email này đã được tài khoản khác sử dụng!");
            }

            await uow.BeginTransactionAsync();
            try
            {
                await StaffRepo.UpdateProfileAsync(
                    staff.NhanVienID,
                    request.HoTen,
                    request.GioiTinh,
                    request.SoDienThoai,
                    request.DiaChi);

                if (request.Email != null)
                {
                    await AccRepo.UpdateEmailAsync(staff.NhanVienID, request.Email);
                }

                await uow.CommitAsync();
            }
            catch (Exception ex)
            {
                await uow.RollbackAsync();
                return Error.Failure("Account.UpdateProfileFailed", $"Không thể cập nhật hồ sơ: {ex.Message}");
            }

            var updated = await StaffRepo.GetByMaNVAsync(maNV);
            return updated ?? staff;
        }
    }
}
