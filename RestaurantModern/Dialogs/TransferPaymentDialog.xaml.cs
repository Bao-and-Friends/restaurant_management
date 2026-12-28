using System.Windows;
using System.Windows.Media;
using RestaurantModern.Models;
using RestaurantModern.ViewModels.Common;
using RestaurantShared.DTOs;

namespace RestaurantModern.Dialogs;

public partial class TransferPaymentDialog : Window
{
    private readonly Func<string?, Task<bool>> _savePayment;
    private bool _vatChanged;

    public AsyncRelayCommand ConfirmCommand { get; }
    public bool PaymentCompleted { get; private set; }

    public TransferPaymentDialog(
        InvoiceItemModel invoice,
        CheckoutRequest request,
        bool isDemoOffline,
        Func<string?, Task<bool>> savePayment,
        string? gift,
        decimal vatAmount)
    {
        InitializeComponent();
        _savePayment = savePayment;

        ConfirmCommand = new AsyncRelayCommand(() => CompleteTransferAsync(null), () => !_vatChanged && !PaymentCompleted);
        DataContext = this;
        Closing += (_, args) => args.Cancel = ConfirmCommand.IsExecuting && !PaymentCompleted;

        InvoiceText.Text = $"{invoice.MaHD} • {invoice.TenBan}";
        MethodText.Text = $"Phương thức: {request.PhuongThucThanhToan}";
        if (request.MaKM != null) MethodText.Text += $"\nMã {request.MaKM}";
        if (request.GiamGia > 0) MethodText.Text += $" · Giảm {request.GiamGia:N0} đ";
        if (request.MaKMTang != null) MethodText.Text += $"\nMã {request.MaKMTang}";
        if (gift != null) MethodText.Text += $"\n{gift} · 0 đ";
        if (invoice.BanID == 0 && request.PhuThu > 0)
            MethodText.Text += $"\nPhí đóng gói: {request.PhuThu:N0} đ";
        if (request.VatRate > 0)
            MethodText.Text += $"\nTiền trước thuế: {request.TongDuKien - vatAmount:N0} đ\nVAT ({request.VatRate * 100m:0.##}%): {vatAmount:N0} đ";
        else if (request.VatRate == 0)
            MethodText.Text += "\nKhông áp dụng VAT";

        AmountText.Text = $"{(request.TongDuKien ?? invoice.TongTien):N0} đ";
        QrRefText.Text = invoice.MaHD;
        TransferContentText.Text = $"Nội dung CK: THANH TOAN {invoice.MaHD}";

        if (isDemoOffline)
            NoteText.Text = "Đang ở chế độ ngoại tuyến; thao tác chưa đồng bộ lên máy chủ.";
    }

    // Điểm mở rộng cho webhook / SignalR báo tiền đã về tài khoản ngân hàng.
    public Task MarkTransferReceivedAsync(string? transactionRef = null)
        => CompleteTransferAsync(transactionRef);

    public void InvalidateVat()
    {
        if (ConfirmCommand.IsExecuting || PaymentCompleted) return;
        _vatChanged = true;
        ConfirmCommand.RaiseCanExecuteChanged();
        AmountText.Text = "VAT đã thay đổi";
        WaitingProgress.Visibility = Visibility.Collapsed;
        StatusTitleText.Text = "Tổng tiền đã thay đổi theo cấu hình VAT mới";
        NoteText.Text = "Hãy quay lại kiểm tra tổng tiền mới trước khi xác nhận chuyển khoản.";
    }

    private async Task CompleteTransferAsync(string? transactionRef)
    {
        if (_vatChanged || PaymentCompleted) return;

        bool saved = await _savePayment(transactionRef);
        if (!saved) return;

        PaymentCompleted = true;
        ConfirmCommand.RaiseCanExecuteChanged();
        WaitingProgress.Visibility = Visibility.Collapsed;
        StatusBox.Background = new SolidColorBrush(Color.FromRgb(0xDC, 0xFC, 0xE7));
        StatusBox.BorderBrush = new SolidColorBrush(Color.FromRgb(0x86, 0xEF, 0xAC));
        StatusTitleText.Foreground = new SolidColorBrush(Color.FromRgb(0x16, 0xA3, 0x4A));
        StatusTitleText.Text = "Chuyển khoản thành công!";
        NoteText.Text = "Đã ghi nhận thanh toán và hoàn tất hóa đơn.";

        MessageBox.Show(this, "Chuyển khoản thành công!", "Thông báo thanh toán", MessageBoxButton.OK, MessageBoxImage.Information);
        DialogResult = true;
    }
}
