using System.Collections.ObjectModel;
using RestaurantModern.Services;
using RestaurantModern.ViewModels.Common;

namespace RestaurantModern.ViewModels;

public class StockItemModel
{
    public string MaNL { get; set; } = string.Empty;
    public string TenNL { get; set; } = string.Empty;
    public decimal SoLuongTon { get; set; }
    public string DonViTinh { get; set; } = "kg";
    public decimal DinhMucToiThieu { get; set; }
    public string TrangThai => SoLuongTon <= DinhMucToiThieu ? "Cảnh báo hết" : "Đủ tồn kho";
    public string StatusColor => SoLuongTon <= DinhMucToiThieu ? "#EF4444" : "#16A34A";
}

public class StockViewModel : ViewModelBase
{
    public ObservableCollection<StockItemModel> StockItems { get; } = [];

    public StockViewModel()
    {
        StockItems.Add(new StockItemModel { MaNL = "NL01", TenNL = "Thịt Bò Mỹ Ba Chỉ", SoLuongTon = 18.5m, DonViTinh = "kg", DinhMucToiThieu = 5.0m });
        StockItems.Add(new StockItemModel { MaNL = "NL02", TenNL = "Mực Lá Tươi Phú Quốc", SoLuongTon = 3.2m, DonViTinh = "kg", DinhMucToiThieu = 5.0m });
        StockItems.Add(new StockItemModel { MaNL = "NL03", TenNL = "Tôm Sú Biển Loại 1", SoLuongTon = 12.0m, DonViTinh = "kg", DinhMucToiThieu = 4.0m });
        StockItems.Add(new StockItemModel { MaNL = "NL04", TenNL = "Bia Tiger Bạc 24 lon/thùng", SoLuongTon = 45, DonViTinh = "Thùng", DinhMucToiThieu = 10 });
        StockItems.Add(new StockItemModel { MaNL = "NL05", TenNL = "Rau Cần, Nấm, Bắp Cay", SoLuongTon = 25.0m, DonViTinh = "kg", DinhMucToiThieu = 8.0m });
        StockItems.Add(new StockItemModel { MaNL = "NL06", TenNL = "Nước Cốt Lẩu Thái Đậm Đà", SoLuongTon = 8.0m, DonViTinh = "Lít", DinhMucToiThieu = 10.0m });
    }
}

public class ShiftItemModel
{
    public string Ca { get; set; } = string.Empty;
    public string Gio { get; set; } = string.Empty;
    public string NhanVien { get; set; } = string.Empty;
    public string ViTri { get; set; } = string.Empty;
    public string GhiChu { get; set; } = string.Empty;
}

public class ShiftsViewModel : ViewModelBase
{
    public ObservableCollection<ShiftItemModel> Shifts { get; } = [];

    public ShiftsViewModel()
    {
        Shifts.Add(new ShiftItemModel { Ca = "Ca Sáng", Gio = "08:00 - 14:00", NhanVien = "Trần Quốc Huy (Quản lý), Nguyễn Thu Hà (Thu ngân)", ViTri = "Khu vực sảnh chính", GhiChu = "Kiểm kê đầu ngày" });
        Shifts.Add(new ShiftItemModel { Ca = "Ca Chiều / Tối", Gio = "14:00 - 23:00", NhanVien = "Lê Hoàng Long, Đỗ Quỳnh Mai (Phục vụ)", ViTri = "Khu vực tầng 1 & VIP", GhiChu = "Đông khách cuối tuần" });
        Shifts.Add(new ShiftItemModel { Ca = "Ca Bếp", Gio = "09:00 - 22:00", NhanVien = "Phạm Đình Bảo (Bếp trưởng)", ViTri = "Khu vực bếp nấu", GhiChu = "Nhận nguyên liệu 10h" });
    }
}

public class RevenueStatsViewModel : ViewModelBase
{
    private readonly IApiService? _api;
    private string _tongDoanhThuThang = "0 đ";
    private string _doanhThuHomNay = "0 đ";
    private string _soHoaDonHomNay = "0 Hóa đơn";
    private string _monBanChayNhat = "Đang cập nhật";

    public string TongDoanhThuThang { get => _tongDoanhThuThang; private set => SetProperty(ref _tongDoanhThuThang, value); }
    public string DoanhThuHomNay { get => _doanhThuHomNay; private set => SetProperty(ref _doanhThuHomNay, value); }
    public string SoHoaDonHomNay { get => _soHoaDonHomNay; private set => SetProperty(ref _soHoaDonHomNay, value); }
    public string MonBanChayNhat { get => _monBanChayNhat; private set => SetProperty(ref _monBanChayNhat, value); }

    public RevenueStatsViewModel(IApiService? api = null)
    {
        _api = api;
        if (_api != null)
        {
            _ = LoadStatsAsync();
        }
    }

    public async Task LoadStatsAsync()
    {
        if (_api == null) return;
        try
        {
            var bills = (await _api.GetBillsAsync()).ToList();
            var paidBills = bills.Where(b => b.TrangThai.Equals("Đã thanh toán", StringComparison.OrdinalIgnoreCase)).ToList();

            var now = DateTime.Now;
            var thisMonthBills = paidBills.Where(b => (b.ThoiGianRa ?? b.ThoiGianVao).Month == now.Month && (b.ThoiGianRa ?? b.ThoiGianVao).Year == now.Year).ToList();
            var todayBills = paidBills.Where(b => (b.ThoiGianRa ?? b.ThoiGianVao).Date == DateTime.Today).ToList();

            decimal monthRev = thisMonthBills.Count > 0 ? thisMonthBills.Sum(b => b.TongThanhToan) : paidBills.Sum(b => b.TongThanhToan);
            decimal todayRev = todayBills.Count > 0 ? todayBills.Sum(b => b.TongThanhToan) : (paidBills.Count > 0 ? paidBills.TakeLast(5).Sum(b => b.TongThanhToan) : 0);

            TongDoanhThuThang = $"{monthRev:N0} đ";
            DoanhThuHomNay = $"{todayRev:N0} đ";
            SoHoaDonHomNay = $"{(todayBills.Count > 0 ? todayBills.Count : paidBills.Count)} Hóa đơn";

            var dishes = await _api.GetDishesAsync();
            var topDish = dishes.FirstOrDefault();
            if (topDish != null)
            {
                MonBanChayNhat = topDish.TenMon;
            }
        }
        catch { }
    }
}