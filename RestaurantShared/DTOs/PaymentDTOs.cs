using RestaurantShared.Models.SQLData;

namespace RestaurantShared.DTOs;

public record CheckoutRequest(
    int HoaDonID,
    string PhuongThucThanhToan = "Tiền mặt",
    decimal TienKhachDua = 0,
    decimal PhuThu = 0,
    decimal GiamGia = 0,
    // Tỷ lệ đã xem trước (0.08 = 8%). Server luôn dùng cấu hình trong transaction.
    decimal? VatRate = null,
    string? MaGiaoDich = null,
    string? GhiChu = null,
    string? MaKM = null,
    decimal? TongDuKien = null,
    string? MaKMTang = null
);

public record CheckoutResponse(
    bool IsSuccess,
    string? Message,
    BillDATA? Bill = null,
    List<BillDetailDATA>? Items = null,
    decimal ChangeAmount = 0,
    int? BanID = null,
    string? NewTableStatus = null
);
