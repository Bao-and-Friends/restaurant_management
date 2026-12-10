using System.Windows;
using RestaurantModern.Models;

namespace RestaurantModern.Dialogs;

public partial class PaymentConfirmDialog : Window
{
    public PaymentConfirmDialog(InvoiceItemModel invoice, string method, decimal cash, decimal change, bool isDemoOffline = false)
    {
        InitializeComponent();
        InvoiceText.Text = $"{invoice.MaHD} • {invoice.TenBan}";
        MethodText.Text = $"Phương thức: {method}";
        AmountText.Text = $"{invoice.TongTien:N0} đ";
        CashText.Text = method.Contains("Tiền mặt", StringComparison.OrdinalIgnoreCase)
            ? $"Khách đưa: {cash:N0} đ\nTiền thừa: {change:N0} đ"
            : "Đã đối soát giao dịch chuyển khoản ngân hàng / quét mã VietQR.";
        if (isDemoOffline)
            NoteText.Text = "Đang ở chế độ ngoại tuyến; thao tác chưa đồng bộ lên máy chủ.";
    }

    private void Confirm_Click(object sender, RoutedEventArgs e) => DialogResult = true;
}
