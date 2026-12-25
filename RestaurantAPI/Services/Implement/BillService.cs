using ErrorOr;
using RestaurantAPI.DAO.Interface;
using RestaurantAPI.Services.Interface;
using RestaurantAPI.Services.Interface.IHubs;
using RestaurantShared.DTOs;
using RestaurantShared.Models.SQLData;

namespace RestaurantAPI.Services.Implement
{
    public class BillService(
        IUnitOfWork uow,
        IBillRepository billRepo,
        IBillDetailRepository billDetailRepo,
        ITableRepository tableRepo,
        IDishRepository dishRepo,
        IReservationRepository reservationRepo,
        IAdjustmentLogRepository adjustmentLogRepo,
        IActivityLogRepository activityLog,
        IRecipeRepository recipes,
        IDishNotifier dishNotifier,
        IBillNotifier billNotifier) : IBillService
    {
        public async Task<IEnumerable<BillDATA>> GetAllBillsAsync()
        {
            var bills = (await billRepo.GetAllBillAsync()).ToList();
            await PreviewVatAsync(bills);
            return bills;
        }

        // Tạm tính theo cấu hình hiện tại. Chỉ checkout mới chốt tiền thuế vào HOADON.
        private async Task PreviewVatAsync(IEnumerable<BillDATA> bills)
        {
            VatSettings? settings = null;
            foreach (var bill in bills.Where(IsOpenBill))
            {
                settings ??= await billRepo.GetVatSettingsAsync();
                var quote = VatQuote.Calculate(bill.TongTienHang + bill.PhuThu, bill.GiamGia, settings.Rate);
                bill.VatRate = settings.Rate;
                bill.ThueVAT = quote.Tax;
                bill.TongThanhToan = quote.Total;
            }
        }

        public async Task<ErrorOr<(BillDATA Bill, List<BillDetailDATA> Items)>> GetBillWithDetailsByIdAsync(int hoaDonId)
        {
            if (hoaDonId <= 0)
                return Error.Validation("Bill.InvalidId", "HoaDonID không hợp lệ!");

            var bill = await billRepo.GetBillByIdAsync(hoaDonId);
            if (bill is null)
                return Error.NotFound("Bill.NotFound", $"Không tìm thấy hóa đơn có ID = {hoaDonId}!");

            var items = await billDetailRepo.GetBillDetailsAsync(hoaDonId);
            await PreviewVatAsync([bill]);
            return (bill, items);
        }

        public async Task<ErrorOr<(BillDATA Bill, List<BillDetailDATA> Items)>> GetActiveBillByTableAsync(int banId)
        {
            if (banId <= 0)
                return Error.Validation("Table.InvalidId", "BanID không hợp lệ!");

            var table = await tableRepo.GetTableByIdAsync(banId);
            if (table is null)
                return Error.NotFound("Table.NotFound", $"Không tìm thấy bàn có ID = {banId}!");

            var bill = await billRepo.GetActiveBillByTableIdAsync(banId);
            if (bill is null)
                return Error.NotFound("Bill.NotOpen", $"Bàn '{table.TenBan}' hiện chưa có hóa đơn đang mở!");

            var items = await billDetailRepo.GetBillDetailsAsync(bill.HoaDonID);
            await PreviewVatAsync([bill]);
            return (bill, items);
        }

        public async Task<ErrorOr<(BillDATA Bill, List<BillDetailDATA> Items)>> OpenTableAsync(int banId, int nhanVienId, string? ghiChu)
        {
            if (banId <= 0)
                return Error.Validation("Table.InvalidId", "BanID không hợp lệ!");

            var table = await tableRepo.GetTableByIdAsync(banId);
            if (table is null)
                return Error.NotFound("Table.NotFound", $"Không tìm thấy bàn có ID = {banId}!");

            string status = table.TrangThai?.Trim() ?? string.Empty;
            if (!status.Equals("Trống", StringComparison.OrdinalIgnoreCase) &&
                !status.Equals("Đã Đặt", StringComparison.OrdinalIgnoreCase))
            {
                return Error.Conflict("Table.CannotOpen", $"Bàn '{table.TenBan}' đang ở trạng thái '{table.TrangThai}', không thể mở bàn!");
            }

            var existingActiveBill = await billRepo.GetActiveBillByTableIdAsync(banId);
            if (existingActiveBill is not null)
                return Error.Conflict("Bill.AlreadyOpen", $"Bàn '{table.TenBan}' đã có hóa đơn '{existingActiveBill.MaHoaDon}' chưa thanh toán!");

            string? normalizedNote = string.IsNullOrWhiteSpace(ghiChu) ? null : ghiChu.Trim();
            BillDATA? createdBill;

            await uow.BeginTransactionAsync();
            try
            {
                if (!await tableRepo.TryUpdateTableStatusAsync(banId, status, "Có Khách"))
                    return Error.Conflict("Table.StatusChanged", "Trạng thái bàn vừa thay đổi. Vui lòng tải lại.");

                // Nếu bàn đang đặt trước thì tự động chuyển phiếu đặt bàn sang Đã nhận bàn
                if (status.Equals("Đã Đặt", StringComparison.OrdinalIgnoreCase))
                    await reservationRepo.MarkPendingReservationAsArrivedAsync(banId);

                var newBillId = await billRepo.CreateEmptyBillAsync(banId, nhanVienId, normalizedNote);
                createdBill = await billRepo.GetBillByIdAsync(newBillId);
                if (createdBill is null)
                    return Error.Failure("Bill.LoadFailed", "Không thể tải lại hóa đơn vừa tạo!");

                await activityLog.WriteAsync(nhanVienId, "Quản lý bàn", "Mở bàn",
                    $"{table.TenBan} · {createdBill.MaHoaDon}", createdBill.ThoiGianVao);
                await uow.CommitAsync();
            }
            catch (Exception ex)
            {
                return Error.Failure("Bill.OpenTableFailed", $"Lỗi khi mở bàn: {ex.Message}");
            }
            finally
            {
                await uow.RollbackAsync();
            }

            await billNotifier.NotifyActivityLogChangedAsync();
            await billNotifier.NotifyTableStatusChangedAsync(new TableStatusNotification(
                table.BanID,
                table.MaBan,
                table.TenBan,
                "Có Khách",
                createdBill.ThoiGianVao,
                createdBill.HoaDonID
            ));

            await PreviewVatAsync([createdBill]);
            return (createdBill, new List<BillDetailDATA>());
        }

        public async Task<ErrorOr<Success>> CancelOpenTableAsync(int banId, int nhanVienId, string? lyDo)
        {
            if (banId <= 0)
                return Error.Validation("Table.InvalidId", "BanID không hợp lệ!");

            var table = await tableRepo.GetTableByIdAsync(banId);
            if (table is null)
                return Error.NotFound("Table.NotFound", $"Không tìm thấy bàn có ID = {banId}!");

            var bill = await billRepo.GetActiveBillByTableIdAsync(banId);
            if (bill is null)
                return Error.NotFound("Bill.NotOpen", $"Bàn '{table.TenBan}' hiện không có hóa đơn nào đang mở!");

            string? normalizedReason = string.IsNullOrWhiteSpace(lyDo) ? null : lyDo.Trim();

            await uow.BeginTransactionAsync();
            try
            {
                var lockedBill = await billRepo.GetBillByIdAsync(bill.HoaDonID, lockForUpdate: true);
                if (lockedBill is null || !IsOpenBill(lockedBill))
                    return Error.Conflict("Bill.AlreadyClosed", "Hóa đơn đang mở đã thay đổi. Vui lòng tải lại.");

                var items = await billDetailRepo.GetBillDetailsAsync(bill.HoaDonID);
                if (items.Count > 0)
                    return Error.Conflict("Bill.HasItems", "Không thể hủy mở bàn khi hóa đơn vẫn còn món! Vui lòng xóa hết món trước.");

                await billRepo.CancelBillAsync(bill.HoaDonID, normalizedReason);
                await tableRepo.UpdateTableStatusAsync(banId, "Trống");
                await adjustmentLogRepo.InsertAdjustmentLogAsync(
                    bill.HoaDonID,
                    nhanVienId,
                    "Hủy mở bàn",
                    $"Bàn {table.TenBan} - Hóa đơn {bill.MaHoaDon}",
                    "Đã hủy hóa đơn và trả bàn Trống",
                    normalizedReason);

                await activityLog.WriteAsync(nhanVienId, "Quản lý bàn", "Hủy mở bàn", $"{table.TenBan} · {bill.MaHoaDon}");
                await uow.CommitAsync();
            }
            catch (Exception ex)
            {
                return Error.Failure("Bill.CancelOpenTableFailed", $"Lỗi khi hủy mở bàn: {ex.Message}");
            }
            finally
            {
                await uow.RollbackAsync();
            }

            await billNotifier.NotifyActivityLogChangedAsync();
            await billNotifier.NotifyTableStatusChangedAsync(new TableStatusNotification(
                table.BanID,
                table.MaBan,
                table.TenBan,
                "Trống",
                null,
                null
            ));

            return Result.Success;
        }

        public async Task<ErrorOr<Success>> FinishCleaningTableAsync(int banId, int nhanVienId)
        {
            if (banId <= 0)
                return Error.Validation("Table.InvalidId", "BanID không hợp lệ!");

            var table = await tableRepo.GetTableByIdAsync(banId);
            if (table is null)
                return Error.NotFound("Table.NotFound", $"Không tìm thấy bàn có ID = {banId}!");

            string status = table.TrangThai?.Trim() ?? string.Empty;
            if (!status.Equals("Chờ Dọn", StringComparison.OrdinalIgnoreCase) &&
                !status.Equals("Chưa dọn", StringComparison.OrdinalIgnoreCase))
            {
                return Error.Conflict("Table.CannotFinishCleaning",
                    $"Bàn '{table.TenBan}' đang ở trạng thái '{table.TrangThai}', không ở trạng thái Chờ Dọn!");
            }

            await uow.BeginTransactionAsync();
            try
            {
                if (!await tableRepo.TryUpdateTableStatusAsync(banId, status, "Trống"))
                    return Error.Conflict("Table.StatusChanged", "Trạng thái bàn vừa thay đổi. Vui lòng tải lại.");

                await activityLog.WriteAsync(nhanVienId, "Quản lý bàn", "Dọn bàn xong", table.TenBan);
                await uow.CommitAsync();
            }
            finally
            {
                await uow.RollbackAsync();
            }

            await billNotifier.NotifyActivityLogChangedAsync();
            await billNotifier.NotifyTableStatusChangedAsync(new TableStatusNotification(
                table.BanID,
                table.MaBan,
                table.TenBan,
                "Trống",
                null,
                null
            ));

            return Result.Success;
        }

        public async Task<ErrorOr<(BillDATA Bill, List<BillDetailDATA> Items)>> AddOrderItemsAsync(
            int hoaDonId, int nhanVienId, IReadOnlyList<OrderItemRequest> items)
        {
            if (hoaDonId <= 0)
                return Error.Validation("Bill.InvalidId", "HoaDonID không hợp lệ!");

            if (items is null || items.Count == 0)
                return Error.Validation("Bill.EmptyOrderItems", "Danh sách món gọi không được rỗng!");

            for (int i = 0; i < items.Count; i++)
            {
                if (items[i].MonID <= 0)
                    return Error.Validation("Dish.InvalidId", $"Món thứ {i + 1}: MonID không hợp lệ!");
                if (items[i].SoLuong <= 0)
                    return Error.Validation("Bill.InvalidQuantity", $"Món thứ {i + 1}: Số lượng phải lớn hơn 0!");
            }

            BillDATA? bill;
            OrderNotice? notice = null;
            bool stockChanged = false;
            await uow.BeginTransactionAsync();
            try
            {
                bill = await billRepo.GetBillByIdAsync(hoaDonId, lockForUpdate: true);
                if (bill is null)
                    return Error.NotFound("Bill.NotFound", $"Không tìm thấy hóa đơn có ID = {hoaDonId}!");

                if (!IsOpenBill(bill))
                    return Error.Conflict("Bill.AlreadyClosed", $"Hóa đơn '{bill.MaHoaDon}' đã '{bill.TrangThai}', không thể gọi thêm món!");

                var distinctMonIds = items.Select(x => x.MonID).Distinct().ToList();
                var dishes = await dishRepo.GetDishesForOrderingAsync(distinctMonIds);
                var dishMap = dishes.ToDictionary(d => d.MonID);

                foreach (var monId in distinctMonIds)
                {
                    if (!dishMap.TryGetValue(monId, out var dish))
                        return Error.NotFound("Dish.NotFound", $"Không tìm thấy món có ID = {monId}!");

                    if (!DishDATA.IsAvailableForOrdering(dish.TrangThai))
                        return DishUnavailable(dish);
                }

                await recipes.LockOrderStockAsync(distinctMonIds);
                var lines = new List<OrderLineChange>();
                var portions = new List<OrderedPortions>();
                foreach (var item in items)
                {
                    var dish = dishMap[item.MonID];
                    string? normalizedNote = string.IsNullOrWhiteSpace(item.GhiChu) ? null : item.GhiChu.Trim();

                    // Gộp tăng số lượng nếu trùng cả MonID và GhiChu; khác GhiChu thì tách dòng mới
                    var existing = await billDetailRepo.FindMatchingOrderItemAsync(bill.HoaDonID, item.MonID, normalizedNote);
                    int before = existing?.SoLuong ?? 0;
                    lines.Add(new(item.MonID, dish.TenMon, before, checked(before + item.SoLuong),
                        existing?.DonGia ?? dish.DonGia, normalizedNote));
                    if (existing is not null)
                    {
                        await billDetailRepo.UpdateOrderItemAsync(
                            existing.ChiTietID,
                            checked(existing.SoLuong + item.SoLuong),
                            normalizedNote,
                            refreshTime: true);
                        portions.Add(new(existing.ChiTietID, item.MonID, existing.SoLuong, item.SoLuong));
                    }
                    else
                    {
                        var detailId = await billDetailRepo.InsertOrderItemAsync(
                            bill.HoaDonID,
                            item.MonID,
                            item.SoLuong,
                            dish.DonGia,
                            normalizedNote);
                        portions.Add(new(detailId, item.MonID, 0, item.SoLuong));
                    }
                }
                stockChanged = await recipes.ConsumeAsync(hoaDonId, portions);

                await billRepo.RecalculateBillTotalsAsync(bill.HoaDonID);
                notice = await adjustmentLogRepo.RecordOrderAsync(hoaDonId, nhanVienId,
                    bill.TongTienHang == 0 ? "Gọi món lần đầu" : "Gọi thêm món",
                    new(bill.TenBan ?? "Mang về", bill.TongTienHang, lines));
                await uow.CommitAsync();
            }
            catch (InsufficientStockException)
            {
                return Error.Conflict("Stock.Insufficient", "Không đủ nguyên liệu. Vui lòng kiểm tra lại số lượng món.");
            }
            catch (Exception ex)
            {
                return Error.Failure("Bill.AddOrderItemsFailed", $"Lỗi khi gọi món: {ex.Message}");
            }
            finally
            {
                await uow.RollbackAsync();
            }
            if (notice != null) await billNotifier.NotifyNewOrderAsync(notice);
            if (stockChanged) await dishNotifier.NotifyDishCatalogChangedAsync();

            return await ReloadAndNotifyOrderUpdatedAsync(bill.HoaDonID, bill.BanID, "AddItems");
        }

        public async Task<ErrorOr<(BillDATA Bill, List<BillDetailDATA> Items)>> UpdateOrderItemAsync(
            int chiTietId, int nhanVienId, UpdateOrderItemRequest request)
        {
            if (chiTietId <= 0)
                return Error.Validation("Bill.InvalidOrderItemId", "ChiTietID không hợp lệ!");

            if (request.SoLuong < 0)
                return Error.Validation("Bill.InvalidQuantity", "Số lượng món không được nhỏ hơn 0!");

            var existing = await billDetailRepo.GetOrderItemByIdAsync(chiTietId);
            if (existing is null)
                return Error.NotFound("Bill.OrderItemNotFound", $"Không tìm thấy chi tiết món có ID = {chiTietId}!");

            int hoaDonId = existing.HoaDonID;
            BillDATA? bill;
            string? normalizedReason = string.IsNullOrWhiteSpace(request.LyDo) ? null : request.LyDo.Trim();

            OrderNotice? notice = null;
            bool stockChanged = false;
            await uow.BeginTransactionAsync();
            try
            {
                bill = await billRepo.GetBillByIdAsync(hoaDonId, lockForUpdate: true);
                if (bill is null)
                    return Error.NotFound("Bill.NotFound", "Không tìm thấy hóa đơn chứa món này!");
                if (!IsOpenBill(bill))
                    return Error.Conflict("Bill.AlreadyClosed", $"Hóa đơn '{bill.MaHoaDon}' đã '{bill.TrangThai}', không thể điều chỉnh món!");

                existing = await billDetailRepo.GetOrderItemByIdAsync(chiTietId);
                if (existing is null)
                    return Error.NotFound("Bill.OrderItemNotFound", $"Không tìm thấy chi tiết món có ID = {chiTietId}!");

                if (request.SoLuong > existing.SoLuong)
                {
                    var dish = (await dishRepo.GetDishesForOrderingAsync([existing.MonID])).SingleOrDefault();
                    if (dish is null)
                        return Error.NotFound("Dish.NotFound", $"Không tìm thấy món '{existing.TenMon}'!");
                    if (!DishDATA.IsAvailableForOrdering(dish.TrangThai))
                        return DishUnavailable(dish);
                    stockChanged = await recipes.ConsumeAsync(hoaDonId,
                        [new(chiTietId, existing.MonID, existing.SoLuong, request.SoLuong - existing.SoLuong)]);
                }
                else if (request.SoLuong < existing.SoLuong)
                    stockChanged = await recipes.ReturnAsync(hoaDonId, chiTietId, request.SoLuong);

                string? normalizedNote = request.GhiChu is null
                    ? existing.GhiChu
                    : (string.IsNullOrWhiteSpace(request.GhiChu) ? null : request.GhiChu.Trim());
                if (request.SoLuong == 0)
                    await billDetailRepo.DeleteOrderItemAsync(chiTietId);
                else
                    await billDetailRepo.UpdateOrderItemAsync(chiTietId, request.SoLuong, normalizedNote, refreshTime: false);

                if (request.SoLuong != existing.SoLuong)
                {
                    var activity = await RecordQuantityAsync(bill, nhanVienId, existing, request.SoLuong, normalizedNote, normalizedReason);
                    if (request.SoLuong > existing.SoLuong) notice = activity;
                }

                await billRepo.RecalculateBillTotalsAsync(bill.HoaDonID);
                await uow.CommitAsync();
            }
            catch (InsufficientStockException)
            {
                return Error.Conflict("Stock.Insufficient", "Không đủ nguyên liệu. Vui lòng kiểm tra lại số lượng món.");
            }
            catch (Exception ex)
            {
                return Error.Failure("Bill.UpdateOrderItemFailed", $"Lỗi khi cập nhật món: {ex.Message}");
            }
            finally
            {
                await uow.RollbackAsync();
            }
            if (notice != null) await billNotifier.NotifyNewOrderAsync(notice);
            if (stockChanged) await dishNotifier.NotifyDishCatalogChangedAsync();

            return await ReloadAndNotifyOrderUpdatedAsync(bill.HoaDonID, bill.BanID, "UpdateItem");
        }

        public async Task<ErrorOr<(BillDATA Bill, List<BillDetailDATA> Items)>> RemoveOrderItemAsync(
            int chiTietId, int nhanVienId, string? lyDo)
        {
            if (chiTietId <= 0)
                return Error.Validation("Bill.InvalidOrderItemId", "ChiTietID không hợp lệ!");

            var existing = await billDetailRepo.GetOrderItemByIdAsync(chiTietId);
            if (existing is null)
                return Error.NotFound("Bill.OrderItemNotFound", $"Không tìm thấy chi tiết món có ID = {chiTietId}!");

            int hoaDonId = existing.HoaDonID;
            BillDATA? bill;
            string? normalizedReason = string.IsNullOrWhiteSpace(lyDo) ? null : lyDo.Trim();

            bool stockChanged = false;
            await uow.BeginTransactionAsync();
            try
            {
                bill = await billRepo.GetBillByIdAsync(hoaDonId, lockForUpdate: true);
                if (bill is null)
                    return Error.NotFound("Bill.NotFound", "Không tìm thấy hóa đơn chứa món này!");
                if (!IsOpenBill(bill))
                    return Error.Conflict("Bill.AlreadyClosed", $"Hóa đơn '{bill.MaHoaDon}' đã '{bill.TrangThai}', không thể điều chỉnh món!");

                existing = await billDetailRepo.GetOrderItemByIdAsync(chiTietId);
                if (existing is null)
                    return Error.NotFound("Bill.OrderItemNotFound", $"Không tìm thấy chi tiết món có ID = {chiTietId}!");

                stockChanged = await recipes.ReturnAsync(hoaDonId, chiTietId, 0);
                await billDetailRepo.DeleteOrderItemAsync(chiTietId);
                await RecordQuantityAsync(bill, nhanVienId, existing, 0, existing.GhiChu, normalizedReason);

                await billRepo.RecalculateBillTotalsAsync(bill.HoaDonID);
                await uow.CommitAsync();
            }
            catch (Exception ex)
            {
                return Error.Failure("Bill.RemoveOrderItemFailed", $"Lỗi khi xóa món: {ex.Message}");
            }
            finally
            {
                await uow.RollbackAsync();
            }
            if (stockChanged) await dishNotifier.NotifyDishCatalogChangedAsync();

            return await ReloadAndNotifyOrderUpdatedAsync(bill.HoaDonID, bill.BanID, "RemoveItem");
        }

        private static Error DishUnavailable(DishDATA dish)
        {
            var status = string.IsNullOrWhiteSpace(dish.TrangThai) ? "Không phục vụ" : dish.TrangThai.Trim();
            return Error.Conflict("Dish.Unavailable", $"Món '{dish.TenMon}' ({dish.MaMon}) hiện ở trạng thái '{status}', không thể gọi thêm.");
        }

        public Task<ErrorOr<Success>> CreatePromotionAsync(CreatePromotionRequest request, int nhanVienId)
            => SavePromotionAsync(null, request, nhanVienId);

        public Task<ErrorOr<Success>> UpdatePromotionAsync(int id, CreatePromotionRequest request, int nhanVienId)
            => SavePromotionAsync(id, request, nhanVienId);

        public Task<bool> DeletePromotionAsync(int id, int nhanVienId) =>
            ChangePromotionAsync(nhanVienId, "Xóa mã", () => billRepo.TryDeletePromotionAsync(id));

        public Task<bool> SetPromotionPausedAsync(int id, bool paused, int nhanVienId) =>
            ChangePromotionAsync(nhanVienId, paused ? "Tạm ngưng mã" : "Kích hoạt lại mã",
                () => billRepo.SetPromotionPausedAsync(id, paused));

        private async Task<bool> ChangePromotionAsync(int nhanVienId, string action, Func<Task<string?>> change)
        {
            await uow.BeginTransactionAsync();
            try
            {
                var code = await change();
                if (code == null) return false;
                await activityLog.WriteAsync(nhanVienId, "Khuyến mãi", $"{action} {code}");
                await uow.CommitAsync();
            }
            finally
            {
                await uow.RollbackAsync();
            }

            await billNotifier.NotifyActivityLogChangedAsync();
            await billNotifier.NotifyPromotionsChangedAsync();
            return true;
        }

        private async Task<ErrorOr<Success>> SavePromotionAsync(int? promotionId, CreatePromotionRequest request, int nhanVienId)
        {
            if (request.Validate() is { } error)
                return Error.Validation("Promo.Invalid", error);

            await uow.BeginTransactionAsync();
            try
            {
                if (request.MonTangID is int id)
                {
                    var dish = (await dishRepo.GetDishesForOrderingAsync([id])).SingleOrDefault();
                    if (dish == null || !DishDATA.IsAvailableForOrdering(dish.TrangThai))
                        return Error.Conflict("Promo.DishUnavailable", "Món tặng không còn phục vụ. Vui lòng chọn món khác.");
                }
                var normalized = request with { MaKM = request.MaKM.ToUpperInvariant(), TenKM = request.TenKM.Trim() };
                if (promotionId.HasValue)
                {
                    if (!await billRepo.TryUpdatePromotionAsync(promotionId.Value, normalized))
                        return Error.Conflict("Promo.Locked", "Mã đã được sử dụng, đã bị xóa hoặc trùng mã khác.");
                }
                else if (!await billRepo.TryCreatePromotionAsync(normalized))
                    return Error.Conflict("Promo.Duplicate", "Mã khuyến mãi đã tồn tại.");
                var action = promotionId.HasValue ? "Sửa mã" : "Tạo mã";
                await activityLog.WriteAsync(nhanVienId, "Khuyến mãi", $"{action} {normalized.MaKM}", normalized.TenKM);
                await uow.CommitAsync();
            }
            finally
            {
                await uow.RollbackAsync();
            }

            await billNotifier.NotifyActivityLogChangedAsync();
            await billNotifier.NotifyPromotionsChangedAsync();
            return Result.Success;
        }

        public Task<IEnumerable<PromotionDto>> GetPromotionsAsync() => billRepo.GetPromotionsAsync();

        public async Task<ErrorOr<CheckoutResponse>> CheckoutAsync(int hoaDonId, int nhanVienId, CheckoutRequest request)
        {
            if (hoaDonId <= 0)
                return Error.Validation("Bill.InvalidId", "HoaDonID không hợp lệ!");

            if (request.PhuThu < 0 || request.GiamGia < 0 || request.VatRate is < 0 or > 1)
                return Error.Validation("Payment.InvalidAmounts", "Phụ thu và giảm giá phải không âm. Tỷ lệ VAT phải từ 0 đến 1.");

            List<BillDetailDATA> items;
            BillDATA? updatedBill;
            decimal tienThua;
            TableDATA? table;
            bool stockChanged = false;
            await uow.BeginTransactionAsync();
            try
            {
                var bill = await billRepo.GetBillByIdAsync(hoaDonId, lockForUpdate: true);
                if (bill is null)
                    return Error.NotFound("Bill.NotFound", $"Không tìm thấy hóa đơn có ID = {hoaDonId}!");

                if (!IsOpenBill(bill))
                    return Error.Conflict("Bill.AlreadyClosed", $"Hóa đơn '{bill.MaHoaDon}' đã '{bill.TrangThai}', không thể thanh toán lại!");

                items = await billDetailRepo.GetBillDetailsAsync(hoaDonId);
                if (items.Count == 0)
                    return Error.Validation("Bill.EmptyForCheckout", $"Hóa đơn '{bill.MaHoaDon}' chưa có món ăn nào để thanh toán!");

                decimal tongTienHang = items.Sum(x => x.SoLuong * x.DonGia);
                var codes = new[] { request.MaKM, request.MaKMTang }
                    .Where(c => !string.IsNullOrWhiteSpace(c)).Select(c => c!.Trim().ToUpperInvariant())
                    .OrderBy(c => c, StringComparer.Ordinal).ToArray();
                var promotions = new List<PromotionDto>(2);
                PromotionQuote? quote = null;
                if (codes.Length > 0)
                {
                    if (codes.Any(c => c.Length > 10) || bill.GiamGia != 0 ||
                        bill.KhuyenMaiID != null || bill.KhuyenMaiTangID != null)
                        return Error.Validation("Promo.Invalid", "Mã không hợp lệ hoặc hóa đơn đã có ưu đãi.");

                    // Hai máy chọn cùng cặp mã theo thứ tự khác nhau vẫn lấy khóa theo một thứ tự.
                    foreach (var code in codes)
                    {
                        var promo = (await billRepo.GetPromotionsAsync(code)).SingleOrDefault();
                        if (promo?.TrangThai == "Hết món")
                            return Error.Conflict("Promo.DishUnavailable", "Món tặng đã hết. Vui lòng chọn mã khác.");
                        if (promo == null || promo.TrangThai != "Đang áp dụng" || tongTienHang < promo.DieuKienToiThieu)
                            return Error.Conflict("Promo.Unavailable", "Mã đã hết lượt, hết hạn hoặc không đủ điều kiện. Vui lòng chọn lại.");
                        promotions.Add(promo);
                    }
                    var giftPromo = promotions.FirstOrDefault(p => p.HasGift());
                    if (giftPromo?.SoPhanTangConLai is decimal available &&
                        giftPromo.SoLuongTang > available + items.Where(i => i.MonID == giftPromo.MonTangID && i.DonGia > 0)
                            .Sum(i => (decimal)i.SoLuong))
                        return Error.Conflict("Promo.Stock", "Không đủ nguyên liệu cho món tặng thêm. Vui lòng chọn lại mã.");
                    quote = PromotionQuote.Calculate(tongTienHang, items, promotions);
                    if (quote == null)
                        return Error.Conflict("Promo.Incompatible", "Chỉ dùng một ưu đãi giảm tiền và một ưu đãi tặng món trên mỗi hóa đơn.");
                    tongTienHang -= quote.GiftCredit;
                }
                var discount = quote?.Discount ?? bill.GiamGia;
                var vat = await billRepo.GetVatSettingsAsync();
                var totals = VatQuote.Calculate(tongTienHang + request.PhuThu, discount, vat.Rate);
                decimal thueVat = totals.Tax;
                decimal tongThanhToan = totals.Total;

                if (request.VatRate is decimal previewRate && previewRate != vat.Rate)
                    return Error.Conflict("Payment.VatChanged", "Cấu hình VAT đã thay đổi. Hãy kiểm tra tổng tiền mới và xác nhận lại.");
                if (request.GiamGia != discount || (request.TongDuKien is decimal expected && expected != tongThanhToan))
                    return Error.Conflict("Payment.TotalChanged", "Hóa đơn, ưu đãi hoặc VAT đã thay đổi. Vui lòng kiểm tra lại.");
                if (tongThanhToan <= 0)
                    return Error.Validation("Payment.ZeroTotal", "Tổng thanh toán phải lớn hơn 0!");

                string method = string.IsNullOrWhiteSpace(request.PhuongThucThanhToan) ? "Tiền mặt" : request.PhuongThucThanhToan.Trim();
                bool isCash = method.Contains("Tiền mặt", StringComparison.OrdinalIgnoreCase);

                decimal tienKhachDua = isCash
                    ? request.TienKhachDua
                    : (request.TienKhachDua > 0 ? request.TienKhachDua : tongThanhToan);

                if (isCash && tienKhachDua < tongThanhToan)
                    return Error.Validation("Payment.InsufficientCash", $"Tiền khách đưa ({tienKhachDua:N0} đ) chưa đủ cho tổng hóa đơn ({tongThanhToan:N0} đ)!");

                tienThua = Math.Max(0, tienKhachDua - tongThanhToan);
                string? normalizedNote = string.IsNullOrWhiteSpace(request.GhiChu) ? null : request.GhiChu.Trim();
                string? normalizedTx = string.IsNullOrWhiteSpace(request.MaGiaoDich) ? null : request.MaGiaoDich.Trim();

                table = bill.BanID > 0 ? await tableRepo.GetTableByIdAsync(bill.BanID) : null;

                int phuongThucId = await billRepo.ResolvePaymentMethodIdAsync(method);
                int? phanCongId = await billRepo.GetLatestShiftAssignmentIdAsync(nhanVienId);

                foreach (var promo in promotions)
                {
                    if (!await billRepo.TryRedeemPromotionAsync(promo.KhuyenMaiID))
                        return Error.Conflict("Promo.Exhausted", "Mã khuyến mãi đã hết lượt.");
                }

                if (quote?.GiftPromo is { MonTangID: int giftId } gift)
                {
                    if (quote.ExtraUnits > 0) await recipes.LockOrderStockAsync([giftId]);
                    var marker = $"Quà tặng · {gift.MaKM}";
                    foreach (var item in items)
                    {
                        if (quote.FreeUnits.TryGetValue(item.ChiTietID, out var free) &&
                            !await billDetailRepo.ApplyGiftAsync(item, free, marker))
                            return Error.Conflict("Payment.ItemsChanged", "Món đã thay đổi. Vui lòng kiểm tra lại hóa đơn.");
                    }
                    if (quote.ExtraUnits > 0)
                    {
                        var giftLine = await billDetailRepo.InsertOrderItemAsync(hoaDonId, giftId, quote.ExtraUnits, 0m, marker);
                        stockChanged = await recipes.ConsumeAsync(hoaDonId, [new(giftLine, giftId, 0, quote.ExtraUnits)]);
                    }
                    items = await billDetailRepo.GetBillDetailsAsync(hoaDonId);
                }

                await billRepo.MarkBillAsPaidAsync(
                    hoaDonId,
                    tongTienHang,
                    request.PhuThu,
                    discount,
                    thueVat,
                    tongThanhToan,
                    normalizedNote,
                    quote?.DiscountPromo?.KhuyenMaiID ?? bill.KhuyenMaiID,
                    quote?.GiftPromo?.KhuyenMaiID ?? bill.KhuyenMaiTangID);

                await billRepo.InsertPaymentTransactionAsync(
                    hoaDonId,
                    phuongThucId,
                    phanCongId,
                    nhanVienId,
                    tongThanhToan,
                    tienKhachDua,
                    tienThua,
                    normalizedTx,
                    normalizedNote);

                if (table is not null)
                    await tableRepo.UpdateTableStatusAsync(table.BanID, "Chờ Dọn");

                updatedBill = await billRepo.GetBillByIdAsync(hoaDonId);
                if (updatedBill?.ThoiGianRa is not DateTime closedAt)
                    return Error.Failure("Payment.LoadFailed", "Không xác nhận được thời gian đóng hóa đơn.");

                // Giờ khách ra trên hóa đơn là lúc chốt thanh toán. Dọn bàn là thao tác riêng.
                var action = table == null ? "Thanh toán thành công" : "Thanh toán thành công · Khách ra";
                var amount = tongThanhToan.ToString("N0", System.Globalization.CultureInfo.GetCultureInfo("vi-VN"));
                var details = $"{updatedBill.MaHoaDon} · {table?.TenBan ?? updatedBill.LoaiDon} · {amount} đ · {updatedBill.PhuongThucThanhToan}";
                if (promotions.Count > 0)
                    details += $" · Áp mã {string.Join(", ", promotions.Select(p => p.MaKM))}";
                await activityLog.WriteAsync(nhanVienId, "Thanh toán", action, details, closedAt);
                await uow.CommitAsync();
            }
            catch (InsufficientStockException)
            {
                return Error.Conflict("Stock.Insufficient", "Không đủ nguyên liệu. Vui lòng kiểm tra lại số lượng món.");
            }
            catch (Exception ex)
            {
                return Error.Failure("Payment.CheckoutFailed", $"Lỗi khi xử lý thanh toán: {ex.Message}");
            }
            finally
            {
                await uow.RollbackAsync();
            }
            await billNotifier.NotifyActivityLogChangedAsync();
            if (stockChanged) await dishNotifier.NotifyDishCatalogChangedAsync();

            if (table is not null)
            {
                await billNotifier.NotifyTableStatusChangedAsync(new TableStatusNotification(
                    table.BanID,
                    table.MaBan,
                    table.TenBan,
                    "Chờ Dọn",
                    null,
                    hoaDonId));
            }

            await billNotifier.NotifyBillOrderUpdatedAsync(new BillOrderUpdatedNotification(
                updatedBill.HoaDonID,
                updatedBill.BanID,
                updatedBill.MaHoaDon,
                updatedBill.TongTienHang,
                updatedBill.TongThanhToan,
                "Checkout"));

            return new CheckoutResponse(
                true,
                "Thanh toán hóa đơn thành công!",
                updatedBill,
                items,
                tienThua,
                table?.BanID,
                table is not null ? "Chờ Dọn" : null);
        }

        private static bool IsOpenBill(BillDATA bill) =>
            string.Equals(bill.TrangThai?.Trim(), "Chưa thanh toán", StringComparison.OrdinalIgnoreCase);

        private async Task<ErrorOr<(BillDATA Bill, List<BillDetailDATA> Items)>> ReloadAndNotifyOrderUpdatedAsync(
            int hoaDonId, int banId, string action)
        {
            var updatedBill = await billRepo.GetBillByIdAsync(hoaDonId);
            if (updatedBill is null)
                return Error.Failure("Bill.LoadFailed", "Không thể tải lại thông tin hóa đơn!");

            await PreviewVatAsync([updatedBill]);
            var updatedItems = await billDetailRepo.GetBillDetailsAsync(hoaDonId);

            await billNotifier.NotifyBillOrderUpdatedAsync(new BillOrderUpdatedNotification(
                updatedBill.HoaDonID,
                banId,
                updatedBill.MaHoaDon,
                updatedBill.TongTienHang,
                updatedBill.TongThanhToan,
                action
            ));

            return (updatedBill, updatedItems);
        }

        private Task<OrderNotice> RecordQuantityAsync(BillDATA bill, int staffId, BillDetailDATA item, int quantity,
            string? note, string? reason)
        {
            string action = quantity == 0 ? "Xóa món" : quantity < item.SoLuong ? "Giảm số lượng món" : "Tăng số lượng món";
            var line = new OrderLineChange(item.MonID, item.TenMon, item.SoLuong, quantity, item.DonGia, note);
            return adjustmentLogRepo.RecordOrderAsync(bill.HoaDonID, staffId, action,
                new(bill.TenBan ?? "Mang về", bill.TongTienHang, [line]), reason);
        }

        public Task<IEnumerable<OrderHistoryDto>> GetHistoryAsync(int hoaDonId) => adjustmentLogRepo.GetHistoryAsync(hoaDonId);
        public Task<IEnumerable<OrderNotice>> GetNotificationsAsync(int staffId) => adjustmentLogRepo.GetNotificationsAsync(staffId);

        public async Task<bool> MarkReadAsync(int staffId, int id, string userId)
        {
            if (!await adjustmentLogRepo.MarkReadAsync(staffId, id)) return false;
            await billNotifier.NotifyOrderReadAsync(userId, id);
            return true;
        }

        public Task<VatSettings> GetVatSettingsAsync() => billRepo.GetVatSettingsAsync();

        public async Task<ErrorOr<VatSettings>> UpdateVatSettingsAsync(VatSettings settings, int nhanVienId)
        {
            if (settings.Version <= 0 || !VatSettings.IsValidPercent(settings.RatePercent))
                return Error.Validation("Vat.Invalid", "Thuế suất từ 0,01% đến 100%, tối đa hai chữ số thập phân.");

            VatSettings? saved;
            await uow.BeginTransactionAsync();
            try
            {
                saved = await billRepo.UpdateVatSettingsAsync(settings);
                if (saved == null)
                    return Error.Conflict("Vat.Changed", "Quản lý khác đã đổi VAT. Hãy tải lại cấu hình.");

                await activityLog.WriteAsync(nhanVienId, "Thanh toán", "Cập nhật VAT",
                    saved.Enabled ? $"Bật VAT {saved.RatePercent:0.##}%" : "Tắt VAT");
                await uow.CommitAsync();
            }
            finally
            {
                await uow.RollbackAsync();
            }

            await billNotifier.NotifyActivityLogChangedAsync();
            await billNotifier.NotifyVatChangedAsync(saved);
            return saved;
        }
    }
}
