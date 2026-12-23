using ErrorOr;
using RestaurantShared.DTOs;
using RestaurantShared.Models.SQLData;

namespace RestaurantAPI.Services.Interface
{
    public interface ITableService
    {
        Task<IEnumerable<TableDATA>> GetAllTablesAsync();
        Task<ErrorOr<Success>> ReserveTableAsync(int banId, int nhanVienId, ReserveTableRequest request);
        Task<ErrorOr<TableDATA>> InsertTableAsync(AddTableRequest request);
        Task<ErrorOr<List<TableDATA>>> InsertTablesAsync(IReadOnlyList<AddTableRequest> requests);
        Task<ErrorOr<TableDATA>> UpdateTableAsync(int banId, UpdateTableRequest request);
        Task<ErrorOr<Success>> DeleteTableAsync(int banId);
    }
}
