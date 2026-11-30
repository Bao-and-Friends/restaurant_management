using ErrorOr;
using RestaurantAPI.DAO;
using RestaurantAPI.DAO.Interface;
using RestaurantAPI.Services.Interface;
using RestaurantShared.DTOs;
using RestaurantShared.Models.SQLData;

namespace RestaurantAPI.Services.Implement
{
    public class TableService(ITableRepository tableRepo) : ITableService
    {
        public async Task<IEnumerable<TableDATA>> GetAllTablesAsync()
        {
            return await tableRepo.GetAllTablesAsync();
        }

        public async Task<ErrorOr<Success>> InsertTableAsync(AddTableRequest request)
        {
            if (request.SucChua <= 0)
                return Error.Validation("Table.WrongCapacity", "Sức chứa của bàn phải là số nguyên dương lớn hơn 0!");

            if (string.IsNullOrWhiteSpace(request.TenBan))
                return Error.Validation("Table.EmptyTableName", "Vui lòng điền tên bàn!");

            if (await tableRepo.ExistsByTenBanAsync(request.TenBan))
                return Error.Conflict("Table.DuplicateTableName", $"Bàn '{request.TenBan.Trim()}' đã tồn tại!");

            var maBan = request.MaBan?.Trim();
            if (!string.IsNullOrWhiteSpace(maBan) &&
                !string.Equals(maBan, "VIP", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(maBan, "B", StringComparison.OrdinalIgnoreCase) &&
                await tableRepo.ExistsByMaBanAsync(maBan))
            {
                return Error.Conflict("Table.DuplicateTableCode", $"Mã bàn '{maBan}' đã tồn tại!");
            }

            var result = await tableRepo.AddTable(request);
            if (!result)
                return Error.Failure("Table.CreateFail", "Lỗi khi thêm bàn vào cơ sở dữ liệu!");

            return Result.Success;
        }
    }
}
