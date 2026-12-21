using RestaurantShared.Models.SQLData;
using ErrorOr;
using RestaurantShared.DTOs;

namespace RestaurantAPI.Services.Interface
{
    public interface IStaffService
    {
        Task<IEnumerable<StaffDATA>> GetAllStaffAsync();
        Task<ErrorOr<Success>> UpdateStaffAsync(string managerCode, int id, UpdateStaffRequest request);
    }
}
