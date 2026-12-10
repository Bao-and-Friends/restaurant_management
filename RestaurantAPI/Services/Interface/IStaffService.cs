using RestaurantShared.DTOs;

namespace RestaurantAPI.Services.Interface
{
    public interface IStaffService
    {
        Task<IEnumerable<StaffListItem>> GetListStaff();
    }
}
