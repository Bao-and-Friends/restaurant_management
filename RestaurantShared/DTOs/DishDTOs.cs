using RestaurantShared.Models.SQLData;

namespace RestaurantShared.DTOs
{
    public record AddDishRequest(
        string TenMon,
        decimal DonGia,
        int DanhMucID,
        string? DonViTinh = null,
        string? MoTa = null,
        string? TrangThai = null,
        string? MaMon = null);

    public record UpdateDishRequest(
        string TenMon,
        decimal DonGia,
        int DanhMucID,
        string? DonViTinh = null,
        string? MoTa = null,
        string? TrangThai = null);

    public record InsertDishesResponse(bool IsSuccess, string? Message, List<DishDATA>? Dishes = null);

    public record DishActionResponse(bool IsSuccess, string? Message, DishDATA? Dish = null);
}
