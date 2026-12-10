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
        Task<ErrorOr<Success>> ChangeOwnPasswordAsync(string username, string currentPassword, string newPassword);
        Task<ErrorOr<StaffDATA>> GetProfileAsync(string maNV);
        Task<ErrorOr<StaffDATA>> UpdateProfileAsync(string maNV, UpdateProfileRequest request);
    }
}
