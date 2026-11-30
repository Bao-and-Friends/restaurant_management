using RestaurantShared.Models.SQLData;

namespace RestaurantAPI.DAO.Interface
{
    public interface IDishRepository
    {
        Task<IEnumerable<DishDATA>> GetAllDishesAsync();
    }
}
