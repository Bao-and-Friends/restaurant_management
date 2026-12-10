using ErrorOr;
using RestaurantShared.DTOs;

namespace RestaurantAPI.Services.Interface
{
    public interface IChatService
    {
        Task<List<ChatContactDto>> GetContactsAsync(int currentStaffId);
        Task<ErrorOr<List<ChatMessageDto>>> GetConversationAsync(int currentStaffId, int peerStaffId);
        Task<ErrorOr<ChatMessageDto>> SendMessageAsync(int senderId, SendChatMessageRequest request);
    }
}
