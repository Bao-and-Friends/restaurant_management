using System.Windows;
using RestaurantModern.Models;
using RestaurantModern.ViewModels.Common;

namespace RestaurantModern.Dialogs;

public partial class PaymentConfirmDialog : Window
{
    public AsyncRelayCommand ConfirmCommand { get; }

    public PaymentConfirmDialog(InvoiceItemModel invoice, RestaurantShared.DTOs.CheckoutRequest request, decimal change, bool isDemoOffline,
                                Func<Task> savePayment, string? gift = null)
    {
        InitializeComponent();
        bool confirmed = false;
        ConfirmCommand = new AsyncRelayCommand(async () =>
        {
            await savePayment();
            confirmed = true;
            DialogResult = true;
        });
        DataContext = this;
        Closing += (_, args) => args.Cancel = ConfirmCommand.IsExecuting && !confirmed;
        InvoiceText.Text = $"{invoice.MaHD} • {invoice.TenBan}";
        string method = request.PhuongThucThanhToan;
        decimal cash = request.TienKhachDua;
        MethodText.Text = $"Phương thức: {method}";
        if (request.MaKM != null) MethodText.Text += $"\nMã {request.MaKM}";
        if (request.GiamGia > 0) MethodText.Text += $" · Giảm {request.GiamGia:N0} đ";
        if (request.MaKMTang != null) MethodText.Text += $"\nMã {request.MaKMTang}";
        if (gift != null) MethodText.Text += $"\n{gift} · 0 đ";
        AmountText.Text = $"{request.TongDuKien:N0} đ";
        CashText.Text = method.Contains("Tiền mặt", StringComparison.OrdinalIgnoreCase)
            ? $"Khách đưa: {cash:N0} đ\nTiền thừa: {change:N0} đ"
            : "Đã đối soát giao dịch chuyển khoản ngân hàng / quét mã VietQR.";
        if (isDemoOffline)
            NoteText.Text = "Đang ở chế độ ngoại tuyến; thao tác chưa đồng bộ lên máy chủ.";
    }
}
