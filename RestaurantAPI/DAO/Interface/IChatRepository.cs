using RestaurantShared.DTOs;

namespace RestaurantAPI.DAO.Interface
{
    public interface IChatRepository
    {
        Task<List<ChatContactDto>> GetChatContactsAsync(int currentStaffId);
        Task<bool> StaffExistsAsync(int staffId);
        Task<List<ChatMessageDto>> GetConversationAsync(int currentStaffId, int peerStaffId);
        Task MarkAsReadAsync(int currentStaffId, int peerStaffId);
        Task<ChatMessageDto?> InsertMessageAsync(int senderId, int receiverId, string content);
    }
}
