using RestaurantShared.Models.SQLData;
using RestaurantShared.DTOs;

namespace RestaurantAPI.DAO.Interface
{
    public interface IStaffRepository
    {
        Task<StaffDATA?> GetActiveByIdAsync(int id);
        Task<bool> HasCurrentAccessAsync(string maNV, string role);
        Task<StaffDATA?> GetForUpdateAsync(int id);
        Task<bool> UpdateStaffAsync(int id, StaffEditData data);
        Task<StaffDATA?> GetByMaNVAsync(string maNV);
        Task<IEnumerable<StaffDATA>> GetAllStaffAsync();
        Task<List<string>> GetExistingPhoneConflictsAsync(IReadOnlyList<string> phones);
        Task<bool> IsPhoneUsedByOtherAsync(string phone, int excludeNhanVienId);
        Task<bool> UpdateProfileAsync(int nhanVienId, string hoTen, string? gioiTinh, string? sdt, string? diaChi);

        Task<(int Id, string MaNV)> InsertAsync(string hoTen, string gioiTinh, string vaiTro,
            DateTimeOffset? ngaySinh, string? sdt, string? diaChi);
    }
}
