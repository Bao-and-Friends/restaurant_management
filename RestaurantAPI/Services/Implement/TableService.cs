using ErrorOr;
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

        public async Task<ErrorOr<TableDATA>> InsertTableAsync(AddTableRequest request)
        {
            var result = await InsertTablesAsync([request]);
            if (result.IsError)
                return result.Errors;

            return result.Value[0];
        }

        public async Task<ErrorOr<List<TableDATA>>> InsertTablesAsync(IReadOnlyList<AddTableRequest> requests)
        {
            if (requests is null || requests.Count == 0)
                return Error.Validation("Table.EmptyList", "Danh sách bàn cần thêm không được rỗng!");

            var seenTenBans = new HashSet<string>(StringComparer.OrdinalIgnoreCase);//công cụ kiểm tra nhanh sự tồn tại của Tenban trong RAM
            var seenMaBans = new HashSet<string>(StringComparer.OrdinalIgnoreCase);//công cụ kiểm tra nhanh sự tồn tại của MaBan trong List request(RAM)

            for (int i = 0; i < requests.Count; i++)
            {
                var item = requests[i];
                int stt = i + 1;

                if (string.IsNullOrWhiteSpace(item.TenBan))
                    return Error.Validation("Table.EmptyTableName", $"Bàn thứ {stt}: Vui lòng điền tên bàn!");

                if (item.SucChua <= 0)
                    return Error.Validation("Table.WrongCapacity", $"Bàn '{item.TenBan.Trim()}': Sức chứa của bàn phải là số nguyên dương lớn hơn 0!");

                var ten = item.TenBan.Trim();
                if (!seenTenBans.Add(ten))
                    return Error.Conflict("Table.DuplicateInRequest", $"Tên bàn '{ten}' bị lặp lại trong danh sách gửi lên!");

                if (!string.IsNullOrWhiteSpace(item.MaBan))
                {
                    var ma = item.MaBan.Trim();
                    if (!seenMaBans.Add(ma))
                        return Error.Conflict("Table.DuplicateCodeInRequest", $"Mã bàn '{ma}' bị lặp lại trong danh sách gửi lên!");
                }
            }
            //Kiểm tra trung lặp dữ liệu với database
            var (existingTenBans, existingMaBans) = await tableRepo.GetExistingConflictsAsync(
                seenTenBans.ToList(),
                seenMaBans.ToList());

            if (existingTenBans.Count > 0)
                return Error.Conflict("Table.DuplicateTableName", $"Tên bàn đã tồn tại: {string.Join(", ", existingTenBans)}");

            if (existingMaBans.Count > 0)
                return Error.Conflict("Table.DuplicateTableCode", $"Mã bàn đã tồn tại: {string.Join(", ", existingMaBans)}");

            var createdTables = await tableRepo.AddTablesAsync(requests);
            if (createdTables.Count != requests.Count)
                return Error.Failure("Table.CreateFail", "Lỗi khi thêm bàn vào cơ sở dữ liệu!");

            return createdTables;
        }

        public async Task<ErrorOr<TableDATA>> UpdateTableAsync(int banId, UpdateTableRequest request)
        {
            if (banId <= 0)
                return Error.Validation("Table.InvalidId", "BanID không hợp lệ!");

            if (string.IsNullOrWhiteSpace(request.TenBan))
                return Error.Validation("Table.EmptyTableName", "Vui lòng điền tên bàn!");

            if (request.SucChua <= 0)
                return Error.Validation("Table.WrongCapacity", "Sức chứa của bàn phải lớn hơn 0!");

            var existing = await tableRepo.GetTableByIdAsync(banId);
            if (existing is null)
                return Error.NotFound("Table.NotFound", $"Không tìm thấy bàn có ID = {banId}!");

            var ten = request.TenBan.Trim();
            var ma = string.IsNullOrWhiteSpace(request.MaBan) ? null : request.MaBan.Trim();
            var (dupName, dupCode) = await tableRepo.GetUpdateConflictsAsync(banId, ten, ma);

            if (dupName)
                return Error.Conflict("Table.DuplicateTableName", $"Tên bàn '{ten}' đã tồn tại!");

            if (dupCode)
                return Error.Conflict("Table.DuplicateTableCode", $"Mã bàn '{ma}' đã tồn tại!");

            var updated = await tableRepo.UpdateTableAsync(banId, ma, ten, request.SucChua);
            if (updated is null)
                return Error.Failure("Table.UpdateFail", "Không thể cập nhật thông tin bàn!");

            return updated;
        }

        public async Task<ErrorOr<Success>> DeleteTableAsync(int banId)
        {
            if (banId <= 0)
                return Error.Validation("Table.InvalidId", "BanID không hợp lệ!");

            var existing = await tableRepo.GetTableByIdAsync(banId);
            if (existing is null)
                return Error.NotFound("Table.NotFound", $"Không tìm thấy bàn có ID = {banId}!");

            if (!string.Equals(existing.TrangThai?.Trim(), "Trống", StringComparison.OrdinalIgnoreCase))
                return Error.Conflict("Table.NotEmpty", $"Bàn '{existing.TenBan}' đang ở trạng thái '{existing.TrangThai}', không thể xóa!");

            if (await tableRepo.HasTableHistoryAsync(banId))
                return Error.Conflict("Table.InUse", $"Bàn '{existing.TenBan}' đã phát sinh dữ liệu hóa đơn hoặc đặt bàn, không thể xóa!");

            await tableRepo.DeleteTableAsync(banId);
            return Result.Success;
        }
    }
}
