using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using RestaurantAPI.DAO;
using RestaurantAPI.DAO.Implement;
using RestaurantAPI.DAO.Interface;
using RestaurantAPI.Models.Configuration;
using RestaurantAPI.Services.Hubs;
using RestaurantAPI.Services.Implement;
using RestaurantAPI.Services.Interface;
using RestaurantAPI.Services.Interface.IHubs;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

namespace RestaurantAPI.Services
{
    public static class ServiceExtensions
    {
        public static IServiceCollection AddRestaurantServices(this IServiceCollection services, IConfiguration configuration)
        {
            services.Configure<EmailConfig>(configuration.GetSection("EmailConfig"));
            services.Configure<JwtConfig>(configuration.GetSection("JwtSettings"));
            // Database & Repositories
            services.AddScoped<DbSession>();
            services.AddScoped<ITableRepository, TableRepository>();
            services.AddScoped<IAccountRepository, AccountRepository>();
            services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
            services.AddScoped<IStaffRepository, StaffRepository>();
            services.AddScoped<IDishRepository, DishRepository>();
            services.AddScoped<IBillRepository, BillRepository>();
            services.AddScoped<IReportRepository, ReportRepository>();
            services.AddScoped<IChatRepository, ChatRepository>();
            services.AddScoped<IStockRepository, StockRepository>();
            services.AddScoped<IRecipeRepository, RecipeRepository>();
            services.AddScoped<IBillDetailRepository, BillDetailRepository>();
            services.AddScoped<IReservationRepository, ReservationRepository>();
            services.AddScoped<IActivityLogRepository, ActivityLogRepository>();
            services.AddScoped<IAdjustmentLogRepository, AdjustmentLogRepository>();
            services.AddScoped<IUnitOfWork, UnitOfWork>();
            // Nghiệp vụ (JWT, Mail, OTP)
            services.AddSingleton<IAccessTokenBlacklist, MemoryAccessTokenBlacklist>();
            services.AddScoped<IAuthService, AuthService>();
            services.AddScoped<MailService>();
            services.AddScoped<OTPService>();
            services.AddScoped<ITableService, TableService>();
            services.AddScoped<IAccountService, AccountService>();
            services.AddScoped<IStaffService, StaffService>();
            services.AddScoped<IDishService, DishService>();
            services.AddScoped<IBillService, BillService>();
            services.AddScoped<IReportService, ReportService>();
            services.AddScoped<IChatService, ChatService>();
            services.AddScoped<IStockService, StockService>();
            services.AddScoped<RestaurantAPI.Services.Interface.IHubs.IChatNotifier, RestaurantAPI.Services.Hubs.ChatNotifier>();

            // SignalR Notifiers
            services.AddSingleton<ChatPresenceTracker>();
            services.AddScoped<IAccountNotifier, AccountNotifier>();
            services.AddScoped<IBillNotifier, BillNotifier>();
            services.AddScoped<IDishNotifier, DishNotifier>();

            return services;
        }
        // 2. Gom toàn bộ phần cấu hình JWT Token vào đây
        public static IServiceCollection AddJwtAuthentication(this IServiceCollection services, IConfiguration configuration)
        {
            var jwtSettings = configuration.GetSection("JwtSettings");
            var secretKey = jwtSettings["SecretKey"]!;
            services.AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
            })
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    RoleClaimType = ClaimTypes.Role,
                    NameClaimType = ClaimTypes.Name,
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromSeconds(30),
                    ValidateIssuerSigningKey = true,
                    ValidIssuer = jwtSettings["Issuer"],
                    ValidAudience = jwtSettings["Audience"],
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secretKey))
                };

                // Hỗ trợ truyền JWT Token qua Query String cho SignalR (WebSocket không gửi được custom headers)
                options.Events = new JwtBearerEvents
                {
                    // Vai trò trong JWT có thể đã cũ sau khi quản lý sửa thẻ nhân viên.
                    OnTokenValidated = async context =>
                    {
                        // Không cho phép kết nối lại Hub bằng token đã hết hạn trong khoảng lệch giờ của JWT.
                        if (context.Request.Path.StartsWithSegments("/hubs")
                            && context.SecurityToken.ValidTo <= DateTime.UtcNow)
                        {
                            context.Fail("Phiên đăng nhập đã hết hạn.");
                            return;
                        }
                        var jti = context.Principal?.FindFirstValue(JwtRegisteredClaimNames.Jti);
                        var blacklist = context.HttpContext.RequestServices.GetRequiredService<IAccessTokenBlacklist>();
                        if (!string.IsNullOrWhiteSpace(jti) && blacklist.IsRevoked(jti))
                        {
                            context.Fail("Phiên đăng nhập đã đăng xuất.");
                            return;
                        }
                        var code = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
                        var role = context.Principal?.FindFirstValue(ClaimTypes.Role);
                        var staff = context.HttpContext.RequestServices.GetRequiredService<IStaffRepository>();
                        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(role)
                            || !await staff.HasCurrentAccessAsync(code, role))
                            context.Fail("Quyền truy cập đã thay đổi. Vui lòng đăng nhập lại.");
                    },
                    OnMessageReceived = context =>
                    {
                        var accessToken = context.Request.Query["access_token"];
                        var path = context.HttpContext.Request.Path;
                        if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/hubs"))
                        {
                            context.Token = accessToken;
                        }
                        return Task.CompletedTask;
                    }
                };
            });
            services.AddAuthorization();
            return services;
        }
    }
}

