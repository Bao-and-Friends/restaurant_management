using RestaurantShared.DTOs;

namespace RestaurantAPI.DAO.Interface;

public record OrderedPortions(int ChiTietID, int MonID, int Previous, int Added);

public interface IRecipeRepository
{
    Task<List<RecipeIngredient>> GetRecipesAsync();
    Task<bool> LockDishAsync(int monId);
    Task<List<RecipeLine>> ReadLinesAsync(int monId);
    Task ReplaceAsync(int monId, List<RecipeLine> lines);
    Task LockOrderStockAsync(IReadOnlyList<int> monIds);
    Task<bool> ConsumeAsync(int billId, IReadOnlyList<OrderedPortions> portions);
    Task<bool> ReturnAsync(int billId, int detailId, int quantityLeft);
}

public sealed class InsufficientStockException : Exception;
