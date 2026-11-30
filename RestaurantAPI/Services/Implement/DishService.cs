using RestaurantAPI.DAO.Interface;
using RestaurantAPI.Services.Interface;
using RestaurantShared.Models.SQLData;

namespace RestaurantAPI.Services.Implement
{
    public class DishService(IDishRepository dishRepo) : IDishService
    {
        public async Task<IEnumerable<DishDATA>> GetAllDishesAsync()
        {
            return await dishRepo.GetAllDishesAsync();
        }
    }
}
