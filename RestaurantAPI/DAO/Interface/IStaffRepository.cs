using RestaurantShared.Models.SQLData;

namespace RestaurantAPI.DAO.Interface
{
    public interface IStaffRepository
    {
        Task<StaffDATA?> GetByIdAsync(int id);
        Task<StaffDATA?> GetByMaNVAsync(string maNV);
        Task<IEnumerable<StaffDATA>> GetAllStaffAsync();
        Task<List<string>> GetExistingPhoneConflictsAsync(IReadOnlyList<string> phones);
        Task<bool> IsPhoneUsedByOtherAsync(string phone, int excludeNhanVienId);
        Task<bool> UpdateProfileAsync(int nhanVienId, string hoTen, string? gioiTinh, string? sdt, string? diaChi);

        Task<(int Id, string MaNV)> InsertAsync(string hoTen, string gioiTinh, string vaiTro,
            DateTimeOffset? ngaySinh, string? sdt, string? diaChi);
    }
}
