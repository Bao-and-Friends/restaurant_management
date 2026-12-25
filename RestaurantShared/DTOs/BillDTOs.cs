using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using RestaurantShared.Models.SQLData;

namespace RestaurantShared.DTOs
{
    // Yêu cầu mở bàn (tạo hóa đơn trống)
    public record OpenTableRequest(string? GhiChu = null);

    // Yêu cầu hủy mở bàn (khi chưa có món nào)
    public record CancelOpenTableRequest(string? LyDo = null);

    // Một món trong yêu cầu gọi món
    public record OrderItemRequest(int MonID, int SoLuong, string? GhiChu = null);

    // Yêu cầu gọi thêm danh sách món cho bàn
    public record AddOrderItemsRequest(List<OrderItemRequest> Items);

    // Yêu cầu sửa số lượng / ghi chú món đã gọi
    public record UpdateOrderItemRequest(int SoLuong, string? GhiChu = null, string? LyDo = null);

    // Số lượng lúc bắt đầu chỉnh giúp phát hiện thay đổi từ máy khác trong lúc gom thao tác.
    public record OrderQuantityChange(int ChiTietID, int SoLuongCu, [property: JsonRequired] int SoLuong);

    // Kết quả trả về hóa đơn kèm danh sách chi tiết món
    public record BillWithDetailsResponse(
        bool IsSuccess,
        string? Message,
        BillDATA? Bill = null,
        List<BillDetailDATA>? Items = null
    );

    // Thông báo SignalR khi trạng thái bàn thay đổi
    public record TableStatusNotification(
        int BanID,
        string MaBan,
        string TenBan,
        string TrangThai,
        DateTime? CheckIn,
        int? HoaDonID
    );

    // Thông báo SignalR khi chi tiết gọi món của hóa đơn thay đổi
    public record BillOrderUpdatedNotification(
        int HoaDonID,
        int BanID,
        string MaHoaDon,
        decimal TongTienHang,
        decimal TongThanhToan,
        string Action
    );
}
