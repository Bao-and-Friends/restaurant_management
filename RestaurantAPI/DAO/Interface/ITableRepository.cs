using RestaurantShared.DTOs;
using RestaurantShared.Models.SQLData;

namespace RestaurantAPI.DAO.Interface
{
    public interface ITableRepository
    {
        Task<IEnumerable<TableDATA>> GetAllTablesAsync();
        Task<TableDATA?> GetTableByIdAsync(int banId);
        Task UpdateTableStatusAsync(int banId, string trangThai);
        Task<(List<string> ExistingTenBans, List<string> ExistingMaBans)> GetExistingConflictsAsync(
            IReadOnlyList<string> tenBans,
            IReadOnlyList<string> maBans);
        Task<List<TableDATA>> AddTablesAsync(IReadOnlyList<AddTableRequest> requests);
    }
}
