using ErrorOr;
using RestaurantShared.DTOs;
using RestaurantShared.Models.SQLData;

namespace RestaurantAPI.Services.Interface
{
    public interface IAccountService
    {
        Task<ErrorOr<StaffDATA>> RegisterStaffAccountAsync(RegisterAccountRequest request);
        Task<ErrorOr<List<StaffDATA>>> RegisterStaffAccountsAsync(IReadOnlyList<RegisterAccountRequest> requests);
        Task<ErrorOr<Success>> ChangePasswordAsync(string username, string newPassword);
    }
}
