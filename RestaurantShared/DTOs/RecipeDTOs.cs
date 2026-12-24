namespace RestaurantShared.DTOs;

public record RecipeLine(int NguyenLieuID, decimal SoLuongCan);

public record UpdateRecipeRequest(List<RecipeLine> Original, List<RecipeLine> Items);

public record RecipeIngredient(int MonID, int NguyenLieuID, decimal SoLuongCan,
    decimal SoLuongTon, string? TenNL, string? DonViTinh)
{
    public static bool ValidQuantity(decimal amount, string unit)
    {
        if (amount <= 0 || amount >= 10_000_000_000m || decimal.Round(amount, 2) != amount) return false;
        return unit.Trim().ToLowerInvariant() is not ("lon" or "chai" or "gói" or "cái" or "quả" or "viên" or "hộp")
            || amount == decimal.Truncate(amount);
    }

    public decimal Capacity(decimal used = 0) => decimal.Floor(Math.Max(0, SoLuongTon - used) / SoLuongCan);
}
