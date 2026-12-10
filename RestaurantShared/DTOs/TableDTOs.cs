using RestaurantShared.Models.SQLData;

namespace RestaurantShared.DTOs
{
    public record AddTableRequest(string TenBan, int SucChua, string? MaBan = null);

    public record UpdateTableRequest(string TenBan, int SucChua, string? MaBan = null);

    public record InsertTablesResponse(bool IsSuccess, string? Message, List<TableDATA>? Tables = null);

    public record TableActionResponse(bool IsSuccess, string? Message, TableDATA? Table = null);
}
