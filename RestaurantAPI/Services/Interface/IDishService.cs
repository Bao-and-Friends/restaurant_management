using RestaurantShared.Models.SQLData;

namespace RestaurantAPI.Services.Interface
{
    public interface IDishService
    {
        Task<IEnumerable<DishDATA>> GetAllDishesAsync();
    }
}
