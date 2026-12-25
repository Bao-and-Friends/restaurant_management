using ErrorOr;
using RestaurantAPI.DAO.Interface;
using RestaurantAPI.Services.Interface;
using RestaurantAPI.Services.Interface.IHubs;
using RestaurantShared.DTOs;
using RestaurantShared.Models.SQLData;

namespace RestaurantAPI.Services.Implement
{
    public class TableService(ITableRepository tableRepo, IReservationRepository reservations,
        IActivityLogRepository activityLog, IUnitOfWork uow, IBillNotifier notifier, IBillRepository billRepo) : ITableService
    {
        public async Task<IEnumerable<TableDATA>> GetAllTablesAsync()
        {
            var tables = (await tableRepo.GetAllTablesAsync()).ToList();
            await PreviewVatAsync(tables);
            return tables;
        }

        private async Task PreviewVatAsync(IEnumerable<TableDATA> tables)
        {
            VatSettings? settings = null;
            foreach (var table in tables.Where(t => t.CheckIn.HasValue))
            {
                settings ??= await billRepo.GetVatSettingsAsync();
                table.TongTienTamTinh = VatQuote.Calculate(table.TongTienTamTinh, 0, settings.Rate).Total;
            }
        }

        public async Task<ErrorOr<Success>> ReserveTableAsync(int banId, int nhanVienId, ReserveTableRequest request)
        {
            var table = await tableRepo.GetTableByIdAsync(banId);
            if (table == null) return Error.NotFound("Table.NotFound", "Không tìm thấy bàn.");
            if (request.Validate(table.SucChua) is { } message)
                return Error.Validation("Reservation.Invalid", message);

            await uow.BeginTransactionAsync();
            try
            {
                // UPDATE có điều kiện để chỉ một máy có thể giữ bàn, kể cả khi cùng lúc có người mở bàn.
                if (!await tableRepo.TryUpdateTableStatusAsync(banId, "Trống", "Đã Đặt"))
                    return Error.Conflict("Table.Unavailable", "Bàn không còn trống. Vui lòng chọn bàn khác.");
                if (!await reservations.TryInsertAsync(banId, nhanVienId, request))
                    return Error.Conflict("Reservation.Conflict", "Bàn đã có phiếu, hóa đơn hoặc sức chứa vừa thay đổi.");
                await activityLog.WriteAsync(nhanVienId, "Quản lý bàn", "Đặt bàn", table.TenBan);
                await uow.CommitAsync();
            }
            finally
            {
                await uow.RollbackAsync();
            }

            await notifier.NotifyActivityLogChangedAsync();
            await notifier.NotifyTableStatusChangedAsync(new TableStatusNotification(
                banId, table.MaBan, table.TenBan, "Đã Đặt", null, null));
            return Result.Success;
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
                return Error.Conflict("Table.UpdateFail", "Không thể cập nhật bàn. Kiểm tra lại sức chứa so với số khách đã đặt.");

            await PreviewVatAsync([updated]);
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
