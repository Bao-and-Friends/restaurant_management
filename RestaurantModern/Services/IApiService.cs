using RestaurantShared.DTOs;
using RestaurantShared.Models.SQLData;

namespace RestaurantModern.Services;

public record DishCatalogResult(bool IsSuccess, string? Message, IReadOnlyList<DishDATA> Dishes,
    IReadOnlyList<DishCategoryDATA> Categories)
{
    public static DishCatalogResult Failure(string message) => new(false, message, [], []);
}

public interface IApiService
{
    StaffDATA? CurrentStaff { get; }
    string? Token { get; }
    string? RefreshToken { get; }
    bool IsLoggedIn { get; }
    bool IsServerConnected { get; }
    bool IsRealtimeConnected { get; }

    event Action<TableStatusNotification>? TableStatusChanged;
    event Action<OrderNotice>? NewOrder;
    event Action<int>? OrderRead;
    event Action<VatSettings>? VatChanged;
    event Action? ActivityLogChanged;
    event Action? PromotionsChanged;
    event Action<BillOrderUpdatedNotification>? BillOrderUpdated;
    event Action? DishCatalogChanged;
    event Action<NewAccountNotification>? NewAccountCreated;
    event Action? StaffUpdated;
    event Action<ChatMessageNotification>? ChatMessageReceived;
    event Action<ChatPresenceNotification>? ChatPresenceChanged;
    event Action<bool>? RealtimeConnectionChanged;
    event Action? CurrentStaffUpdated;
    event Action<string>? SessionExpired;

    DateTimeOffset? TokenExpiresAt { get; }
    bool IsSessionExpired { get; }

    Task StartRealtimeAsync();
    Task StopRealtimeAsync();

    Task<LoginResponse> LoginAsync(string username, string password);
    void Logout();
    void FlushPendingLogout();
    Task<IEnumerable<TableDATA>> GetTablesAsync();
    Task<ApiResponse> ReserveTableAsync(int banId, ReserveTableRequest request);
    Task<IEnumerable<StaffDATA>> GetStaffAsync();
    Task<IEnumerable<BillDATA>> GetBillsAsync();
    Task<DishCatalogResult> GetDishesAsync();
    Task<ApiResponse> UpdateRecipeAsync(int monId, UpdateRecipeRequest request);
    Task<ApiResponse> ForgotPasswordAsync(string username);
    Task<ApiResponse> VerifyOtpAsync(string username, string otp);
    Task<ApiResponse> ResetPasswordAsync(string username, string newPassword);
    Task<ApiResponse> ChangePasswordAsync(string username, string newPassword);
    Task<ApiResponse> ChangeOwnPasswordAsync(string currentPassword, string newPassword);
    Task<ProfileResponse> GetProfileAsync();
    Task<ProfileResponse> UpdateProfileAsync(UpdateProfileRequest request);
    Task<ApiResponse> RegisterStaffAsync(RegisterAccountRequest request);
    Task<ApiResponse> UpdateStaffAsync(int nhanVienId, UpdateStaffRequest request);
    Task<InsertTablesResponse> InsertTableAsync(AddTableRequest request);
    Task<InsertTablesResponse> InsertTablesAsync(List<AddTableRequest> requests);
    Task<TableActionResponse> UpdateTableAsync(int banId, UpdateTableRequest request);
    Task<ApiResponse> DeleteTableAsync(int banId);
    Task<IReadOnlyList<DishCategoryDATA>> GetDishCategoriesAsync();
    Task<InsertDishesResponse> InsertDishAsync(AddDishRequest request);
    Task<InsertDishesResponse> InsertDishesAsync(List<AddDishRequest> requests);
    Task<DishActionResponse> UpdateDishAsync(int monId, UpdateDishRequest request);

    Task<BillWithDetailsResponse> OpenTableAsync(int banId, string? ghiChu = null);
    Task<ApiResponse> CancelOpenTableAsync(int banId, string? lyDo = null);
    Task<ApiResponse> FinishCleaningTableAsync(int banId);
    Task<BillWithDetailsResponse> GetActiveBillByTableAsync(int banId);
    Task<BillWithDetailsResponse> GetBillDetailsAsync(int hoaDonId);
    Task<TakeawayBoard> GetTakeawaysAsync();
    Task<BillWithDetailsResponse> CreateTakeawayAsync(CreateTakeawayRequest request);
    Task<BillWithDetailsResponse> ChangeTakeawayAsync(int hoaDonId, string action);
    Task<BillWithDetailsResponse> AddOrderItemsAsync(int hoaDonId, List<OrderItemRequest> items);
    Task<BillWithDetailsResponse> UpdateOrderQuantitiesAsync(int hoaDonId, IReadOnlyList<OrderQuantityChange> changes);
    Task<BillWithDetailsResponse> UpdateOrderItemAsync(int chiTietId, UpdateOrderItemRequest request);
    Task<BillWithDetailsResponse> RemoveOrderItemAsync(int chiTietId, string? lyDo = null);
    Task<IReadOnlyList<ActivityLogDto>> GetActivityLogsAsync();
    Task<IReadOnlyList<OrderHistoryDto>> GetOrderHistoryAsync(int billId);
    Task<IReadOnlyList<OrderNotice>> GetNotificationsAsync();
    Task<ApiResponse> MarkOrderReadAsync(int id);
    Task<ApiResponse> UpdatePromotionAsync(int id, CreatePromotionRequest request);
    Task<ApiResponse> DeletePromotionAsync(int id);
    Task<ApiResponse> SetPromotionPausedAsync(int id, bool paused);
    Task<VatSettings> GetVatSettingsAsync();
    Task<VatSettingsResponse> UpdateVatSettingsAsync(VatSettings settings);
    Task<ApiResponse> CreatePromotionAsync(CreatePromotionRequest request);
    Task<IReadOnlyList<PromotionDto>> GetPromotionsAsync();
    Task<CheckoutResponse> CheckoutAsync(CheckoutRequest request);
    Task<RevenueReportResponse> GetRevenueReportAsync(DateTime? fromDate = null, DateTime? toDate = null);
    Task<List<ChatContactDto>> GetChatContactsAsync();
    Task<List<ChatMessageDto>> GetChatMessagesAsync(int peerStaffId);
    Task<SendChatMessageResponse> SendChatMessageAsync(int peerStaffId, string content);
    Task<List<IngredientDto>> GetStockAsync();
    Task<StockActionResponse> AddIngredientAsync(AddIngredientRequest request);
    Task<StockActionResponse> ImportStockAsync(StockReceiptRequest request);
}
