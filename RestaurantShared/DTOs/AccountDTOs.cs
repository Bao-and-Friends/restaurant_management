using System;
using System.Linq;
using System.Text;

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
    )
    {
        public RegisterAccountRequest Normalize() => this with
        {
            Username = Username?.Trim() ?? string.Empty,
            HoTen = HoTen?.Trim() ?? string.Empty,
            VaiTro = VaiTro?.Trim() ?? string.Empty,
            GioiTinh = GioiTinh?.Trim() ?? string.Empty,
            SoDienThoai = TrimOptional(SoDienThoai),
            Email = TrimOptional(Email),
            DiaChi = TrimOptional(DiaChi)
        };

        public string? GetValidationError()
        {
            if (HoTen.Length is 0 or > 100)
                return "Họ tên nhân viên phải có từ 1 đến 100 ký tự.";

            if (Username.Length is 0 or > 50
                || Username.Any(character => !char.IsAscii(character) || char.IsWhiteSpace(character) || char.IsControl(character)))
                return "Tên đăng nhập phải có từ 1 đến 50 ký tự ASCII và không chứa khoảng trắng.";

            if (string.IsNullOrWhiteSpace(Password) || Password.Length < 6 || Encoding.UTF8.GetByteCount(Password) > 72)
                return "Mật khẩu phải có ít nhất 6 ký tự và tối đa 72 byte UTF-8.";

            if (VaiTro is not ("Quản lý" or "Thu ngân" or "Phục vụ"))
                return "Vai trò phải là Quản lý, Thu ngân hoặc Phục vụ.";

            if (GioiTinh is not ("Nam" or "Nữ"))
                return "Vui lòng chọn giới tính hợp lệ.";

            if (SoDienThoai is { } phone)
            {
                var digits = phone.StartsWith('+') ? phone[1..] : phone;
                if (digits.Length < 7 || phone.Length > 15 || !digits.All(char.IsAsciiDigit))
                    return "Số điện thoại phải có ít nhất 7 chữ số và dài tối đa 15 ký tự, kể cả dấu + đầu số.";
            }

            if (Email != null)
                return "Cơ sở dữ liệu hiện chưa hỗ trợ lưu email tài khoản.";

            if (DiaChi is { Length: > 200 })
                return "Địa chỉ chỉ được dài tối đa 200 ký tự.";

            return null;
        }

        private static string? TrimOptional(string? value) =>
            string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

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
