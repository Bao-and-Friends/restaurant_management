using ErrorOr;
using RestaurantAPI.DAO.Interface;
using RestaurantAPI.Services.Hubs;
using RestaurantAPI.Services.Interface;
using RestaurantAPI.Services.Interface.IHubs;
using RestaurantShared.DTOs;

namespace RestaurantAPI.Services.Implement
{
    public class ChatService(IChatRepository chatRepo, IChatNotifier chatNotifier, ChatPresenceTracker presence) : IChatService
    {
        public async Task<List<ChatContactDto>> GetContactsAsync(int currentStaffId)
        {
            var contacts = await chatRepo.GetChatContactsAsync(currentStaffId);
            presence.ApplyTo(contacts);
            return contacts;
        }

        public async Task<ErrorOr<List<ChatMessageDto>>> GetConversationAsync(int currentStaffId, int peerStaffId)
        {
            if (peerStaffId <= 0)
                return Error.Validation("Chat.InvalidRecipient", "Người nhận không hợp lệ!");

            if (!await chatRepo.StaffExistsAsync(peerStaffId))
                return Error.NotFound("Chat.RecipientNotFound", "Không tìm thấy nhân viên cần trò chuyện!");

            await chatRepo.MarkAsReadAsync(currentStaffId, peerStaffId);
            return await chatRepo.GetConversationAsync(currentStaffId, peerStaffId);
        }

        public async Task<ErrorOr<ChatMessageDto>> SendMessageAsync(int senderId, SendChatMessageRequest request)
        {
            if (request.NguoiNhanID <= 0)
                return Error.Validation("Chat.InvalidRecipient", "Vui lòng chọn người nhận tin nhắn!");

            if (request.NguoiNhanID == senderId)
                return Error.Validation("Chat.SelfMessage", "Không thể gửi tin nhắn cho chính mình!");

            if (string.IsNullOrWhiteSpace(request.NoiDung))
                return Error.Validation("Chat.EmptyContent", "Nội dung tin nhắn không được để trống!");

            if (!await chatRepo.StaffExistsAsync(request.NguoiNhanID))
                return Error.NotFound("Chat.RecipientNotFound", "Người nhận không tồn tại trong hệ thống!");

            var inserted = await chatRepo.InsertMessageAsync(senderId, request.NguoiNhanID, request.NoiDung.Trim());
            if (inserted is null)
                return Error.Failure("Chat.SendFailed", "Không thể lưu tin nhắn vào cơ sở dữ liệu!");

            await chatNotifier.NotifyChatMessageAsync(new ChatMessageNotification(
                inserted.TinNhanID,
                inserted.NguoiGuiID,
                inserted.TenNguoiGui,
                inserted.VaiTroNguoiGui,
                inserted.NguoiNhanID,
                inserted.NoiDung,
                inserted.ThoiGianGui));

            return inserted;
        }
    }
}
