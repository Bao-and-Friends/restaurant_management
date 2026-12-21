using RestaurantAPI.DAO.Interface;
using RestaurantAPI.Services.Interface;
using RestaurantAPI.Services.Interface.IHubs;
using RestaurantShared.DTOs;
using RestaurantShared.Models.SQLData;
using ErrorOr;
using Microsoft.Data.SqlClient;

namespace RestaurantAPI.Services.Implement
{
    public class StaffService(IStaffRepository staffRepo, IAccountRepository accounts,
        IUnitOfWork uow, IAccountNotifier notifier) : IStaffService
    {
        public async Task<IEnumerable<StaffDATA>> GetAllStaffAsync()
        {
            return await staffRepo.GetAllStaffAsync();
        }

        public async Task<ErrorOr<Success>> UpdateStaffAsync(string managerCode, int id, UpdateStaffRequest request)
        {
            if (id <= 0 || request.Original is null || request.Changes is null)
                return Error.Validation("Staff.Invalid", "Thiếu thông tin nhân viên cần cập nhật.");

            var changes = request.Changes.Normalize();
            if (changes.ValidationError() is string error)
                return Error.Validation("Staff.Invalid", error);

            await uow.BeginTransactionAsync();
            try
            {
                // Khóa thẻ đích trước để hai yêu cầu sửa cùng thẻ lần lượt đọc bản mới nhất.
                var staff = await staffRepo.GetForUpdateAsync(id);
                if (!await staffRepo.HasCurrentAccessAsync(managerCode, "Quản lý"))
                    return Error.Forbidden("Staff.Forbidden", "Chỉ quản lý đang làm việc được sửa nhân viên.");
                if (staff == null)
                    return Error.NotFound("Staff.NotFound", "Không tìm thấy nhân viên này.");

                var current = StaffEditData.FromStaff(staff);
                if (current != request.Original.Normalize())
                    return Error.Conflict("Staff.Changed", "Thông tin đã được người khác cập nhật. Hãy đóng và mở lại thẻ nhân viên.");

                bool accessChanged = current.VaiTro != changes.VaiTro || current.TrangThai != changes.TrangThai;
                if (accessChanged && string.Equals(staff.MaNV, managerCode, StringComparison.OrdinalIgnoreCase))
                    return Error.Validation("Staff.SelfAccess", "Bạn không thể tự đổi vai trò hoặc trạng thái làm việc của mình.");

                if (changes.SoDienThoai != null && await staffRepo.IsPhoneUsedByOtherAsync(changes.SoDienThoai, id))
                    return Error.Conflict("Staff.Phone", "Số điện thoại đã được nhân viên khác sử dụng.");
                if (changes.Email != null && await accounts.IsEmailUsedByOtherAsync(changes.Email, id))
                    return Error.Conflict("Staff.Email", "Email đã được tài khoản khác sử dụng.");

                if (!await staffRepo.UpdateStaffAsync(id, changes))
                    return Error.Conflict("Staff.UpdateFailed", "Không thể cập nhật thông tin nhân viên.");
                if (current.Email != changes.Email && !await accounts.UpdateEmailAsync(id, changes.Email))
                    return Error.Conflict("Staff.NoAccount", "Nhân viên chưa có tài khoản để lưu email.");

                await uow.CommitAsync();
                await notifier.NotifyStaffUpdatedAsync(staff.MaNV, accessChanged);
                return Result.Success;
            }
            catch (SqlException ex) when (ex.Number is 2601 or 2627)
            {
                return Error.Conflict("Staff.Duplicate", "Số điện thoại hoặc email đã được sử dụng.");
            }
            catch (SqlException ex) when (ex.Number == 1205)
            {
                return Error.Conflict("Staff.ConcurrentEdit", "Có cập nhật đồng thời. Hãy đóng và mở lại thẻ để kiểm tra thông tin mới nhất.");
            }
            finally
            {
                await uow.RollbackAsync();
            }
        }
    }
}
