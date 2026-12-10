using RestaurantAPI.DAO.Interface;
using RestaurantAPI.Services.Interface;
using RestaurantShared.DTOs;

namespace RestaurantAPI.Services
{
    public class StaffService(IStaffRepository StaffRepo) : IStaffService
    {
        public Task<IEnumerable<StaffListItem>> GetListStaff() => StaffRepo.GetListNVAsync();
    }
}
