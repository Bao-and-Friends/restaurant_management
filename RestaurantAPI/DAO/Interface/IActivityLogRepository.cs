using RestaurantShared.DTOs;

namespace RestaurantAPI.DAO.Interface;

public interface IActivityLogRepository
{
    Task WriteAsync(int nhanVienId, string chucNang, string hanhDong, string? moTa = null, DateTime? thoiGian = null);
    Task<IEnumerable<ActivityLogDto>> GetRecentAsync();
}
