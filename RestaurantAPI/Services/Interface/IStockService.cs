using ErrorOr;
using RestaurantShared.DTOs;

namespace RestaurantAPI.Services.Interface
{
    public interface IStockService
    {
        Task<List<IngredientDto>> GetAllIngredientsAsync();
        Task<ErrorOr<IngredientDto>> AddIngredientAsync(AddIngredientRequest request);
        Task<ErrorOr<IngredientDto>> ImportStockAsync(int nhanVienId, StockReceiptRequest request);
    }
}
