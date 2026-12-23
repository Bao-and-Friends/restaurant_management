using System.Collections.ObjectModel;
using System.Windows;
using RestaurantModern.Models;
using RestaurantModern.Services;
using RestaurantModern.ViewModels.Common;
using RestaurantShared.DTOs;

namespace RestaurantModern.ViewModels;

public class ChatViewModel : ViewModelBase
{
    private readonly IApiService _api;
    private readonly Dictionary<string, ChatPresenceNotification> _presence = new(StringComparer.OrdinalIgnoreCase);
    private int _loadVersion;
    private string? _contactsError;
    private ChatContactModel? _selectedContact;
    private readonly Dictionary<int, string> _drafts = [];
    private bool _isLoading;
    private bool _isLoadingHistory;

    public ObservableCollection<ChatContactModel> Contacts { get; } = [];
    public ObservableCollection<ChatMessageModel> Messages { get; } = [];

    public bool IsLoading
    {
        get => _isLoading;
        private set
        {
            if (!SetBusy(ref _isLoading, value)) return;
            OnPropertyChanged(nameof(OnlineSummary));
            OnPropertyChanged(nameof(CanSelectContact));
        }
    }

    public bool IsLoadingHistory
    {
        get => _isLoadingHistory;
        private set
        {
            if (SetBusy(ref _isLoadingHistory, value)) OnPropertyChanged(nameof(CanSelectContact));
        }
    }

    public bool CanSelectContact => !IsLoading && !IsLoadingHistory;
    public string OnlineSummary => IsLoading ? "Đang tải danh sách…"
        : _contactsError ?? (!_api.IsRealtimeConnected ? "Đang kết nối lại…"
        : Contacts.Count == 0 ? "Chưa có nhân viên khác."
        : $"{Contacts.Count(c => c.IsOnline == true)}/{Contacts.Count} trực tuyến");

    public ChatContactModel? SelectedContact
    {
        get => _selectedContact;
        set
        {
            if (!SetProperty(ref _selectedContact, value)) return;
            OnPropertyChanged(nameof(InputText));
            OnPropertyChanged(nameof(HasSelectedContact));
            Messages.Clear();
            if (value != null) _ = LoadMessagesForContactAsync(value);
            else IsLoadingHistory = false;
        }
    }

    public bool HasSelectedContact => SelectedContact != null;

    // Giữ riêng bản nháp theo người nhận khi đổi hội thoại hoặc đồng bộ lại danh bạ.
    public string InputText
    {
        get => SelectedContact is { } contact ? _drafts.GetValueOrDefault(contact.NhanVienID, string.Empty) : string.Empty;
        set
        {
            if (SelectedContact is not { } contact || value == InputText) return;
            if (string.IsNullOrEmpty(value)) _drafts.Remove(contact.NhanVienID);
            else _drafts[contact.NhanVienID] = value;
            OnPropertyChanged();
        }
    }

    public AsyncRelayCommand SendMessageCommand { get; }

    public ChatViewModel(IApiService api)
    {
        _api = api;

        SendMessageCommand = new AsyncRelayCommand(SendCurrentMessageAsync,
            () => CanSelectContact && SelectedContact != null && !string.IsNullOrWhiteSpace(InputText));

        _ = LoadContactsAsync();
    }

    public void OnRealtimeConnectionChanged(bool connected)
    {
        // Sau khi kết nối lại, máy chủ có thể đã khởi động lại và đánh số phiên bản từ đầu.
        _presence.Clear();
        foreach (var contact in Contacts) contact.IsOnline = null;
        OnPropertyChanged(nameof(OnlineSummary));
        if (connected) _ = LoadContactsAsync();
    }

    public void ReceivePresence(ChatPresenceNotification change)
    {
        if (!_api.IsRealtimeConnected || string.IsNullOrWhiteSpace(change.MaNV)) return;
        if (_presence.TryGetValue(change.MaNV, out var last) && last.PresenceVersion >= change.PresenceVersion)
            return;

        // Giữ cả sự kiện đến trong lúc GET danh bạ chưa hoàn tất.
        _presence[change.MaNV] = change;
        var contact = Contacts.FirstOrDefault(c => string.Equals(c.MaNV, change.MaNV, StringComparison.OrdinalIgnoreCase));
        if (contact == null)
        {
            // Tài khoản mới có thể đăng nhập sau khi danh bạ đã được tải.
            if (change.IsOnline && !IsLoading) _ = LoadContactsAsync();
            return;
        }
        contact.IsOnline = change.IsOnline;
        OnPropertyChanged(nameof(OnlineSummary));
    }

    public async Task LoadContactsAsync()
    {
        var loadVersion = ++_loadVersion;
        IsLoading = true;
        _contactsError = null;
        try
        {
            var serverContacts = await _api.GetChatContactsAsync();
            if (loadVersion != _loadVersion) return;

            var selectedId = SelectedContact?.NhanVienID;
            Contacts.Clear();
            foreach (var c in serverContacts)
            {
                bool? online = null;
                if (_api.IsRealtimeConnected)
                {
                    if (!_presence.TryGetValue(c.MaNV, out var current) || current.PresenceVersion <= c.PresenceVersion)
                    {
                        current = new ChatPresenceNotification(c.MaNV, c.IsOnline, c.PresenceVersion);
                        _presence[c.MaNV] = current;
                    }
                    online = current.IsOnline;
                }

                Contacts.Add(new ChatContactModel
                {
                    NhanVienID = c.NhanVienID,
                    MaNV = c.MaNV,
                    HoTen = c.HoTen,
                    VaiTro = c.VaiTro,
                    UnreadCount = c.UnreadCount,
                    IsOnline = online
                });
            }

            var selected = Contacts.FirstOrDefault(c => c.NhanVienID == selectedId);
            SelectedContact = selected ?? Contacts.FirstOrDefault();
        }
        catch (Exception)
        {
            if (loadVersion == _loadVersion)
                _contactsError = "Không tải được danh sách nhân viên.";
        }
        finally
        {
            if (loadVersion == _loadVersion) IsLoading = false;
        }
    }

    private async Task LoadMessagesForContactAsync(ChatContactModel contact)
    {
        IsLoadingHistory = true;
        try
        {
            var history = await _api.GetChatMessagesAsync(contact.NhanVienID);
            if (!ReferenceEquals(SelectedContact, contact)) return;

            // Tin đến qua Hub trong lúc tải lịch sử có thể đã có trong phản hồi HTTP.
            var live = Messages.ToArray();
            Messages.Clear();
            var ids = new HashSet<int>();
            foreach (var msg in history)
                if (ids.Add(msg.TinNhanID)) Messages.Add(ToMessage(msg));
            foreach (var msg in live)
                if (ids.Add(msg.TinNhanID)) Messages.Add(msg);

            contact.UnreadCount = 0;
        }
        catch (Exception ex)
        {
            if (ReferenceEquals(SelectedContact, contact))
                MessageBox.Show(GetRequestError(ex), "Chat nội bộ", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            if (ReferenceEquals(SelectedContact, contact)) IsLoadingHistory = false;
        }
    }

    private async Task SendCurrentMessageAsync()
    {
        var draft = InputText;
        var content = draft.Trim();
        var target = SelectedContact;
        if (content.Length == 0 || target == null) return;

        // Nhân viên ngoại tuyến vẫn có thể nhận tin qua lịch sử được lưu trên máy chủ.
        var res = await _api.SendChatMessageAsync(target.NhanVienID, content);
        if (!res.IsSuccess || res.ChatMessage == null)
        {
            MessageBox.Show(res.Message ?? "Không thể gửi tin nhắn.", "Chat nội bộ", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (_drafts.GetValueOrDefault(target.NhanVienID) == draft)
        {
            _drafts.Remove(target.NhanVienID);
            if (SelectedContact?.NhanVienID == target.NhanVienID) OnPropertyChanged(nameof(InputText));
        }
        if (SelectedContact?.NhanVienID != target.NhanVienID) return;
        AppendUniqueMessage(res.ChatMessage);
    }

    public void ReceiveRealtimeMessage(ChatMessageNotification notification)
    {
        int myId = _api.CurrentStaff?.NhanVienID ?? 0;
        if (notification.NguoiGuiID != myId && notification.NguoiNhanID != myId)
            return;

        if (SelectedContact != null &&
            ((notification.NguoiGuiID == myId && notification.NguoiNhanID == SelectedContact.NhanVienID)
             || (notification.NguoiGuiID == SelectedContact.NhanVienID && notification.NguoiNhanID == myId)))
        {
            AppendUniqueMessage(new ChatMessageDto(
                notification.TinNhanID,
                notification.NguoiGuiID,
                notification.TenNguoiGui,
                notification.VaiTroNguoiGui,
                notification.NguoiNhanID,
                notification.NoiDung,
                notification.ThoiGianGui,
                false));
        }
        else if (notification.NguoiNhanID == myId)
        {
            var senderContact = Contacts.FirstOrDefault(c => c.NhanVienID == notification.NguoiGuiID);
            if (senderContact != null)
            {
                senderContact.UnreadCount++;
                var idx = Contacts.IndexOf(senderContact);
                if (idx > 0) Contacts.Move(idx, 0);
            }
        }
    }

    private void AppendUniqueMessage(ChatMessageDto msg)
    {
        if (Messages.Any(m => m.TinNhanID > 0 && m.TinNhanID == msg.TinNhanID))
            return;

        Messages.Add(ToMessage(msg));
    }

    private ChatMessageModel ToMessage(ChatMessageDto msg) => new()
    {
        TinNhanID = msg.TinNhanID,
        NguoiGuiID = msg.NguoiGuiID,
        NguoiNhanID = msg.NguoiNhanID,
        SenderName = msg.TenNguoiGui,
        SenderRole = msg.VaiTroNguoiGui,
        Text = msg.NoiDung,
        TimeText = msg.ThoiGianGui.ToString("HH:mm"),
        IsMe = msg.NguoiGuiID == _api.CurrentStaff?.NhanVienID
    };
}
