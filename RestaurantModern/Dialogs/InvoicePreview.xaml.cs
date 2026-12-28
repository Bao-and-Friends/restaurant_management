using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using RestaurantModern.Models;

namespace RestaurantModern.Dialogs;

public partial class InvoicePreview : Window
{
    private readonly Func<int, Task<InvoiceItemModel?>> _loadDetail;
    private readonly bool _isPrePaymentCheck;
    private Task<InvoiceItemModel?>? _pendingDetail;
    internal InvoiceItemModel Invoice { get; private set; }

    public InvoicePreview(InvoiceItemModel invoice, Func<int, Task<InvoiceItemModel?>> loadDetail, bool isPrePaymentCheck = false)
    {
        InitializeComponent();
        _loadDetail = loadDetail;
        _isPrePaymentCheck = isPrePaymentCheck;
        Invoice = invoice;
        HistoryButton.Visibility = invoice.HoaDonID > 0 ? Visibility.Visible : Visibility.Collapsed;

        if (_isPrePaymentCheck)
        {
            Title = "Phiếu kiểm tra hóa đơn";
            TitleText.Text = "Phiếu tạm tính • Kiểm tra hóa đơn";
            SubtitleText.Text = "In phiếu đưa khách kiểm tra món và số tiền trước khi thu tiền.";
            PrintButton.Content = "In phiếu kiểm tra";
            PrintButton.Style = (Style)FindResource("SecondaryButton");
            ProceedButton.Visibility = Visibility.Visible;
        }
        else if (invoice.HoaDonID <= 0)
        {
            SubtitleText.Text = "Phiếu demo • chưa phải chứng từ thanh toán thực tế";
            PrintButton.Content = "In phiếu demo";
        }

        ReceiptViewer.Document = CreateReceipt();
    }

    internal async Task<bool> RefreshAsync()
    {
        // Xem trước và in dùng chung lần tải nếu SignalR vừa báo thanh toán.
        var request = _pendingDetail ??= _loadDetail(Invoice.HoaDonID);
        try
        {
            var updated = await request;
            if (updated == null || !IsVisible) return false;
            if (updated != Invoice)
            {
                Invoice = updated;
                ReceiptViewer.Document = CreateReceipt();
            }
            return true;
        }
        finally
        {
            if (_pendingDetail == request) _pendingDetail = null;
        }
    }

    private void OrderHistory_Click(object sender, RoutedEventArgs e)
    {
        var main = Owner as MainWindow ?? Application.Current.Windows.OfType<MainWindow>().FirstOrDefault();
        main?.ShowOrderHistory(Invoice.HoaDonID, this);
    }

    private FlowDocument CreateReceipt()
    {
        bool isRealBill = Invoice.HoaDonID > 0;
        var doc = new FlowDocument { PagePadding = new Thickness(24), FontSize = 13, ColumnWidth = 1000 };
        void Line(string text, bool bold = false, bool center = false)
        {
            var paragraph = new Paragraph(new Run(text)) { Margin = new Thickness(0, 4, 0, 4) };
            if (bold) paragraph.FontWeight = FontWeights.Bold;
            if (center) paragraph.TextAlignment = TextAlignment.Center;
            doc.Blocks.Add(paragraph);
        }
        Line("QUẢN LÝ NHÀ HÀNG", true, true);
        Line(_isPrePaymentCheck ? "PHIẾU TẠM TÍNH / KIỂM TRA HÓA ĐƠN" : (isRealBill ? "HÓA ĐƠN THANH TOÁN" : "PHIẾU HÓA ĐƠN – DEMO"), true, true);
        Line("----------------------------------------", false, true);
        Line($"Mã hóa đơn: {Invoice.MaHD}");
        Line(Invoice.BanID == 0 && Invoice.HoaDonID > 0 ? "Đơn mang về" : $"Bàn: {Invoice.TenBan}");
        Line($"Ngày lập: {Invoice.NgayLap:dd/MM/yyyy HH:mm}");
        Line($"Người lập: {Invoice.NhanVienLap}");
        Line($"Thu ngân: {Invoice.ThuNganHienThi}");
        Line($"Phương thức: {Invoice.PhuongThuc}");
        Line($"Trạng thái: {Invoice.TrangThai}");
        Line("----------------------------------------", false, true);
        if (Invoice.BillItems.Count == 0)
            Line("Chưa có dữ liệu chi tiết món.");
        else
        {
            Line("MÓN / SỐ LƯỢNG / THÀNH TIỀN", true);
            foreach (var item in Invoice.BillItems)
            {
                Line(item.TenMon, true);
                if (item.DonGia == 0 && item.GhiChu.StartsWith("Quà tặng · ", StringComparison.Ordinal))
                    Line(item.GhiChu);
                Line($"{item.SoLuong} × {item.DonGia:N0} đ = {item.ThanhTien:N0} đ");
            }
            Line("----------------------------------------", false, true);
        }
        if (isRealBill)
        {
            Line($"Tiền hàng: {Invoice.TongTienHang:N0} đ");
            if (Invoice.PhuThu > 0) Line($"{(Invoice.BanID == 0 ? "Phí đóng gói" : "Phụ thu")}: {Invoice.PhuThu:N0} đ");
            if (Invoice.GiamGia > 0) Line($"Giảm giá: -{Invoice.GiamGia:N0} đ");
            if (Invoice.ThueVAT > 0)
            {
                Line($"Tiền trước thuế: {Invoice.TongTien - Invoice.ThueVAT:N0} đ");
                Line($"Thuế VAT: {Invoice.ThueVAT:N0} đ");
            }
        }
        Line($"TỔNG THANH TOÁN: {Invoice.TongTien:N0} đ", true);
        Line(_isPrePaymentCheck
            ? "Vui lòng kiểm tra hóa đơn trước khi thanh toán!"
            : (isRealBill ? "Cảm ơn quý khách và hẹn gặp lại!" : "Dữ liệu minh họa kiểm thử giao diện."), false, true);
        return doc;
    }

    private void Proceed_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
        Close();
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private async void Print_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button || !button.IsEnabled) return;
        button.IsEnabled = false;
        try
        {
            var dialog = new PrintDialog();
            if (dialog.ShowDialog() != true) return;
            // Có thể một máy khác đã thu tiền khi phiếu đang mở.
            if (Invoice.HoaDonID > 0 && Invoice.TrangThai != "Đã thanh toán" && !await RefreshAsync())
                return;

            var document = CreateReceipt();
            document.PageWidth = dialog.PrintableAreaWidth;
            document.PageHeight = dialog.PrintableAreaHeight;
            dialog.PrintDocument(((IDocumentPaginatorSource)document).DocumentPaginator, "Hoa don " + Invoice.MaHD);
        }
        catch (Exception) { MessageBox.Show(this, "Không thể in. Kiểm tra máy in và thử lại.", "Thông báo"); }
        finally { button.IsEnabled = true; }
    }
}
