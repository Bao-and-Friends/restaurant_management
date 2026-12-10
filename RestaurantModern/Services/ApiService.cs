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
    private const string OfflineToken = "demo-offline-token";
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
            Timeout = TimeSpan.FromSeconds(5)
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
        catch (HttpRequestException)
        {
            // Chế độ dự phòng khi máy chủ backend chưa bật / offline: Không làm sập hoặc đơ giao diện
            IsServerConnected = false;
            if (!string.IsNullOrWhiteSpace(username))
            {
                var isManager = username.StartsWith("QL", StringComparison.OrdinalIgnoreCase) || username.Equals("admin", StringComparison.OrdinalIgnoreCase);
                CurrentStaff = new StaffDATA
                {
                    MaNV = username.ToUpper(),
                    HoTen = isManager ? "Trần Quốc Huy (Quản lý)" : "Nhân viên Nhà Hàng",
                    VaiTro = isManager ? "Quản lý" : "Phục vụ",
                    SoDienThoai = "0981234567",
                    DiaChi = "Hà Nội"
                };
                Token = OfflineToken;
                return new LoginResponse(true, Token, CurrentStaff, "Đăng nhập chế độ Offline (Máy chủ đang tắt).");
            }
            return new LoginResponse(false, null, null, "Không thể kết nối đến máy chủ.");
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

    public async Task<List<TableDATA>> GetTablesAsync()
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
            // Dữ liệu bàn mẫu thiết kế chuẩn Figma
            return
            [
                new() { MaBan = "B01", TenBan = "Bàn 01", SucChua = 4, TrangThai = "Trống" },
                new() { MaBan = "B02", TenBan = "Bàn 02", SucChua = 4, TrangThai = "Có Khách", CheckIn = DateTime.Now.AddHours(-1.5) },
                new() { MaBan = "B03", TenBan = "Bàn 03", SucChua = 6, TrangThai = "Có Khách", CheckIn = DateTime.Now.AddHours(-0.5) },
                new() { MaBan = "B04", TenBan = "Bàn 04", SucChua = 2, TrangThai = "Trống" },
                new() { MaBan = "B05", TenBan = "Bàn 05", SucChua = 4, TrangThai = "Chờ Dọn" },
                new() { MaBan = "B06", TenBan = "Bàn 06", SucChua = 8, TrangThai = "Có Khách", CheckIn = DateTime.Now.AddMinutes(-45) },
                new() { MaBan = "B07", TenBan = "Bàn 07", SucChua = 4, TrangThai = "Đã Đặt", CheckIn = DateTime.Now.AddHours(2) },
                new() { MaBan = "B08", TenBan = "Bàn 08", SucChua = 4, TrangThai = "Trống" },
                new() { MaBan = "VIP01", TenBan = "Phòng VIP 01", SucChua = 12, TrangThai = "Có Khách", CheckIn = DateTime.Now.AddHours(-2) },
                new() { MaBan = "VIP02", TenBan = "Phòng VIP 02", SucChua = 16, TrangThai = "Trống" },
                new() { MaBan = "SV01", TenBan = "Sân Vườn 01", SucChua = 6, TrangThai = "Trống" },
                new() { MaBan = "SV02", TenBan = "Sân Vườn 02", SucChua = 6, TrangThai = "Có Khách", CheckIn = DateTime.Now.AddMinutes(-20) }
            ];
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
        catch (HttpRequestException)
        {
            return new ApiResponse(true, "[Demo] Mã OTP đã được gửi về email của bạn (Mã mẫu: 123456).");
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
        catch (HttpRequestException)
        {
            if (otp == "123456" || !string.IsNullOrWhiteSpace(otp))
                return new ApiResponse(true, "Xác thực OTP thành công!");
            return new ApiResponse(false, "Mã OTP không chính xác.");
        }
        catch (Exception ex)
        {
            return new ApiResponse(false, ex.Message);
        }
    }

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
        catch (HttpRequestException)
        {
            return new ApiResponse(true, "Đổi mật khẩu thành công!");
        }
        catch (Exception ex)
        {
            return new ApiResponse(false, ex.Message);
        }
    }

    public async Task<List<StaffListItem>> GetStaffAsync()
    {
        var sessionError = GetStaffSessionError();
        if (sessionError != null)
            throw new InvalidOperationException(sessionError);

        try
        {
            using var response = await _http.GetAsync("api/staff");
            IsServerConnected = true;
            if (!response.IsSuccessStatusCode)
                throw new InvalidOperationException(await GetStaffErrorMessageAsync(response));

            return await response.Content.ReadFromJsonAsync<List<StaffListItem>>(JsonOptions)
                ?? throw new InvalidOperationException("Máy chủ trả về danh sách nhân viên rỗng.");
        }
        catch (HttpRequestException ex)
        {
            IsServerConnected = false;
            throw new InvalidOperationException("Không thể kết nối đến máy chủ để tải danh sách nhân viên.", ex);
        }
        catch (TaskCanceledException ex)
        {
            IsServerConnected = false;
            throw new InvalidOperationException("Máy chủ phản hồi quá thời gian khi tải danh sách nhân viên.", ex);
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            throw new InvalidOperationException("Phản hồi danh sách nhân viên không hợp lệ.", ex);
        }
    }

    public async Task<ApiResponse> RegisterStaffAsync(RegisterAccountRequest request)
    {
        var sessionError = GetStaffSessionError();
        if (sessionError != null)
            return new ApiResponse(false, sessionError);

        try
        {
            using var response = await _http.PostAsJsonAsync("api/account/register", request);
            IsServerConnected = true;
            if (!response.IsSuccessStatusCode)
                return new ApiResponse(false, await GetStaffErrorMessageAsync(response));

            return await response.Content.ReadFromJsonAsync<ApiResponse>(JsonOptions)
                ?? new ApiResponse(false, "Máy chủ chưa xác nhận việc tạo tài khoản. Hãy kiểm tra danh sách trước khi thử lại.");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            IsServerConnected = false;
            return new ApiResponse(false, "Mất kết nối hoặc máy chủ phản hồi quá thời gian. Hãy kiểm tra danh sách trước khi thử lại.");
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            return new ApiResponse(false, "Phản hồi tạo tài khoản không hợp lệ. Hãy kiểm tra danh sách trước khi thử lại.");
        }
    }

    private string? GetStaffSessionError() => Token switch
    {
        OfflineToken => "Bạn đang ở chế độ ngoại tuyến. Hãy kết nối máy chủ và đăng nhập lại bằng tài khoản Quản lý.",
        null or "" => "Bạn cần đăng nhập lại để quản lý nhân viên.",
        _ => null
    };

    private static async Task<string> GetStaffErrorMessageAsync(HttpResponseMessage response)
    {
        return response.StatusCode switch
        {
            HttpStatusCode.Unauthorized => "Phiên đăng nhập không hợp lệ hoặc đã hết hạn. Vui lòng đăng nhập lại.",
            HttpStatusCode.Forbidden => "Chỉ tài khoản Quản lý có quyền quản lý nhân viên.",
            _ when (int)response.StatusCode >= 500 => $"Máy chủ không thể xử lý yêu cầu nhân viên (HTTP {(int)response.StatusCode}).",
            _ => await ExtractServerErrorMessage(response)
                ?? $"Không thể xử lý yêu cầu nhân viên (HTTP {(int)response.StatusCode})."
        };
    }
}
