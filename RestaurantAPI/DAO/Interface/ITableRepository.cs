using RestaurantShared.DTOs;
using RestaurantShared.Models.SQLData;

namespace RestaurantAPI.DAO.Interface
{
    public interface ITableRepository
    {
        Task<IEnumerable<TableDATA>> GetAllTablesAsync();
        Task<TableDATA?> GetTableByIdAsync(int banId);
        Task UpdateTableStatusAsync(int banId, string trangThai);
        Task<bool> TryUpdateTableStatusAsync(int banId, string expectedStatus, string newStatus);
        Task<(List<string> ExistingTenBans, List<string> ExistingMaBans)> GetExistingConflictsAsync(
            IReadOnlyList<string> tenBans,
            IReadOnlyList<string> maBans);
        Task<List<TableDATA>> AddTablesAsync(IReadOnlyList<AddTableRequest> requests);
        Task<(bool DuplicateName, bool DuplicateCode)> GetUpdateConflictsAsync(int banId, string tenBan, string? maBan);
        Task<TableDATA?> UpdateTableAsync(int banId, string? maBan, string tenBan, int sucChua);
        Task<bool> HasTableHistoryAsync(int banId);
        Task DeleteTableAsync(int banId);
    }
}
