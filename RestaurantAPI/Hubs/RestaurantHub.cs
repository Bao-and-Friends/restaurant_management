using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using RestaurantAPI.Services.Hubs;
using RestaurantShared.DTOs;
using System.Security.Claims;

namespace RestaurantAPI.Hubs
{
    [Authorize]
    public class RestaurantHub(ChatPresenceTracker presence, ILogger<RestaurantHub> logger) : Hub
    {
        public override async Task OnConnectedAsync()
        {
            // SignalR lấy UserIdentifier từ ClaimTypes.NameIdentifier (MaNV) của JWT đã xác thực.
            if (string.IsNullOrWhiteSpace(Context.UserIdentifier))
            {
                Context.Abort();
                return;
            }

            // Lấy tất cả Roles từ JWT Claims của user đang kết nối
            var roles = Context.User?.FindAll(ClaimTypes.Role).Select(c => c.Value);

            if (roles != null)
            {
                foreach (var role in roles)
                {
                    if (!string.IsNullOrWhiteSpace(role))
                    {
                        // Thêm client vào Group tương ứng với từng Role (ví dụ: "Quản lý", "Nhân viên", ...)
                        await Groups.AddToGroupAsync(Context.ConnectionId, role);
                    }
                }
            }

            await base.OnConnectedAsync();
            await NotifyPresenceAsync(presence.Connect(Context.UserIdentifier, Context.ConnectionId));
        }

        public override async Task OnDisconnectedAsync(Exception? exception)
        {
            if (!string.IsNullOrWhiteSpace(Context.UserIdentifier))
                await NotifyPresenceAsync(presence.Disconnect(Context.UserIdentifier, Context.ConnectionId));
            await base.OnDisconnectedAsync(exception);
        }

        private async Task NotifyPresenceAsync(ChatPresenceNotification? change)
        {
            if (change is null) return;
            try
            {
                await Clients.Others.SendAsync("ChatPresenceChanged", change);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Không gửi được thay đổi trạng thái chat của {MaNV}", change.MaNV);
            }
        }
    }
}
