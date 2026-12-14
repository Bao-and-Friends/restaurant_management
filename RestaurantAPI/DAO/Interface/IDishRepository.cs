using RestaurantShared.DTOs;
using RestaurantShared.Models.SQLData;

namespace RestaurantAPI.DAO.Interface
{
    public interface IDishRepository
    {
        Task<IEnumerable<DishDATA>> GetAllDishesAsync();
        Task<List<DishDATA>> GetDishesForOrderingAsync(IReadOnlyList<int> monIds);
        Task<IEnumerable<DishCategoryDATA>> GetCategoriesAsync();
        Task<(List<string> ExistingTenMons, List<string> ExistingMaMons, List<int> ExistingCategoryIds)> GetDishConflictsAndCategoriesAsync(
            IReadOnlyList<string> tenMons,
            IReadOnlyList<string> maMons,
            IReadOnlyList<int> danhMucIds);
        Task<List<DishDATA>> AddDishesAsync(IReadOnlyList<AddDishRequest> requests);
        Task<DishDATA?> GetDishByIdAsync(int monId);
        Task<bool> IsDishNameUsedByOtherAsync(int monId, string tenMon);
        Task<bool> CategoryExistsAsync(int danhMucId);
        Task<DishDATA?> UpdateDishAsync(int monId, UpdateDishRequest request);
    }
}
