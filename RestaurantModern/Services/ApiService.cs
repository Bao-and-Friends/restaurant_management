using System.Collections.Concurrent;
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
    private const string UnconfirmedWrite = "Chưa xác định được kết quả trên máy chủ. Hãy kiểm tra dữ liệu trước khi thao tác lại.";
    private readonly HttpClient _http;
    private readonly SignalRService _signalR;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public StaffDATA? CurrentStaff { get; private set; }
    public string? Token { get; private set; }
    public string? RefreshToken { get; private set; }
    public bool IsLoggedIn => CurrentStaff != null;
    public bool IsServerConnected { get; private set; }
    public bool IsRealtimeConnected => _signalR.IsConnected;
    public DateTimeOffset? TokenExpiresAt { get; private set; }
    public bool IsSessionExpired => !string.IsNullOrWhiteSpace(Token)
                                    && Token != OfflineToken
                                    && TokenExpiresAt.HasValue
                                    && DateTimeOffset.UtcNow >= TokenExpiresAt.Value;
    private bool IsTokenExpiringSoon => !string.IsNullOrWhiteSpace(Token)
                                        && Token != OfflineToken
                                        && TokenExpiresAt.HasValue
                                        && DateTimeOffset.UtcNow >= TokenExpiresAt.Value.AddMinutes(-1);

    private readonly SemaphoreSlim _refreshLock = new(1, 1);
    private Task? _pendingLogoutTask;

    public event Action<TableStatusNotification>? TableStatusChanged
    {
        add => _signalR.TableStatusChanged += value;
        remove => _signalR.TableStatusChanged -= value;
    }

    public event Action<OrderNotice>? NewOrder
    {
        add => _signalR.NewOrder += value;
        remove => _signalR.NewOrder -= value;
    }

    public event Action<int>? OrderRead
    {
        add => _signalR.OrderRead += value;
        remove => _signalR.OrderRead -= value;
    }

    public event Action<VatSettings>? VatChanged
    {
        add => _signalR.VatChanged += value;
        remove => _signalR.VatChanged -= value;
    }

    public event Action? ActivityLogChanged
    {
        add => _signalR.ActivityLogChanged += value;
        remove => _signalR.ActivityLogChanged -= value;
    }

    public event Action? PromotionsChanged
    {
        add => _signalR.PromotionsChanged += value;
        remove => _signalR.PromotionsChanged -= value;
    }

    public event Action<BillOrderUpdatedNotification>? BillOrderUpdated
    {
        add => _signalR.BillOrderUpdated += value;
        remove => _signalR.BillOrderUpdated -= value;
    }

    public event Action? DishCatalogChanged
    {
        add => _signalR.DishCatalogChanged += value;
        remove => _signalR.DishCatalogChanged -= value;
    }

    public event Action<NewAccountNotification>? NewAccountCreated
    {
        add => _signalR.NewAccountCreated += value;
        remove => _signalR.NewAccountCreated -= value;
    }

    public event Action? StaffUpdated
    {
        add => _signalR.StaffUpdated += value;
        remove => _signalR.StaffUpdated -= value;
    }

    public event Action<ChatMessageNotification>? ChatMessageReceived
    {
        add => _signalR.ChatMessageReceived += value;
        remove => _signalR.ChatMessageReceived -= value;
    }

    public event Action<ChatPresenceNotification>? ChatPresenceChanged
    {
        add => _signalR.ChatPresenceChanged += value;
        remove => _signalR.ChatPresenceChanged -= value;
    }

    public event Action<bool>? RealtimeConnectionChanged
    {
        add => _signalR.ConnectionStateChanged += value;
        remove => _signalR.ConnectionStateChanged -= value;
    }

    public event Action? CurrentStaffUpdated;
    public event Action<string>? SessionExpired;

    private bool _sessionExpiredNotified;

    private sealed class SessionGuardHandler(ApiService owner, HttpMessageHandler innerHandler)
        : DelegatingHandler(innerHandler)
    {
        private readonly ConcurrentDictionary<string, byte> _pendingWrites = new(StringComparer.OrdinalIgnoreCase);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri?.AbsolutePath ?? string.Empty;
            if (request.Method == HttpMethod.Get || request.Method == HttpMethod.Head)
                return await SendWithSessionCheckAsync(request, path, cancellationToken);

            var key = $"{request.Method} {path}";
            if (!_pendingWrites.TryAdd(key, 0))
            {
                return new HttpResponseMessage(HttpStatusCode.Conflict)
                {
                    Content = JsonContent.Create(new ApiResponse(false, "Thao tác này đang được máy chủ xử lý."))
                };
            }

            try
            {
                var response = await SendWithSessionCheckAsync(request, path, cancellationToken);
                try
                {
                    // Giữ chặn đến khi đã nhận xong nội dung phản hồi, kể cả khi đổi màn hình.
                    await response.Content.ReadAsByteArrayAsync(cancellationToken);
                    return response;
                }
                catch
                {
                    response.Dispose();
                    throw;
                }
            }
            finally
            {
                _pendingWrites.TryRemove(key, out _);
            }
        }

        private async Task<HttpResponseMessage> SendWithSessionCheckAsync(
            HttpRequestMessage request, string path, CancellationToken cancellationToken)
        {
            bool isAuthEndpoint = path.Contains("/api/auth/", StringComparison.OrdinalIgnoreCase);

            if (!isAuthEndpoint && owner.IsLoggedIn && owner.Token != OfflineToken)
            {
                if (owner.IsTokenExpiringSoon)
                {
                    bool refreshed = await owner.TryRefreshTokenAsync(null, cancellationToken);
                    if (!refreshed && owner.IsSessionExpired)
                        owner.NotifySessionExpiredOnce("Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.");
                }

                if (!string.IsNullOrWhiteSpace(owner.Token))
                    request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", owner.Token);
            }

            string? sentToken = request.Headers.Authorization?.Parameter;
            var response = await base.SendAsync(request, cancellationToken);

            if (!isAuthEndpoint && response.StatusCode == HttpStatusCode.Unauthorized && owner.IsLoggedIn && owner.Token != OfflineToken)
            {
                if (await owner.TryRefreshTokenAsync(sentToken, cancellationToken))
                {
                    response.Dispose();
                    using var retryRequest = await CloneHttpRequestMessageAsync(request, owner.Token!);
                    return await base.SendAsync(retryRequest, cancellationToken);
                }

                owner.NotifySessionExpiredOnce("Phiên đăng nhập không hợp lệ hoặc đã hết hạn. Vui lòng đăng nhập lại.");
            }

            return response;
        }

        private static async Task<HttpRequestMessage> CloneHttpRequestMessageAsync(HttpRequestMessage original, string newAccessToken)
        {
            var clone = new HttpRequestMessage(original.Method, original.RequestUri)
            {
                Version = original.Version,
                VersionPolicy = original.VersionPolicy
            };

            foreach (var header in original.Headers)
                clone.Headers.TryAddWithoutValidation(header.Key, header.Value);

            clone.Headers.Authorization = new AuthenticationHeaderValue("Bearer", newAccessToken);

            if (original.Content != null)
            {
                var bytes = await original.Content.ReadAsByteArrayAsync();
                clone.Content = new ByteArrayContent(bytes);
                foreach (var header in original.Content.Headers)
                    clone.Content.Headers.TryAddWithoutValidation(header.Key, header.Value);
            }

            return clone;
        }
    }

    public ApiService()
    {
        var handler = new HttpClientHandler
        {
            // Bỏ qua kiểm tra SSL cert nội bộ của localhost để tránh trễ khi gọi API cục bộ
            ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
        };
        _http = new HttpClient(new SessionGuardHandler(this, handler))
        {
            BaseAddress = new Uri("https://localhost:7216/"),
            Timeout = TimeSpan.FromSeconds(20)
        };
        _signalR = new SignalRService("https://localhost:7216/hubs/restaurant");
        _signalR.StaffAccessChanged += () => NotifySessionExpiredOnce(
            "Vai trò hoặc trạng thái làm việc của bạn đã thay đổi. Vui lòng đăng nhập lại.");
    }

    private void NotifySessionExpiredOnce(string message)
    {
        if (_sessionExpiredNotified) return;
        _sessionExpiredNotified = true;
        SessionExpired?.Invoke(message);
    }

    private static DateTimeOffset? ParseJwtExpiry(string token)
    {
        try
        {
            var parts = token.Split('.');
            if (parts.Length < 2) return null;
            var payload = parts[1].Replace('-', '+').Replace('_', '/');
            payload = (payload.Length % 4) switch
            {
                2 => payload + "==",
                3 => payload + "=",
                _ => payload
            };
            var jsonBytes = Convert.FromBase64String(payload);
            using var doc = JsonDocument.Parse(jsonBytes);
            if (doc.RootElement.TryGetProperty("exp", out var expProp) && expProp.TryGetInt64(out var unixSeconds))
                return DateTimeOffset.FromUnixTimeSeconds(unixSeconds);
        }
        catch { }
        return null;
    }

    public Task StartRealtimeAsync() => _signalR.StartAsync(async () =>
    {
        if (Token == OfflineToken) return null;
        if (IsTokenExpiringSoon)
        {
            bool refreshed = await TryRefreshTokenAsync();
            if (!refreshed && IsSessionExpired)
            {
                NotifySessionExpiredOnce("Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.");
                return null;
            }
        }
        return Token;
    });
    public Task StopRealtimeAsync() => _signalR.StopAsync();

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
                return new LoginResponse(false, null, null, null, errMsg ?? $"Đăng nhập thất bại (Mã: {(int)res.StatusCode}).");
            }

            var result = await res.Content.ReadFromJsonAsync<LoginResponse>(JsonOptions);
            if (result != null && result.IsSuccess && !string.IsNullOrWhiteSpace(result.AccessToken))
            {
                ApplyAuthTokens(result);
                IsServerConnected = true;
                _ = StartRealtimeAsync();
                return result;
            }
            return result ?? new LoginResponse(false, null, null, null, "Phản hồi rỗng từ máy chủ.");
        }
        catch (HttpRequestException ex)
        {
            IsServerConnected = false;
            return new LoginResponse(false, null, null, null, $"Không thể kết nối đến máy chủ API: {ex.Message}");
        }
        catch (Exception ex)
        {
            return new LoginResponse(false, null, null, null, ex.Message);
        }
    }

    private void ApplyAuthTokens(LoginResponse result)
    {
        Token = result.AccessToken;
        if (!string.IsNullOrWhiteSpace(result.RefreshToken))
            RefreshToken = result.RefreshToken;
        TokenExpiresAt = ParseJwtExpiry(result.AccessToken!);
        _sessionExpiredNotified = false;
        if (result.Staff != null)
            CurrentStaff = result.Staff;
        _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Token);
    }

    private async Task<bool> TryRefreshTokenAsync(string? failedAccessToken = null, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(RefreshToken) || Token == OfflineToken)
            return false;

        await _refreshLock.WaitAsync(cancellationToken);
        try
        {
            if (string.IsNullOrWhiteSpace(RefreshToken) || Token == OfflineToken)
                return false;

            if (failedAccessToken != null && !string.IsNullOrWhiteSpace(Token) && Token != failedAccessToken && !IsTokenExpiringSoon)
                return true;

            if (failedAccessToken == null && !IsTokenExpiringSoon)
                return true;

            var res = await _http.PostAsJsonAsync("api/auth/refresh", new RefreshTokenRequest(RefreshToken), cancellationToken);
            if (!res.IsSuccessStatusCode)
                return false;

            var result = await res.Content.ReadFromJsonAsync<LoginResponse>(JsonOptions, cancellationToken);
            if (result is { IsSuccess: true } && !string.IsNullOrWhiteSpace(result.AccessToken))
            {
                ApplyAuthTokens(result);
                return true;
            }
            return false;
        }
        catch
        {
            return false;
        }
        finally
        {
            _refreshLock.Release();
        }
    }

    public void Logout()
    {
        string? accessTokenToRevoke = Token != OfflineToken ? Token : null;
        string? refreshTokenToRevoke = RefreshToken;
        Token = null;
        RefreshToken = null;
        TokenExpiresAt = null;
        _sessionExpiredNotified = false;
        CurrentStaff = null;
        _http.DefaultRequestHeaders.Authorization = null;
        _ = StopRealtimeAsync();

        if (!string.IsNullOrWhiteSpace(refreshTokenToRevoke))
            _pendingLogoutTask = RevokeOnServerAsync(refreshTokenToRevoke, accessTokenToRevoke);
    }

    public void FlushPendingLogout()
    {
        var task = _pendingLogoutTask;
        if (task == null || task.IsCompleted) return;
        try
        {
            task.Wait(TimeSpan.FromSeconds(3));
        }
        catch { }
    }

    private Task RevokeOnServerAsync(string refreshToken, string? accessToken) => Task.Run(async () =>
    {
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(3));
            using var req = new HttpRequestMessage(HttpMethod.Post, "api/auth/logout")
            {
                Content = JsonContent.Create(new RevokeTokenRequest(refreshToken))
            };
            if (!string.IsNullOrWhiteSpace(accessToken))
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

            await _http.SendAsync(req, cts.Token).ConfigureAwait(false);
        }
        catch { }
    });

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

    public Task<ApiResponse> ReserveTableAsync(int banId, ReserveTableRequest request)
        => SendTypedActionAsync(
            () => _http.PostAsJsonAsync($"api/table/{banId}/reserve", request),
            message => new ApiResponse(false, message),
            "Phiên đăng nhập đã hết hạn hoặc bạn không có quyền đặt bàn.", checkWriteOutcome: true);

    public async Task<IEnumerable<StaffDATA>> GetStaffAsync()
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

            return await response.Content.ReadFromJsonAsync<List<StaffDATA>>(JsonOptions)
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

    private async Task<IReadOnlyList<T>> GetListAsync<T>(string path)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.CacheControl = new CacheControlHeaderValue { NoCache = true };
        using var response = await _http.SendAsync(request);
        return await HandleResponse<List<T>>(response);
    }

    public Task<IReadOnlyList<DishCategoryDATA>> GetDishCategoriesAsync()
        => GetListAsync<DishCategoryDATA>("api/dish/categories");

    public async Task<DishCatalogResult> GetDishesAsync()
    {
        if (Token == OfflineToken)
            return DishCatalogResult.Failure("Đang ở chế độ ngoại tuyến. Không thể tải thực đơn từ máy chủ.");

        try
        {
            var dishes = GetListAsync<DishDATA>("api/dish");
            var categories = GetDishCategoriesAsync();
            await Task.WhenAll(dishes, categories);
            IsServerConnected = true;
            return new(true, null, await dishes, await categories);
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException)
        {
            IsServerConnected = false;
            return DishCatalogResult.Failure("Không thể kết nối máy chủ để tải thực đơn. Vui lòng thử lại.");
        }
        catch (InvalidOperationException ex)
        {
            return DishCatalogResult.Failure($"Không thể tải thực đơn. {ex.Message}");
        }
        catch (JsonException)
        {
            return DishCatalogResult.Failure("Dữ liệu thực đơn trả về không hợp lệ. Vui lòng tải lại.");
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

    public async Task<ApiResponse> ChangeOwnPasswordAsync(string currentPassword, string newPassword)
    {
        try
        {
            var res = await _http.PostAsJsonAsync("api/account/change-own-password", new UpdateOwnPasswordRequest(currentPassword, newPassword));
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

    public async Task<ProfileResponse> GetProfileAsync()
    {
        try
        {
            var res = await _http.GetAsync("api/account/profile");
            if (!res.IsSuccessStatusCode)
            {
                var errMsg = await ExtractServerErrorMessage(res);
                return new ProfileResponse(false, errMsg ?? $"Không thể tải hồ sơ (Mã: {(int)res.StatusCode}).", CurrentStaff);
            }

            var result = await res.Content.ReadFromJsonAsync<ProfileResponse>(JsonOptions);
            IsServerConnected = true;
            if (result?.IsSuccess == true && result.Staff != null)
            {
                CurrentStaff = result.Staff;
                CurrentStaffUpdated?.Invoke();
                return result;
            }
            return result ?? new ProfileResponse(false, "Phản hồi hồ sơ rỗng.", CurrentStaff);
        }
        catch (HttpRequestException ex)
        {
            IsServerConnected = false;
            return new ProfileResponse(false, $"Không thể kết nối đến máy chủ: {ex.Message}", CurrentStaff);
        }
        catch (Exception ex)
        {
            return new ProfileResponse(false, ex.Message, CurrentStaff);
        }
    }

    public async Task<ProfileResponse> UpdateProfileAsync(UpdateProfileRequest request)
    {
        try
        {
            var res = await _http.PutAsJsonAsync("api/account/profile", request);
            if (!res.IsSuccessStatusCode)
            {
                var errMsg = await ExtractServerErrorMessage(res);
                return new ProfileResponse(false, errMsg ?? $"Cập nhật hồ sơ thất bại (Mã: {(int)res.StatusCode}).");
            }

            var result = await res.Content.ReadFromJsonAsync<ProfileResponse>(JsonOptions);
            IsServerConnected = true;
            if (result?.IsSuccess == true && result.Staff != null)
            {
                CurrentStaff = result.Staff;
                CurrentStaffUpdated?.Invoke();
                return result;
            }
            return result ?? new ProfileResponse(false, "Máy chủ không trả về thông tin hồ sơ mới.");
        }
        catch (HttpRequestException ex)
        {
            IsServerConnected = false;
            return new ProfileResponse(false, $"Không thể kết nối đến máy chủ: {ex.Message}");
        }
        catch (Exception ex)
        {
            return new ProfileResponse(false, ex.Message);
        }
    }

    public async Task<ApiResponse> UpdateStaffAsync(int nhanVienId, UpdateStaffRequest request)
    {
        if (GetStaffSessionError() is string error)
            return new ApiResponse(false, error);

        var result = await SendTypedActionAsync(
            () => _http.PutAsJsonAsync($"api/staff/{nhanVienId}", request),
            message => new ApiResponse(false, message),
            "Phiên đăng nhập không hợp lệ hoặc bạn không có quyền sửa nhân viên.",
            checkWriteOutcome: true);
        if (result.IsSuccess && CurrentStaff?.NhanVienID == nhanVienId)
            await GetProfileAsync();
        return result;
    }

    public async Task<ApiResponse> RegisterStaffAsync(RegisterAccountRequest request)
    {
        var sessionError = GetStaffSessionError();
        if (sessionError != null)
            return new ApiResponse(false, sessionError);

        try
        {
            using var response = await _http.PostAsJsonAsync("api/staff/register", request);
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

    public Task<InsertTablesResponse> InsertTableAsync(AddTableRequest request)
        => PostTablesAsync("api/table/Insert-table", request);

    public Task<InsertTablesResponse> InsertTablesAsync(List<AddTableRequest> requests)
        => PostTablesAsync("api/table/Insert-tables", requests);

    public Task<InsertDishesResponse> InsertDishAsync(AddDishRequest request)
        => PostDishesAsync("api/dish/Insert-dish", request);

    public Task<InsertDishesResponse> InsertDishesAsync(List<AddDishRequest> requests)
        => PostDishesAsync("api/dish/Insert-dishes", requests);

    private Task<InsertDishesResponse> PostDishesAsync<TBody>(string endpoint, TBody body)
        => SendTypedActionAsync(
            () => _http.PostAsJsonAsync(endpoint, body),
            message => new InsertDishesResponse(false, message),
            "Phiên đăng nhập không hợp lệ hoặc chỉ Quản lý mới được thêm món.",
            checkWriteOutcome: true);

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

    public Task<BillWithDetailsResponse> OpenTableAsync(int banId, string? ghiChu = null)
        => SendBillRequestAsync(() => _http.PostAsJsonAsync($"api/table/{banId}/open", new OpenTableRequest(ghiChu)));

    public Task<ApiResponse> CancelOpenTableAsync(int banId, string? lyDo = null)
        => SendApiRequestAsync(() => _http.PostAsJsonAsync($"api/table/{banId}/cancel", new CancelOpenTableRequest(lyDo)));

    public Task<ApiResponse> FinishCleaningTableAsync(int banId)
        => SendApiRequestAsync(() => _http.PostAsync($"api/table/{banId}/finish-cleaning", null));

    public Task<BillWithDetailsResponse> GetActiveBillByTableAsync(int banId)
        => SendBillRequestAsync(() => _http.GetAsync($"api/bill/by-table/{banId}"));

    public async Task<TakeawayBoard> GetTakeawaysAsync()
    {
        using var response = await _http.GetAsync("api/bill/takeaways");
        return await HandleResponse<TakeawayBoard>(response);
    }

    public Task<BillWithDetailsResponse> CreateTakeawayAsync(CreateTakeawayRequest request)
        => SendBillRequestAsync(() => _http.PostAsJsonAsync("api/bill/takeaways", request), isWrite: true);

    public Task<BillWithDetailsResponse> ChangeTakeawayAsync(int hoaDonId, string action)
        => SendBillRequestAsync(() => _http.PutAsync($"api/bill/takeaways/{hoaDonId}/{action}", null), isWrite: true);

    public Task<BillWithDetailsResponse> GetBillDetailsAsync(int hoaDonId)
        => SendBillRequestAsync(() => _http.GetAsync($"api/bill/{hoaDonId}"));

    public Task<BillWithDetailsResponse> AddOrderItemsAsync(int hoaDonId, List<OrderItemRequest> items)
        => SendBillRequestAsync(() => _http.PostAsJsonAsync($"api/bill/{hoaDonId}/items", new AddOrderItemsRequest(items)), isWrite: true);

    public Task<BillWithDetailsResponse> UpdateOrderQuantitiesAsync(int hoaDonId, IReadOnlyList<OrderQuantityChange> changes)
        => SendBillRequestAsync(() => _http.PutAsJsonAsync($"api/bill/{hoaDonId}/items/quantities", changes), isWrite: true);

    public Task<BillWithDetailsResponse> UpdateOrderItemAsync(int chiTietId, UpdateOrderItemRequest request)
        => SendBillRequestAsync(() => _http.PutAsJsonAsync($"api/bill/items/{chiTietId}", request), isWrite: true);

    public Task<BillWithDetailsResponse> RemoveOrderItemAsync(int chiTietId, string? lyDo = null)
    {
        var query = string.IsNullOrWhiteSpace(lyDo) ? "" : $"?lyDo={Uri.EscapeDataString(lyDo.Trim())}";
        return SendBillRequestAsync(() => _http.DeleteAsync($"api/bill/items/{chiTietId}{query}"), isWrite: true);
    }

    public Task<IReadOnlyList<ActivityLogDto>> GetActivityLogsAsync()
        => GetListAsync<ActivityLogDto>("api/activitylogs");

    public Task<IReadOnlyList<OrderHistoryDto>> GetOrderHistoryAsync(int billId)
        => GetListAsync<OrderHistoryDto>($"api/bill/{billId}/history");

    public Task<IReadOnlyList<OrderNotice>> GetNotificationsAsync()
        => GetListAsync<OrderNotice>("api/bill/notifications");

    public Task<ApiResponse> MarkOrderReadAsync(int id)
        => SendTypedActionAsync(() => _http.PutAsync($"api/bill/notifications/{id}/read", null),
            message => new ApiResponse(false, message), "Chỉ thu ngân được cập nhật thông báo.");

    public Task<ApiResponse> UpdatePromotionAsync(int id, CreatePromotionRequest request)
        => SavePromotionAsync(() => _http.PutAsJsonAsync($"api/payment/promotions/{id}", request));

    public Task<ApiResponse> DeletePromotionAsync(int id)
        => SavePromotionAsync(() => _http.DeleteAsync($"api/payment/promotions/{id}"));

    public Task<ApiResponse> SetPromotionPausedAsync(int id, bool paused)
        => SavePromotionAsync(() => _http.PutAsJsonAsync($"api/payment/promotions/{id}/status", paused));

    private Task<ApiResponse> SavePromotionAsync(Func<Task<HttpResponseMessage>> call)
        => SendTypedActionAsync(call, message => new ApiResponse(false, message),
            "Chỉ quản lý được cập nhật khuyến mãi.", checkWriteOutcome: true);

    public async Task<VatSettings> GetVatSettingsAsync()
    {
        using var response = await _http.GetAsync("api/payment/vat");
        return await HandleResponse<VatSettings>(response);
    }

    public Task<VatSettingsResponse> UpdateVatSettingsAsync(VatSettings settings)
        => SendTypedActionAsync(() => _http.PutAsJsonAsync("api/payment/vat", settings),
            message => new VatSettingsResponse(false, message), "Chỉ quản lý được cấu hình VAT.", checkWriteOutcome: true);

    public Task<ApiResponse> CreatePromotionAsync(CreatePromotionRequest request)
        => SendTypedActionAsync(
            () => _http.PostAsJsonAsync("api/payment/promotions", request),
            message => new ApiResponse(false, message),
            "Chỉ quản lý được tạo khuyến mãi.", checkWriteOutcome: true);

    public Task<IReadOnlyList<PromotionDto>> GetPromotionsAsync()
        => GetListAsync<PromotionDto>("api/payment/promotions");

    public async Task<CheckoutResponse> CheckoutAsync(CheckoutRequest request)
    {
        if (Token == OfflineToken)
            return new CheckoutResponse(false, "Đang ở chế độ ngoại tuyến, không thể xác nhận thanh toán lên máy chủ.");

        try
        {
            using var res = await _http.PostAsJsonAsync($"api/bill/{request.HoaDonID}/checkout", request);
            IsServerConnected = true;
            if ((int)res.StatusCode >= 500)
                return new CheckoutResponse(false, UnconfirmedWrite);
            if (res.IsSuccessStatusCode)
            {
                return await res.Content.ReadFromJsonAsync<CheckoutResponse>(JsonOptions)
                    ?? new CheckoutResponse(false, UnconfirmedWrite);
            }

            if (res.StatusCode == HttpStatusCode.Unauthorized)
                return new CheckoutResponse(false, "Phiên đăng nhập không hợp lệ hoặc đã hết hạn.");

            var errMsg = await ExtractServerErrorMessage(res);
            return new CheckoutResponse(false, errMsg ?? $"Lỗi từ máy chủ (Mã: {(int)res.StatusCode})");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            IsServerConnected = false;
            return new CheckoutResponse(false, UnconfirmedWrite);
        }
        catch (Exception)
        {
            return new CheckoutResponse(false, UnconfirmedWrite);
        }
    }

    public async Task<RevenueReportResponse> GetRevenueReportAsync(DateTime? fromDate = null, DateTime? toDate = null)
    {
        var end = (toDate ?? DateTime.Today).Date;
        var start = (fromDate ?? end.AddDays(-6)).Date;

        if (Token == OfflineToken)
            return new RevenueReportResponse(false, "Đang ở chế độ ngoại tuyến.", start, end, 0, 0, 0, 0, [], [], 0);

        try
        {
            var url = $"api/report/revenue?fromDate={start:yyyy-MM-dd}&toDate={end:yyyy-MM-dd}";
            using var res = await _http.GetAsync(url);
            IsServerConnected = true;
            if (res.IsSuccessStatusCode)
            {
                return await res.Content.ReadFromJsonAsync<RevenueReportResponse>(JsonOptions)
                    ?? new RevenueReportResponse(false, "Phản hồi rỗng.", start, end, 0, 0, 0, 0, [], [], 0);
            }

            var errMsg = await ExtractServerErrorMessage(res);
            return new RevenueReportResponse(false, errMsg ?? $"Lỗi tải báo cáo (Mã: {(int)res.StatusCode}).", start, end, 0, 0, 0, 0, [], [], 0);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            IsServerConnected = false;
            return new RevenueReportResponse(false, "Không thể kết nối đến máy chủ API.", start, end, 0, 0, 0, 0, [], [], 0);
        }
        catch (Exception ex)
        {
            return new RevenueReportResponse(false, ex.Message, start, end, 0, 0, 0, 0, [], [], 0);
        }
    }

    public Task<TableActionResponse> UpdateTableAsync(int banId, UpdateTableRequest request)
        => SendTypedActionAsync(
            () => _http.PutAsJsonAsync($"api/table/{banId}", request),
            msg => new TableActionResponse(false, msg),
            "Phiên đăng nhập không hợp lệ hoặc chỉ Quản lý mới được cập nhật bàn.");

    public Task<ApiResponse> DeleteTableAsync(int banId)
        => SendApiRequestAsync(() => _http.DeleteAsync($"api/table/{banId}"));

    public Task<ApiResponse> UpdateRecipeAsync(int monId, UpdateRecipeRequest request)
        => SendTypedActionAsync(
            () => _http.PutAsJsonAsync($"api/dish/{monId}/recipe", request),
            msg => new ApiResponse(false, msg), "Chỉ Quản lý mới được sửa định lượng.",
            checkWriteOutcome: true);

    public Task<DishActionResponse> UpdateDishAsync(int monId, UpdateDishRequest request)
        => SendTypedActionAsync(
            () => _http.PutAsJsonAsync($"api/dish/{monId}", request),
            msg => new DishActionResponse(false, msg),
            "Phiên đăng nhập không hợp lệ hoặc chỉ Quản lý mới được chỉnh sửa món.",
            checkWriteOutcome: true);

    public Task<List<ChatContactDto>> GetChatContactsAsync()
        => GetChatListAsync<ChatContactDto>("api/chat/contacts");

    public Task<List<ChatMessageDto>> GetChatMessagesAsync(int peerStaffId)
        => GetChatListAsync<ChatMessageDto>($"api/chat/messages/{peerStaffId}");

    private async Task<List<T>> GetChatListAsync<T>(string path)
    {
        if (Token == OfflineToken) throw new InvalidOperationException("Chat cần kết nối máy chủ.");
        try
        {
            using var res = await _http.GetAsync(path);
            IsServerConnected = true;
            return await HandleResponse<List<T>>(res);
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException)
        {
            IsServerConnected = false;
            throw;
        }
    }

    public Task<SendChatMessageResponse> SendChatMessageAsync(int peerStaffId, string content)
        => SendTypedActionAsync(
            () => _http.PostAsJsonAsync("api/chat/send", new SendChatMessageRequest(peerStaffId, content)),
            msg => new SendChatMessageResponse(false, msg),
            "Phiên đăng nhập không hợp lệ, vui lòng đăng nhập lại.",
            checkWriteOutcome: true);

    public async Task<List<IngredientDto>> GetStockAsync()
    {
        if (Token == OfflineToken) throw new InvalidOperationException("Không thể tải kho khi ngoại tuyến.");
        try
        {
            var items = await GetListAsync<IngredientDto>("api/stock");
            IsServerConnected = true;
            return items.ToList();
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException)
        {
            IsServerConnected = false;
            throw;
        }
    }

    public Task<StockActionResponse> AddIngredientAsync(AddIngredientRequest request)
        => SendTypedActionAsync(
            () => _http.PostAsJsonAsync("api/stock/ingredients", request),
            msg => new StockActionResponse(false, msg),
            "Phiên đăng nhập không hợp lệ hoặc chỉ Quản lý mới được thêm nguyên liệu.");

    public Task<StockActionResponse> ImportStockAsync(StockReceiptRequest request)
        => SendTypedActionAsync(
            () => _http.PostAsJsonAsync("api/stock/import", request),
            msg => new StockActionResponse(false, msg),
            "Phiên đăng nhập không hợp lệ hoặc chỉ Quản lý mới được nhập kho.",
            checkWriteOutcome: true);

    private async Task<TResponse> SendTypedActionAsync<TResponse>(
        Func<Task<HttpResponseMessage>> call,
        Func<string, TResponse> onError,
        string forbiddenMessage, bool checkWriteOutcome = false)
    {
        if (Token == OfflineToken)
            return onError("Đang ở chế độ ngoại tuyến, không thể cập nhật lên máy chủ.");

        try
        {
            using var res = await call();
            IsServerConnected = true;
            if (checkWriteOutcome && (int)res.StatusCode >= 500)
                return onError(UnconfirmedWrite);
            if (res.IsSuccessStatusCode)
            {
                var ok = await res.Content.ReadFromJsonAsync<TResponse>(JsonOptions);
                return ok ?? onError(checkWriteOutcome ? UnconfirmedWrite : "Máy chủ trả về phản hồi rỗng.");
            }

            if (res.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                return onError(forbiddenMessage);

            var errMsg = await ExtractServerErrorMessage(res);
            return onError(errMsg ?? $"Lỗi từ máy chủ (Mã: {(int)res.StatusCode})");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            IsServerConnected = false;
            return onError(checkWriteOutcome ? UnconfirmedWrite : "Không thể kết nối đến máy chủ API.");
        }
        catch (Exception ex)
        {
            return onError(checkWriteOutcome ? UnconfirmedWrite : ex.Message);
        }
    }

    private async Task<BillWithDetailsResponse> SendBillRequestAsync(Func<Task<HttpResponseMessage>> call, bool isWrite = false)
    {
        if (Token == OfflineToken)
            return new BillWithDetailsResponse(false, "Đang ở chế độ ngoại tuyến, không thể đồng bộ hóa đơn lên máy chủ.");

        try
        {
            using var res = await call();
            IsServerConnected = true;
            if (isWrite && (int)res.StatusCode >= 500)
                return new BillWithDetailsResponse(false, UnconfirmedWrite);
            if (res.IsSuccessStatusCode)
            {
                return await res.Content.ReadFromJsonAsync<BillWithDetailsResponse>(JsonOptions)
                    ?? new BillWithDetailsResponse(false, isWrite ? UnconfirmedWrite : "Máy chủ trả về phản hồi rỗng.");
            }

            if (res.StatusCode == HttpStatusCode.Unauthorized)
                return new BillWithDetailsResponse(false, "Phiên đăng nhập không hợp lệ hoặc đã hết hạn.");

            var errMsg = await ExtractServerErrorMessage(res);
            return new BillWithDetailsResponse(false, errMsg ?? $"Lỗi từ máy chủ (Mã: {(int)res.StatusCode})");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            IsServerConnected = false;
            return new BillWithDetailsResponse(false, isWrite ? UnconfirmedWrite : "Không thể kết nối đến máy chủ API.");
        }
        catch (Exception ex)
        {
            return new BillWithDetailsResponse(false, isWrite ? UnconfirmedWrite : ex.Message);
        }
    }

    private async Task<ApiResponse> SendApiRequestAsync(Func<Task<HttpResponseMessage>> call)
    {
        if (Token == OfflineToken)
            return new ApiResponse(false, "Đang ở chế độ ngoại tuyến, không thể thực hiện thao tác trên máy chủ.");

        try
        {
            using var res = await call();
            IsServerConnected = true;
            if (res.IsSuccessStatusCode)
            {
                return await res.Content.ReadFromJsonAsync<ApiResponse>(JsonOptions)
                    ?? new ApiResponse(true, "Thao tác thành công.");
            }

            if (res.StatusCode == HttpStatusCode.Unauthorized)
                return new ApiResponse(false, "Phiên đăng nhập không hợp lệ hoặc đã hết hạn.");

            var errMsg = await ExtractServerErrorMessage(res);
            return new ApiResponse(false, errMsg ?? $"Lỗi từ máy chủ (Mã: {(int)res.StatusCode})");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            IsServerConnected = false;
            return new ApiResponse(false, "Không thể kết nối đến máy chủ API.");
        }
        catch (Exception ex)
        {
            return new ApiResponse(false, ex.Message);
        }
    }
}
