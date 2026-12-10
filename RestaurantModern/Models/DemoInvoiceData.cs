namespace RestaurantModern.Models;

/// <summary>Temporary UI fixture. Replace with invoice detail from API.</summary>
public static class DemoInvoiceData
{
    public static List<InvoiceItemModel> Create()
    {
        var now = DateTime.Now;
        return [
            Invoice("HD001", "Bàn 02", now.AddMinutes(-40), "Trần Thị B", "VietQR", "Chờ thanh toán",
                Item("Lẩu Thái hải sản", 1, 350000), Item("Bò nướng tảng", 2, 189000), Item("Nước ngọt", 6, 28000)),
            Invoice("HD002", "Bàn 03", now.AddMinutes(-30), "Nguyễn Văn A", "Tiền mặt", "Chờ thanh toán",
                Item("Lẩu Thái hải sản", 4, 350000), Item("Nước ngọt", 2, 25000)),
            Invoice("HD003", "Bàn 06", now.AddMinutes(-50), "Trần Thị B", "VietQR", "Chờ thanh toán",
                Item("Lẩu bò", 1, 320000), Item("Gà chiên giòn", 3, 95000), Item("Nước suối", 1, 15000)),
            Invoice("HD004", "Phòng VIP 01", now.AddHours(-1), "Lê Văn C", "VietQR", "Chờ thanh toán",
                Item("Lẩu Thái hải sản", 10, 350000), Item("Bò nướng", 2, 175000)),
            Invoice("HD005", "Bàn 01", now.AddHours(-2), "Trần Thị B", "VietQR", "Đã thanh toán",
                Item("Lẩu Thái hải sản", 3, 350000), Item("Gà chiên giòn", 2, 95000), Item("Nước suối", 1, 10000)),
            Invoice("HD006", "Bàn 05", now.AddHours(-3), "Nguyễn Văn A", "Tiền mặt", "Đã thanh toán",
                Item("Lẩu bò", 2, 320000), Item("Khoai tây chiên", 2, 45000), Item("Nước ngọt", 2, 25000)),
            Invoice("HD007", "Bàn 08", now.AddHours(-4), "Lê Văn C", "Tiền mặt", "Đã thanh toán",
                Item("Lẩu Thái hải sản", 1, 350000), Item("Gà chiên giòn", 1, 95000), Item("Nước suối", 1, 5000)),
        ];
    }

    private static OrderDetailItem Item(string name, int quantity, decimal unitPrice) =>
        new() { TenMon = name, SoLuong = quantity, DonGia = unitPrice };

    private static InvoiceItemModel Invoice(string code, string table, DateTime date, string staff, string method, string status, params OrderDetailItem[] items) =>
        new() { MaHD = code, TenBan = table, NgayLap = date, NhanVienLap = staff, PhuongThuc = method, TrangThai = status,
            BillItems = items.ToList(), TongTien = items.Sum(x => x.ThanhTien) };
}
