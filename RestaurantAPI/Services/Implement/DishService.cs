using ErrorOr;
using RestaurantAPI.DAO.Interface;
using RestaurantAPI.Services.Interface;
using RestaurantAPI.Services.Interface.IHubs;
using RestaurantShared.DTOs;
using RestaurantShared.Models.SQLData;

namespace RestaurantAPI.Services.Implement
{
    public class DishService(IDishRepository dishRepo, IDishNotifier dishNotifier) : IDishService
    {
        public async Task<IEnumerable<DishDATA>> GetAllDishesAsync()
        {
            return await dishRepo.GetAllDishesAsync();
        }

        public async Task<IEnumerable<DishCategoryDATA>> GetCategoriesAsync()
        {
            return await dishRepo.GetCategoriesAsync();
        }

        public async Task<ErrorOr<DishDATA>> InsertDishAsync(AddDishRequest request)
        {
            var result = await InsertDishesAsync([request]);
            if (result.IsError)
                return result.Errors;

            return result.Value[0];
        }

        public async Task<ErrorOr<List<DishDATA>>> InsertDishesAsync(IReadOnlyList<AddDishRequest> requests)
        {
            if (requests is null || requests.Count == 0)
                return Error.Validation("Dish.EmptyList", "Danh sách món ăn cần thêm không được rỗng!");

            var seenTenMons = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var seenMaMons = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var danhMucIds = new HashSet<int>();

            for (int i = 0; i < requests.Count; i++)
            {
                var item = requests[i];
                int stt = i + 1;

                if (string.IsNullOrWhiteSpace(item.TenMon))
                    return Error.Validation("Dish.EmptyName", $"Món thứ {stt}: Vui lòng điền tên món!");

                if (item.DonGia <= 0)
                    return Error.Validation("Dish.InvalidPrice", $"Món '{item.TenMon.Trim()}': Đơn giá phải lớn hơn 0!");

                if (item.DanhMucID <= 0)
                    return Error.Validation("Dish.InvalidCategory", $"Món '{item.TenMon.Trim()}': Vui lòng chọn danh mục hợp lệ!");

                if (!string.IsNullOrWhiteSpace(item.TrangThai) && !IsDishStatus(item.TrangThai.Trim()))
                    return Error.Validation("Dish.InvalidStatus", "Trạng thái món phải là 'Đang bán', 'Hết món' hoặc 'Ngừng bán'!");

                danhMucIds.Add(item.DanhMucID);

                var ten = item.TenMon.Trim();
                if (!seenTenMons.Add(ten))
                    return Error.Conflict("Dish.DuplicateInRequest", $"Tên món '{ten}' bị lặp lại trong danh sách gửi lên!");

                if (!string.IsNullOrWhiteSpace(item.MaMon))
                {
                    var ma = item.MaMon.Trim();
                    if (!seenMaMons.Add(ma))
                        return Error.Conflict("Dish.DuplicateCodeInRequest", $"Mã món '{ma}' bị lặp lại trong danh sách gửi lên!");
                }
            }

            var (existingTenMons, existingMaMons, existingCategoryIds) = await dishRepo.GetDishConflictsAndCategoriesAsync(
                seenTenMons.ToList(),
                seenMaMons.ToList(),
                danhMucIds.ToList());

            var missingCategories = danhMucIds.Except(existingCategoryIds).ToList();
            if (missingCategories.Count > 0)
                return Error.NotFound("Dish.CategoryNotFound", $"Danh mục không tồn tại (ID: {string.Join(", ", missingCategories)})");

            if (existingTenMons.Count > 0)
                return Error.Conflict("Dish.DuplicateName", $"Tên món đã tồn tại: {string.Join(", ", existingTenMons)}");

            if (existingMaMons.Count > 0)
                return Error.Conflict("Dish.DuplicateCode", $"Mã món đã tồn tại: {string.Join(", ", existingMaMons)}");

            var createdDishes = await dishRepo.AddDishesAsync(requests);
            if (createdDishes.Count != requests.Count)
                return Error.Failure("Dish.CreateFail", "Lỗi khi thêm món ăn vào cơ sở dữ liệu!");

            await dishNotifier.NotifyDishCatalogChangedAsync();
            return createdDishes;
        }

        public async Task<ErrorOr<DishDATA>> UpdateDishAsync(int monId, UpdateDishRequest request)
        {
            if (monId <= 0)
                return Error.Validation("Dish.InvalidId", "MonID không hợp lệ!");

            if (string.IsNullOrWhiteSpace(request.TenMon))
                return Error.Validation("Dish.EmptyName", "Vui lòng điền tên món!");

            if (request.DonGia <= 0)
                return Error.Validation("Dish.InvalidPrice", "Đơn giá phải lớn hơn 0!");

            if (request.DanhMucID <= 0)
                return Error.Validation("Dish.InvalidCategory", "Vui lòng chọn danh mục hợp lệ!");

            var existing = await dishRepo.GetDishByIdAsync(monId);
            if (existing is null)
                return Error.NotFound("Dish.NotFound", $"Không tìm thấy món có ID = {monId}!");

            if (!await dishRepo.CategoryExistsAsync(request.DanhMucID))
                return Error.NotFound("Dish.CategoryNotFound", $"Danh mục không tồn tại (ID: {request.DanhMucID})");

            if (await dishRepo.IsDishNameUsedByOtherAsync(monId, request.TenMon.Trim()))
                return Error.Conflict("Dish.DuplicateName", $"Tên món '{request.TenMon.Trim()}' đã tồn tại!");

            string? status = string.IsNullOrWhiteSpace(request.TrangThai) ? existing.TrangThai : request.TrangThai.Trim();
            if (!IsDishStatus(status))
            {
                return Error.Validation("Dish.InvalidStatus", "Trạng thái món phải là 'Đang bán', 'Hết món' hoặc 'Ngừng bán'!");
            }

            var updated = await dishRepo.UpdateDishAsync(monId, request with { TrangThai = status });
            if (updated is null)
                return Error.Failure("Dish.UpdateFail", "Không thể cập nhật thông tin món ăn!");

            await dishNotifier.NotifyDishCatalogChangedAsync();
            return updated;
        }

        private static bool IsDishStatus(string? status) =>
            string.Equals(status, "Đang bán", StringComparison.OrdinalIgnoreCase)
            || string.Equals(status, "Hết món", StringComparison.OrdinalIgnoreCase)
            || string.Equals(status, "Ngừng bán", StringComparison.OrdinalIgnoreCase);
    }
}
