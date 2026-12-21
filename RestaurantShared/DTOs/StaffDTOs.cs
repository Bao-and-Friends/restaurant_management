using System.ComponentModel.DataAnnotations;
using RestaurantShared.Models.SQLData;

namespace RestaurantShared.DTOs;

// So sánh bản lúc mở thẻ với dữ liệu hiện tại để tránh ghi đè thay đổi của người khác.
public record UpdateStaffRequest(StaffEditData Original, StaffEditData Changes);

public record StaffEditData(
    string HoTen, DateOnly? NgaySinh, string? GioiTinh, string? SoDienThoai,
    string? Email, string? DiaChi, string VaiTro, string TrangThai)
{
    public static StaffEditData FromStaff(StaffDATA staff) => new StaffEditData(
        staff.HoTen, staff.NgaySinh == DateTimeOffset.MinValue ? null : DateOnly.FromDateTime(staff.NgaySinh.Date),
        staff.GioiTinh, staff.SoDienThoai, staff.Email, staff.DiaChi, staff.VaiTro, staff.TrangThai ?? "").Normalize();

    public StaffEditData Normalize()
    {
        static string? Optional(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
        return this with
        {
            HoTen = Optional(HoTen) ?? "",
            GioiTinh = Optional(GioiTinh),
            SoDienThoai = Optional(SoDienThoai),
            Email = Optional(Email),
            DiaChi = Optional(DiaChi),
            VaiTro = Optional(VaiTro) ?? "",
            TrangThai = Optional(TrangThai) ?? ""
        };
    }

    public string? ValidationError()
    {
        if (string.IsNullOrWhiteSpace(HoTen) || HoTen.Length > 100)
            return "Vui lòng nhập họ và tên nhân viên, tối đa 100 ký tự.";
        if (NgaySinh == DateOnly.MinValue || NgaySinh > DateOnly.FromDateTime(DateTime.Today))
            return "Ngày sinh không hợp lệ hoặc nằm trong tương lai.";
        if (GioiTinh is not (null or "Nam" or "Nữ" or "Khác"))
            return "Giới tính không hợp lệ.";
        if (SoDienThoai != null && (SoDienThoai.Length is < 9 or > 15 || !SoDienThoai.All(char.IsAsciiDigit)))
            return "Số điện thoại phải gồm 9 đến 15 chữ số.";
        if (Email != null && (Email.Length > 255 || Email.Any(char.IsWhiteSpace) || !new EmailAddressAttribute().IsValid(Email)))
            return "Email liên hệ không hợp lệ.";
        if (DiaChi?.Length > 200)
            return "Địa chỉ không được vượt quá 200 ký tự.";
        if (VaiTro is not ("Quản lý" or "Thu ngân" or "Phục vụ"))
            return "Vui lòng chọn vai trò hợp lệ.";
        if (TrangThai is not ("Đang làm" or "Đã nghỉ"))
            return "Vui lòng chọn trạng thái làm việc hợp lệ.";
        return null;
    }
}
