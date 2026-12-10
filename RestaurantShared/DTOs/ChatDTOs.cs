namespace RestaurantShared.DTOs;

public record ChatContactDto(
    int NhanVienID,
    string MaNV,
    string HoTen,
    string VaiTro,
    int UnreadCount
);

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
