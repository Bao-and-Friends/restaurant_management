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
    private ChatContactModel? _selectedContact;
    private string _inputText = string.Empty;
    private bool _isLoading;
    private bool _isLoadingHistory;

    public ObservableCollection<ChatContactModel> Contacts { get; } = [];
    public ObservableCollection<ChatMessageModel> Messages { get; } = [];

    public bool IsLoading
    {
        get => _isLoading;
        set => SetBusy(ref _isLoading, value);
    }

    public bool IsLoadingHistory
    {
        get => _isLoadingHistory;
        private set
        {
            if (SetBusy(ref _isLoadingHistory, value)) OnPropertyChanged(nameof(CanSelectContact));
        }
    }

    public bool CanSelectContact => !IsLoadingHistory;

    public ChatContactModel? SelectedContact
    {
        get => _selectedContact;
        set
        {
            if (SetProperty(ref _selectedContact, value) && value != null)
            {
                _ = LoadMessagesForContactAsync(value);
            }
        }
    }

    public string InputText
    {
        get => _inputText;
        set => SetProperty(ref _inputText, value);
    }

    public AsyncRelayCommand SendMessageCommand { get; }

    public ChatViewModel(IApiService api)
    {
        _api = api;

        SendMessageCommand = new AsyncRelayCommand(SendCurrentMessageAsync, () => !IsLoading && !IsLoadingHistory);

        _ = LoadContactsAsync();
    }

    public async Task LoadContactsAsync()
    {
        if (IsLoading) return;

        IsLoading = true;
        try
        {
            var serverContacts = await _api.GetChatContactsAsync();
            Contacts.Clear();

            if (_api.IsServerConnected && serverContacts.Count > 0)
            {
                foreach (var c in serverContacts)
                {
                    Contacts.Add(new ChatContactModel
                    {
                        NhanVienID = c.NhanVienID,
                        HoTen = c.HoTen,
                        VaiTro = c.VaiTro,
                        UnreadCount = c.UnreadCount,
                        IsOnline = true
                    });
                }
            }
            else if (!_api.IsServerConnected)
            {
                Contacts.Add(new ChatContactModel { HoTen = "Nguyễn Thu Hà", VaiTro = "Thu ngân", IsOnline = true });
                Contacts.Add(new ChatContactModel { HoTen = "Lê Hoàng Long", VaiTro = "Phục vụ", IsOnline = true });
                Contacts.Add(new ChatContactModel { HoTen = "Trần Quốc Huy", VaiTro = "Quản lý", IsOnline = true });
            }

            SelectedContact = Contacts.FirstOrDefault();
        }
        catch (Exception ex)
        {
            MessageBox.Show(GetRequestError(ex), "Chat nội bộ", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            IsLoading = false;
        }
    }

    private async Task LoadMessagesForContactAsync(ChatContactModel contact)
    {
        IsLoadingHistory = true;
        try
        {
            Messages.Clear();

            if (contact.NhanVienID > 0 && _api.IsServerConnected)
            {
                var history = await _api.GetChatMessagesAsync(contact.NhanVienID);
                if (!ReferenceEquals(SelectedContact, contact))
                    return;

                int myId = _api.CurrentStaff?.NhanVienID ?? 0;
                foreach (var msg in history)
                {
                    bool isMe = msg.NguoiGuiID == myId;
                    Messages.Add(new ChatMessageModel
                    {
                        TinNhanID = msg.TinNhanID,
                        NguoiGuiID = msg.NguoiGuiID,
                        NguoiNhanID = msg.NguoiNhanID,
                        SenderName = msg.TenNguoiGui,
                        SenderRole = msg.VaiTroNguoiGui,
                        Text = $"{msg.VaiTroNguoiGui}: {msg.NoiDung}",
                        TimeText = msg.ThoiGianGui.ToString("HH:mm"),
                        IsMe = isMe
                    });
                }

                contact.UnreadCount = 0;
                return;
            }

            if (!_api.IsServerConnected)
            {
                Messages.Add(new ChatMessageModel
                {
                    SenderName = contact.HoTen,
                    SenderRole = contact.VaiTro,
                    Text = $"{contact.VaiTro}: Bàn 02 cần kiểm tra lại món lên nhé!",
                    TimeText = "18:24",
                    IsMe = false
                });
                Messages.Add(new ChatMessageModel
                {
                    SenderName = "Tôi",
                    SenderRole = _api.CurrentStaff?.VaiTro ?? "Phục vụ",
                    Text = "Đã cập nhật đơn gọi món ở quầy rồi nhé!",
                    TimeText = "18:26",
                    IsMe = true
                });
            }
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
        var content = InputText?.Trim();
        var target = SelectedContact;
        if (string.IsNullOrWhiteSpace(content) || target == null)
            return;

        if (target.NhanVienID > 0 && _api.IsServerConnected)
        {
            InputText = string.Empty;
            var res = await _api.SendChatMessageAsync(target.NhanVienID, content);
            if (res.IsSuccess && res.ChatMessage != null)
            {
                AppendUniqueMessage(res.ChatMessage);
            }
            else if (!res.IsSuccess)
            {
                MessageBox.Show(res.Message ?? "Không thể gửi tin nhắn.", "Chat nội bộ", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            return;
        }

        var myName = _api.CurrentStaff?.HoTen ?? "Nhân viên";
        var myRole = _api.CurrentStaff?.VaiTro ?? "Phục vụ";
        Messages.Add(new ChatMessageModel
        {
            SenderName = myName,
            SenderRole = myRole,
            Text = $"{myRole}: {content}",
            TimeText = DateTime.Now.ToString("HH:mm"),
            IsMe = true
        });
        InputText = string.Empty;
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
                if (idx >= 0)
                {
                    Contacts.RemoveAt(idx);
                    Contacts.Insert(0, senderContact);
                }
            }
        }
    }

    private void AppendUniqueMessage(ChatMessageDto msg)
    {
        if (Messages.Any(m => m.TinNhanID > 0 && m.TinNhanID == msg.TinNhanID))
            return;

        int myId = _api.CurrentStaff?.NhanVienID ?? 0;
        bool isMe = msg.NguoiGuiID == myId;
        Messages.Add(new ChatMessageModel
        {
            TinNhanID = msg.TinNhanID,
            NguoiGuiID = msg.NguoiGuiID,
            NguoiNhanID = msg.NguoiNhanID,
            SenderName = msg.TenNguoiGui,
            SenderRole = msg.VaiTroNguoiGui,
            Text = $"{msg.VaiTroNguoiGui}: {msg.NoiDung}",
            TimeText = msg.ThoiGianGui.ToString("HH:mm"),
            IsMe = isMe
        });
    }
}
