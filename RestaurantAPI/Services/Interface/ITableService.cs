using ErrorOr;
using RestaurantShared.DTOs;
using RestaurantShared.Models.SQLData;

namespace RestaurantAPI.Services.Interface
{
    public interface ITableService
    {
        Task<IEnumerable<TableDATA>> GetAllTablesAsync();
        Task<ErrorOr<TableDATA>> InsertTableAsync(AddTableRequest request);
        Task<ErrorOr<List<TableDATA>>> InsertTablesAsync(IReadOnlyList<AddTableRequest> requests);
    }
}
