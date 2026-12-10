using RestaurantShared.DTOs;

namespace RestaurantAPI.DAO.Interface
{
    public interface IStockRepository
    {
        Task<List<IngredientDto>> GetAllIngredientsAsync();
        Task<IngredientDto?> GetIngredientByIdAsync(int nguyenLieuId);
        Task<(bool DuplicateCode, bool DuplicateName)> CheckConflictsAsync(string maNl, string tenNl);
        Task<IngredientDto?> InsertIngredientAsync(AddIngredientRequest request, string trangThai);
        Task<IngredientDto?> ImportStockAsync(int nhanVienId, StockReceiptRequest request);
    }
}
