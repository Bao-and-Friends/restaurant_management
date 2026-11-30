using ErrorOr;
using RestaurantShared.DTOs;
using RestaurantShared.Models.SQLData;

namespace RestaurantAPI.DAO.Interface
{
    public interface ITableRepository
    {
        Task<IEnumerable<TableDATA>> GetAllTablesAsync();
        Task<bool> AddTable(AddTableRequest request);
        Task<bool> ExistsByMaBanAsync(string maBan);
        Task<bool> ExistsByTenBanAsync(string tenBan);
    }
}
