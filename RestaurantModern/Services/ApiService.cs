using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using RestaurantShared.DTOs;
using RestaurantShared.Models.SQLData;

namespace RestaurantModern.Services;

public class ApiService : IApiService
{
    private readonly HttpClient _http;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public StaffDATA? CurrentStaff { get; private set; }
    public string? Token { get; private set; }
    public bool IsLoggedIn => CurrentStaff != null;
    public bool IsServerConnected { get; private set; }

    public ApiService()
    {
        var handler = new HttpClientHandler
        {
            // Tối ưu tốc độ: Bỏ qua kiểm tra SSL cert nội bộ của localhost (tránh delay kiểm tra CRL)
            ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
        };
        _http = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://localhost:7216/"),
            Timeout = TimeSpan.FromSeconds(10)
        };
    }

    private static async Task<string?> ExtractServerErrorMessage(HttpResponseMessage response)
    {
        try
        {
            var content = await response.Content.ReadAsStringAsync();
            if (string.IsNullOrWhiteSpace(content)) return null;

            using var doc = JsonDocument.Parse(content);
            var root = doc.RootElement;
            if (root.TryGetProperty("message", out var msg) && !string.IsNullOrWhiteSpace(msg.GetString()))
                return msg.GetString();
            if (root.TryGetProperty("detail", out var detail) && !string.IsNullOrWhiteSpace(detail.GetString()))
                return detail.GetString();
            if (root.TryGetProperty("title", out var title) && !string.IsNullOrWhiteSpace(title.GetString()))
                return title.GetString();
        }
        catch { }
        return null;
    }

    private static async Task<T> HandleResponse<T>(HttpResponseMessage response)
    {
        if (!response.IsSuccessStatusCode)
        {
            var serverMsg = await ExtractServerErrorMessage(response);
            if (!string.IsNullOrWhiteSpace(serverMsg))
                throw new InvalidOperationException(serverMsg);

            throw new InvalidOperationException($"Lỗi máy chủ (Mã: {(int)response.StatusCode}).");
        }
        return await response.Content.ReadFromJsonAsync<T>(JsonOptions)
               ?? throw new InvalidOperationException("Phản hồi rỗng.");
    }

    public async Task<LoginResponse> LoginAsync(string username, string password)
    {
        try
        {
            var res = await _http.PostAsJsonAsync("api/auth/login", new LoginRequest(username, password));
            if (!res.IsSuccessStatusCode)
            {
                var errMsg = await ExtractServerErrorMessage(res);
                return new LoginResponse(false, null, null, errMsg ?? $"Đăng nhập thất bại (Mã: {(int)res.StatusCode}).");
            }

            var result = await res.Content.ReadFromJsonAsync<LoginResponse>(JsonOptions);
            if (result != null && result.IsSuccess && !string.IsNullOrWhiteSpace(result.Token))
            {
                Token = result.Token;
                CurrentStaff = result.Staff;
                _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Token);
                IsServerConnected = true;
                return result;
            }
            return result ?? new LoginResponse(false, null, null, "Phản hồi rỗng từ máy chủ.");
        }
        catch (HttpRequestException ex)
        {
            IsServerConnected = false;
            return new LoginResponse(false, null, null, $"Không thể kết nối đến máy chủ API: {ex.Message}");
        }
        catch (Exception ex)
        {
            return new LoginResponse(false, null, null, ex.Message);
        }
    }

    public void Logout()
    {
        Token = null;
        CurrentStaff = null;
        _http.DefaultRequestHeaders.Authorization = null;
    }

    public async Task<IEnumerable<TableDATA>> GetTablesAsync()
    {
        try
        {
            var res = await _http.GetAsync("api/table");
            var tables = await HandleResponse<List<TableDATA>>(res);
            IsServerConnected = true;
            return tables;
        }
        catch
        {
            IsServerConnected = false;
            return [];
        }
    }

    public async Task<IEnumerable<StaffDATA>> GetStaffAsync()
    {
        try
        {
            var res = await _http.GetAsync("api/staff");
            var staff = await HandleResponse<List<StaffDATA>>(res);
            IsServerConnected = true;
            return staff;
        }
        catch
        {
            IsServerConnected = false;
            return [];
        }
    }

    public async Task<IEnumerable<BillDATA>> GetBillsAsync()
    {
        try
        {
            var res = await _http.GetAsync("api/bill");
            var bills = await HandleResponse<List<BillDATA>>(res);
            IsServerConnected = true;
            return bills;
        }
        catch
        {
            IsServerConnected = false;
            return [];
        }
    }

    public async Task<IEnumerable<DishDATA>> GetDishesAsync()
    {
        try
        {
            var res = await _http.GetAsync("api/dish");
            var dishes = await HandleResponse<List<DishDATA>>(res);
            IsServerConnected = true;
            return dishes;
        }
        catch
        {
            IsServerConnected = false;
            return [];
        }
    }

    public async Task<ApiResponse> ForgotPasswordAsync(string username)
    {
        try
        {
            var res = await _http.PostAsJsonAsync("api/auth/forgot-password", new ForgotPasswordRequest(username));
            if (!res.IsSuccessStatusCode)
            {
                var errMsg = await ExtractServerErrorMessage(res);
                return new ApiResponse(false, errMsg ?? $"Lỗi gửi mã OTP (Mã: {(int)res.StatusCode}).");
            }
            return await HandleResponse<ApiResponse>(res);
        }
        catch (HttpRequestException ex)
        {
            return new ApiResponse(false, $"Không thể kết nối đến máy chủ: {ex.Message}");
        }
        catch (Exception ex)
        {
            return new ApiResponse(false, ex.Message);
        }
    }

    public async Task<ApiResponse> VerifyOtpAsync(string username, string otp)
    {
        try
        {
            var res = await _http.PostAsJsonAsync("api/auth/verify-otp", new VerifyOtpRequest(username, otp));
            if (!res.IsSuccessStatusCode)
            {
                var errMsg = await ExtractServerErrorMessage(res);
                return new ApiResponse(false, errMsg ?? $"Mã OTP không chính xác (Mã: {(int)res.StatusCode}).");
            }
            return await HandleResponse<ApiResponse>(res);
        }
        catch (HttpRequestException ex)
        {
            return new ApiResponse(false, $"Không thể kết nối đến máy chủ: {ex.Message}");
        }
        catch (Exception ex)
        {
            return new ApiResponse(false, ex.Message);
        }
    }

    // Đặt lại mật khẩu ở luồng Quên mật khẩu (sau khi đã verify-otp, chưa đăng nhập)
    public async Task<ApiResponse> ResetPasswordAsync(string username, string newPassword)
    {
        try
        {
            var res = await _http.PostAsJsonAsync("api/auth/reset-password", new ChangePasswordRequest(username, newPassword));
            if (!res.IsSuccessStatusCode)
            {
                var errMsg = await ExtractServerErrorMessage(res);
                return new ApiResponse(false, errMsg ?? $"Đặt lại mật khẩu thất bại (Mã: {(int)res.StatusCode}).");
            }
            return await HandleResponse<ApiResponse>(res);
        }
        catch (HttpRequestException ex)
        {
            return new ApiResponse(false, $"Không thể kết nối đến máy chủ: {ex.Message}");
        }
        catch (Exception ex)
        {
            return new ApiResponse(false, ex.Message);
        }
    }

    // Đổi mật khẩu cho người dùng đã đăng nhập (yêu cầu JWT Bearer)
    public async Task<ApiResponse> ChangePasswordAsync(string username, string newPassword)
    {
        try
        {
            var res = await _http.PostAsJsonAsync("api/account/change-password", new ChangePasswordRequest(username, newPassword));
            if (!res.IsSuccessStatusCode)
            {
                var errMsg = await ExtractServerErrorMessage(res);
                return new ApiResponse(false, errMsg ?? $"Đổi mật khẩu thất bại (Mã: {(int)res.StatusCode}).");
            }
            return await HandleResponse<ApiResponse>(res);
        }
        catch (HttpRequestException ex)
        {
            return new ApiResponse(false, $"Không thể kết nối đến máy chủ: {ex.Message}");
        }
        catch (Exception ex)
        {
            return new ApiResponse(false, ex.Message);
        }
    }

    public async Task<ApiResponse> RegisterStaffAsync(RegisterAccountRequest request)
    {
        try
        {
            var res = await _http.PostAsJsonAsync("api/staff/register", request);
            if (res.IsSuccessStatusCode)
            {
                var ok = await res.Content.ReadFromJsonAsync<ApiResponse>(JsonOptions);
                return ok ?? new ApiResponse(true, "Tạo nhân viên thành công!");
            }

            // Xử lý rõ ràng khi bị phân quyền 401/403
            if (res.StatusCode == HttpStatusCode.Unauthorized || res.StatusCode == HttpStatusCode.Forbidden)
            {
                var role = CurrentStaff?.VaiTro ?? "Nhân viên";
                return new ApiResponse(false, $"Từ chối quyền (401): Bạn đang đăng nhập vai trò '{role}'. Chỉ tài khoản 'Quản lý' (ví dụ QL01) mới có quyền lưu nhân viên vào Database.");
            }

            // Lấy chi tiết lỗi từ máy chủ
            var errMsg = await ExtractServerErrorMessage(res);
            if (!string.IsNullOrWhiteSpace(errMsg))
                return new ApiResponse(false, errMsg);

            return new ApiResponse(false, $"Lỗi từ máy chủ (Mã: {(int)res.StatusCode})");
        }
        catch (HttpRequestException ex)
        {
            return new ApiResponse(false, $"Không thể kết nối đến máy chủ: {ex.Message}");
        }
        catch (Exception ex)
        {
            return new ApiResponse(false, $"Lỗi kết nối: {ex.Message}");
        }
    }

    public Task<InsertTablesResponse> InsertTableAsync(AddTableRequest request)
        => PostTablesAsync("api/table/Insert-table", request);

    public Task<InsertTablesResponse> InsertTablesAsync(List<AddTableRequest> requests)
        => PostTablesAsync("api/table/Insert-tables", requests);

    public async Task<IEnumerable<DishCategoryDATA>> GetDishCategoriesAsync()
    {
        try
        {
            var res = await _http.GetAsync("api/dish/categories");
            var categories = await HandleResponse<List<DishCategoryDATA>>(res);
            IsServerConnected = true;
            return categories;
        }
        catch
        {
            IsServerConnected = false;
            return [];
        }
    }

    public Task<InsertDishesResponse> InsertDishAsync(AddDishRequest request)
        => PostDishesAsync("api/dish/Insert-dish", request);

    public Task<InsertDishesResponse> InsertDishesAsync(List<AddDishRequest> requests)
        => PostDishesAsync("api/dish/Insert-dishes", requests);

    private async Task<InsertDishesResponse> PostDishesAsync<TBody>(string endpoint, TBody body)
    {
        try
        {
            var res = await _http.PostAsJsonAsync(endpoint, body);
            if (res.IsSuccessStatusCode)
            {
                var ok = await res.Content.ReadFromJsonAsync<InsertDishesResponse>(JsonOptions);
                return ok ?? new InsertDishesResponse(true, "Tạo món thành công!");
            }

            if (res.StatusCode == HttpStatusCode.Unauthorized || res.StatusCode == HttpStatusCode.Forbidden)
            {
                var role = CurrentStaff?.VaiTro ?? "Nhân viên";
                return new InsertDishesResponse(false, $"Từ chối quyền (401/403): Bạn đang đăng nhập vai trò '{role}'. Chỉ tài khoản 'Quản lý' mới có quyền thêm món ăn.");
            }

            var errMsg = await ExtractServerErrorMessage(res);
            if (!string.IsNullOrWhiteSpace(errMsg))
                return new InsertDishesResponse(false, errMsg);

            return new InsertDishesResponse(false, $"Lỗi từ máy chủ (Mã: {(int)res.StatusCode})");
        }
        catch (HttpRequestException ex)
        {
            return new InsertDishesResponse(false, $"Không thể kết nối đến máy chủ: {ex.Message}");
        }
        catch (Exception ex)
        {
            return new InsertDishesResponse(false, ex.Message);
        }
    }

    private async Task<InsertTablesResponse> PostTablesAsync<TBody>(string endpoint, TBody body)
    {
        try
        {
            var res = await _http.PostAsJsonAsync(endpoint, body);
            if (res.IsSuccessStatusCode)
            {
                var ok = await res.Content.ReadFromJsonAsync<InsertTablesResponse>(JsonOptions);
                return ok ?? new InsertTablesResponse(true, "Tạo bàn thành công!");
            }

            if (res.StatusCode == HttpStatusCode.Unauthorized || res.StatusCode == HttpStatusCode.Forbidden)
            {
                var role = CurrentStaff?.VaiTro ?? "Nhân viên";
                return new InsertTablesResponse(false, $"Từ chối quyền (401/403): Bạn đang đăng nhập vai trò '{role}'. Cần đăng nhập tài khoản có quyền để tạo bàn.");
            }

            var errMsg = await ExtractServerErrorMessage(res);
            if (!string.IsNullOrWhiteSpace(errMsg))
                return new InsertTablesResponse(false, errMsg);

            return new InsertTablesResponse(false, $"Lỗi từ máy chủ (Mã: {(int)res.StatusCode})");
        }
        catch (HttpRequestException ex)
        {
            return new InsertTablesResponse(false, $"Không thể kết nối đến máy chủ: {ex.Message}");
        }
        catch (Exception ex)
        {
            return new InsertTablesResponse(false, ex.Message);
        }
    }
}
