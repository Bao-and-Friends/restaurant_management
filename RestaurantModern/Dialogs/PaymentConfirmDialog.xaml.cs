using System.Windows;
using RestaurantModern.Models;

namespace RestaurantModern.Dialogs;

public partial class PaymentConfirmDialog : Window
{
    public PaymentConfirmDialog(InvoiceItemModel invoice, string method, decimal cash, decimal change)
    {
        InitializeComponent();
        InvoiceText.Text = $"{invoice.MaHD} • {invoice.TenBan}";
        MethodText.Text = $"Phương thức: {method}";
        AmountText.Text = $"{invoice.TongTien:N0} đ";
        CashText.Text = method == "Tiền mặt" ? $"Khách đưa: {cash:N0} đ\nTiền thừa: {change:N0} đ" : "Chuyển khoản demo; không có giao dịch ngân hàng thực.";
    }
    private void Confirm_Click(object sender, RoutedEventArgs e) => DialogResult = true;
}