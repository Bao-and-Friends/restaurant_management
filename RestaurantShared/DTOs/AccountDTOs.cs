using System;
using System.Collections.Generic;
using RestaurantShared.Models.SQLData;

namespace RestaurantShared.DTOs
{
    // Yêu cầu tạo tài khoản nhân viên mới
    public record RegisterAccountRequest(
        string Username,
        string Password,
        string HoTen,
        string VaiTro,
        string GioiTinh,
        DateTimeOffset? NgaySinh,
        string? SoDienThoai,
        string? Email,
        string? DiaChi
    );

    public record RegisterStaffResponse(bool IsSuccess, string? Message, List<StaffDATA>? Staffs = null);

    public record UpdateProfileRequest(
        string HoTen,
        string? SoDienThoai,
        string? DiaChi,
        string? Email,
        string? GioiTinh = null
    );

    public record UpdateOwnPasswordRequest(string CurrentPassword, string NewPassword);

    public record ProfileResponse(bool IsSuccess, string? Message, StaffDATA? Staff = null);

    // Thông tin tài khoản gửi qua SignalR khi tạo tài khoản thành công
    public record NewAccountNotification(
        string MaNV,
        string Username,
        string HoTen,
        string VaiTro,
        string? SoDienThoai,
        string? Email
    );
}
