using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using RestaurantModern.Models;

namespace RestaurantModern.Dialogs;

public partial class InvoicePreview : Window
{
    private readonly InvoiceItemModel _invoice;
    public InvoicePreview(InvoiceItemModel invoice)
    {
        InitializeComponent();
        _invoice = invoice;
        ReceiptViewer.Document = CreateReceipt();
    }

    private FlowDocument CreateReceipt()
    {
        bool isRealBill = _invoice.HoaDonID > 0;
        var doc = new FlowDocument { PagePadding = new Thickness(24), FontSize = 13, ColumnWidth = 1000 };
        void Line(string text, bool bold = false, bool center = false)
        {
            var paragraph = new Paragraph(new Run(text)) { Margin = new Thickness(0, 4, 0, 4) };
            if (bold) paragraph.FontWeight = FontWeights.Bold;
            if (center) paragraph.TextAlignment = TextAlignment.Center;
            doc.Blocks.Add(paragraph);
        }
        Line("QUẢN LÝ NHÀ HÀNG", true, true);
        Line(isRealBill ? "HÓA ĐƠN THANH TOÁN" : "PHIẾU HÓA ĐƠN – DEMO", true, true);
        Line("----------------------------------------", false, true);
        Line($"Mã hóa đơn: {_invoice.MaHD}");
        Line($"Bàn: {_invoice.TenBan}");
        Line($"Ngày lập: {_invoice.NgayLap:dd/MM/yyyy HH:mm}");
        Line($"Nhân viên: {_invoice.NhanVienLap}");
        Line($"Phương thức: {_invoice.PhuongThuc}");
        Line($"Trạng thái: {_invoice.TrangThai}");
        Line("----------------------------------------", false, true);
        if (_invoice.BillItems.Count == 0)
            Line("Chưa có dữ liệu chi tiết món.");
        else
        {
            Line("MÓN / SỐ LƯỢNG / THÀNH TIỀN", true);
            foreach (var item in _invoice.BillItems)
            {
                Line(item.TenMon, true);
                Line($"{item.SoLuong} × {item.DonGia:N0} đ = {item.ThanhTien:N0} đ");
            }
            Line("----------------------------------------", false, true);
        }
        if (isRealBill)
        {
            Line($"Tiền hàng: {_invoice.TongTienHang:N0} đ");
            if (_invoice.PhuThu > 0) Line($"Phụ thu: {_invoice.PhuThu:N0} đ");
            if (_invoice.ThueVAT > 0) Line($"Thuế VAT: {_invoice.ThueVAT:N0} đ");
            if (_invoice.GiamGia > 0) Line($"Giảm giá: -{_invoice.GiamGia:N0} đ");
        }
        Line($"TỔNG THANH TOÁN: {_invoice.TongTien:N0} đ", true);
        Line(isRealBill ? "Cảm ơn quý khách và hẹn gặp lại!" : "Dữ liệu minh họa kiểm thử giao diện.", false, true);
        return doc;
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void Print_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new PrintDialog();
        if (dialog.ShowDialog() != true) return;
        try
        {
            var document = CreateReceipt();
            document.PageWidth = dialog.PrintableAreaWidth;
            document.PageHeight = dialog.PrintableAreaHeight;
            dialog.PrintDocument(((IDocumentPaginatorSource)document).DocumentPaginator, "Hoa don " + _invoice.MaHD);
        }
        catch (Exception) { MessageBox.Show(this, "Không thể in. Kiểm tra máy in và thử lại.", "Thông báo"); }
    }
}
