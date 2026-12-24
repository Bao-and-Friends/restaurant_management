namespace RestaurantShared.DTOs;

public record IngredientDto(
    int NguyenLieuID,
    string MaNL,
    string TenNL,
    string DonViTinh,
    decimal SoLuongTon,
    decimal DinhMucToiThieu,
    string TrangThai
)
{
    public IngredientDto() : this(0, "", "", "", 0, 0, "") { }
    public decimal ThayDoi { get; init; }
}

public record StockReceiptRequest(
    int NguyenLieuID,
    decimal SoLuongNhap,
    decimal DonGiaNhap,
    string? GhiChu = null
);

public record AddIngredientRequest(
    string MaNL,
    string TenNL,
    string DonViTinh,
    decimal SoLuongTon,
    decimal DinhMucToiThieu
);

public record StockActionResponse(
    bool IsSuccess,
    string? Message,
    IngredientDto? Ingredient = null
);
