using Dapper;
using RestaurantAPI.DAO.Interface;
using RestaurantShared.DTOs;

namespace RestaurantAPI.DAO.Implement;

public sealed class ActivityLogRepository(DbSession session) : IActivityLogRepository
{
    public async Task WriteAsync(int nhanVienId, string chucNang, string hanhDong, string? moTa = null, DateTime? thoiGian = null)
    {
        // Dùng cùng giao dịch với thao tác nghiệp vụ, kể cả khi cấp mã hoặc thanh toán.
        await session.Connect.ExecuteAsync("""
            INSERT dbo.NHATKY_HOATDONG (TaiKhoanID, ChucNang, HanhDong, MoTa, ThoiGian, KetQua)
            VALUES ((SELECT TaiKhoanID FROM dbo.TAIKHOAN WHERE NhanVienID = @nhanVienId),
                    @chucNang, @hanhDong, @moTa, COALESCE(@thoiGian, GETDATE()), N'Thành công')
            """, new { nhanVienId, chucNang, hanhDong, moTa, thoiGian }, session.Transaction);
    }

    // HOADON và nhật ký cùng dùng giờ máy SQL (GETDATE). Trả giờ Việt Nam cho mọi máy trạm.
    public Task<IEnumerable<ActivityLogDto>> GetRecentAsync() =>
        session.Connect.QueryAsync<ActivityLogDto>("""
            SELECT TOP (200)
                DATEADD(MINUTE, 420 - DATEPART(TZOFFSET, SYSDATETIMEOFFSET()), nk.ThoiGian) AS ThoiGian,
                CONCAT(nv.HoTen, N' (', nv.VaiTro, N')') AS NguoiThucHien,
                COALESCE(nk.ChucNang, N'Hệ thống') AS ChucNang,
                CONCAT_WS(N' · ', nk.HanhDong, NULLIF(nk.MoTa, N'')) AS HanhDong, nk.KetQua
            FROM dbo.NHATKY_HOATDONG nk
            JOIN dbo.TAIKHOAN tk ON tk.TaiKhoanID = nk.TaiKhoanID
            JOIN dbo.NHANVIEN nv ON nv.NhanVienID = tk.NhanVienID
            ORDER BY nk.NhatKyID DESC
            """, transaction: session.Transaction);
}
