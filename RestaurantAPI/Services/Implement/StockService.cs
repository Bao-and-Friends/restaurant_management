using ErrorOr;
using RestaurantAPI.Services.Interface.IHubs;
using RestaurantAPI.DAO.Interface;
using RestaurantAPI.Services.Interface;
using RestaurantShared.DTOs;

namespace RestaurantAPI.Services.Implement
{
    public class StockService(IUnitOfWork uow, IStockRepository stockRepo, IDishNotifier dishNotifier) : IStockService
    {
        public Task<List<IngredientDto>> GetAllIngredientsAsync()
            => stockRepo.GetAllIngredientsAsync();

        public async Task<ErrorOr<IngredientDto>> AddIngredientAsync(AddIngredientRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.MaNL) || string.IsNullOrWhiteSpace(request.TenNL) || string.IsNullOrWhiteSpace(request.DonViTinh))
                return Error.Validation("Stock.MissingFields", "Mã nguyên liệu, tên và đơn vị tính không được để trống!");

            if (request.SoLuongTon < 0 || request.DinhMucToiThieu < 0)
                return Error.Validation("Stock.NegativeQuantity", "Số lượng tồn và định mức tối thiểu không được âm!");

            var (dupCode, dupName) = await stockRepo.CheckConflictsAsync(request.MaNL.Trim().ToUpperInvariant(), request.TenNL.Trim());
            if (dupCode)
                return Error.Conflict("Stock.DuplicateCode", $"Mã nguyên liệu '{request.MaNL.Trim()}' đã tồn tại!");
            if (dupName)
                return Error.Conflict("Stock.DuplicateName", $"Tên nguyên liệu '{request.TenNL.Trim()}' đã tồn tại!");

            string status = request.SoLuongTon <= 0
                ? "Hết hàng"
                : (request.SoLuongTon <= request.DinhMucToiThieu ? "Cảnh báo hết" : "Đủ tồn kho");

            var created = await stockRepo.InsertIngredientAsync(request, status);
            if (created is null)
                return Error.Failure("Stock.InsertFailed", "Không thể thêm nguyên liệu mới!");

            await dishNotifier.NotifyDishCatalogChangedAsync();
            return created;
        }

        public async Task<ErrorOr<IngredientDto>> ImportStockAsync(int nhanVienId, StockReceiptRequest request)
        {
            if (request.NguyenLieuID <= 0)
                return Error.Validation("Stock.InvalidIngredient", "Vui lòng chọn nguyên liệu cần nhập!");

            if (request.SoLuongNhap <= 0)
                return Error.Validation("Stock.InvalidImportQty", "Số lượng nhập phải lớn hơn 0!");

            if (request.DonGiaNhap < 0)
                return Error.Validation("Stock.InvalidPrice", "Đơn giá nhập không được âm!");

            if (decimal.Round(request.SoLuongNhap, 2) != request.SoLuongNhap
                || decimal.Round(request.DonGiaNhap, 2) != request.DonGiaNhap)
                return Error.Validation("Stock.ImportScale", "Số lượng và đơn giá nhập tối đa hai chữ số thập phân.");

            var existing = await stockRepo.GetIngredientByIdAsync(request.NguyenLieuID);
            if (existing is null)
                return Error.NotFound("Stock.NotFound", "Không tìm thấy nguyên liệu đã chọn!");

            await uow.BeginTransactionAsync();
            try
            {
                var updated = await stockRepo.ImportStockAsync(nhanVienId, request);
                if (updated is null)
                {
                    await uow.RollbackAsync();
                    return Error.Failure("Stock.ImportFailed", "Không thể cập nhật tồn kho!");
                }

                await uow.CommitAsync();
                await dishNotifier.NotifyDishCatalogChangedAsync();
                return updated;
            }
            catch (Exception ex)
            {
                await uow.RollbackAsync();
                return Error.Failure("Stock.ImportException", $"Lỗi nhập kho: {ex.Message}");
            }
        }
    }
}
