namespace RestaurantShared.DTOs;

public record ChatContactDto(
    int NhanVienID,
    string MaNV,
    string HoTen,
    string VaiTro,
    int UnreadCount
)
{
    // Không thêm vào constructor mà Dapper dùng để đọc danh bạ từ SQL.
    public bool IsOnline { get; init; }
    public long PresenceVersion { get; init; }
}

public record ChatPresenceNotification(string MaNV, bool IsOnline, long PresenceVersion);

public record ChatMessageDto(
    int TinNhanID,
    int NguoiGuiID,
    string TenNguoiGui,
    string VaiTroNguoiGui,
    int NguoiNhanID,
    string NoiDung,
    DateTime ThoiGianGui,
    bool DaDoc
);

public record SendChatMessageRequest(int NguoiNhanID, string NoiDung);

public record SendChatMessageResponse(bool IsSuccess, string? Message, ChatMessageDto? ChatMessage = null);

public record ChatMessageNotification(
    int TinNhanID,
    int NguoiGuiID,
    string TenNguoiGui,
    string VaiTroNguoiGui,
    int NguoiNhanID,
    string NoiDung,
    DateTime ThoiGianGui
);
