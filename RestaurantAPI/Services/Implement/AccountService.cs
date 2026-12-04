using ErrorOr;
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
                    await AccRepo.InsertAccountAsync(nvId, username, passwordHash, email);

                    createdStaffs.Add(new StaffDATA
                    {
                        NhanVienID = nvId,
                        MaNV = maNV,
                        HoTen = hoTen,
                        NgaySinh = item.NgaySinh ?? DateTimeOffset.MinValue,
                        GioiTinh = gioiTinh,
                        SoDienThoai = sdt ?? string.Empty,
                        DiaChi = diaChi ?? string.Empty,
                        VaiTro = vaiTro,
                        Email = email,
                        TrangThai = "Hoạt động"
                    });

                    notifications.Add(new NewAccountNotification(maNV, username, hoTen, vaiTro, sdt, email));
                }

                await uow.CommitAsync();
            }
            catch (Exception ex)
            {
                await uow.RollbackAsync();
                return Error.Failure("Account.RegisterFailed", $"Lỗi khi lưu dữ liệu nhân viên: {ex.Message}");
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
    }
}
