using ErrorOr;
using RestaurantShared.DTOs;
using RestaurantShared.Models.SQLData;

namespace RestaurantAPI.Services.Interface
{
    public interface ITableService
    {
        Task<IEnumerable<TableDATA>> GetAllTablesAsync();
        Task<ErrorOr<Success>> InsertTableAsync(AddTableRequest request);
    }
}
