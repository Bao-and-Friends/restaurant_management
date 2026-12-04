using RestaurantShared.Models.SQLData;

namespace RestaurantAPI.DAO.Interface
{
    public interface IStaffRepository
    {
        Task<StaffDATA?> GetByIdAsync(int id);
        Task<StaffDATA?> GetByMaNVAsync(string maNV);
        Task<IEnumerable<StaffDATA>> GetAllStaffAsync();
        Task<List<string>> GetExistingPhoneConflictsAsync(IReadOnlyList<string> phones);

        Task<(int Id, string MaNV)> InsertAsync(string hoTen, string gioiTinh, string vaiTro,
            DateTimeOffset? ngaySinh, string? sdt, string? diaChi);
    }
}
