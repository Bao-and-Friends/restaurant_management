using RestaurantShared.DTOs;
using RestaurantShared.Models.SQLData;

namespace RestaurantModern.Services;

public interface IApiService
{
    StaffDATA? CurrentStaff { get; }
    string? Token { get; }
    bool IsLoggedIn { get; }
    bool IsServerConnected { get; }
    bool IsRealtimeConnected { get; }

    event Action<TableStatusNotification>? TableStatusChanged;
    event Action<BillOrderUpdatedNotification>? BillOrderUpdated;
    event Action<NewAccountNotification>? NewAccountCreated;
    event Action<bool>? RealtimeConnectionChanged;

    Task StartRealtimeAsync();
    Task StopRealtimeAsync();

    Task<LoginResponse> LoginAsync(string username, string password);
    void Logout();
    Task<IEnumerable<TableDATA>> GetTablesAsync();
    Task<IEnumerable<StaffDATA>> GetStaffAsync();
    Task<IEnumerable<BillDATA>> GetBillsAsync();
    Task<IEnumerable<DishDATA>> GetDishesAsync();
    Task<ApiResponse> ForgotPasswordAsync(string username);
    Task<ApiResponse> VerifyOtpAsync(string username, string otp);
    Task<ApiResponse> ResetPasswordAsync(string username, string newPassword);
    Task<ApiResponse> ChangePasswordAsync(string username, string newPassword);
    Task<ApiResponse> RegisterStaffAsync(RegisterAccountRequest request);
    Task<InsertTablesResponse> InsertTableAsync(AddTableRequest request);
    Task<InsertTablesResponse> InsertTablesAsync(List<AddTableRequest> requests);
    Task<IEnumerable<DishCategoryDATA>> GetDishCategoriesAsync();
    Task<InsertDishesResponse> InsertDishAsync(AddDishRequest request);
    Task<InsertDishesResponse> InsertDishesAsync(List<AddDishRequest> requests);
}
