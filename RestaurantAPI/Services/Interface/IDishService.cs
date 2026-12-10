using ErrorOr;
using RestaurantShared.DTOs;
using RestaurantShared.Models.SQLData;

namespace RestaurantAPI.Services.Interface
{
    public interface IDishService
    {
        Task<IEnumerable<DishDATA>> GetAllDishesAsync();
        Task<IEnumerable<DishCategoryDATA>> GetCategoriesAsync();
        Task<ErrorOr<DishDATA>> InsertDishAsync(AddDishRequest request);
        Task<ErrorOr<List<DishDATA>>> InsertDishesAsync(IReadOnlyList<AddDishRequest> requests);
        Task<ErrorOr<DishDATA>> UpdateDishAsync(int monId, UpdateDishRequest request);
    }
}
