using RestaurantModern.ViewModels.Common;
using RestaurantShared.DTOs;
using RestaurantShared.Models.SQLData;

namespace RestaurantModern.Models;

public class NavigationItem
{
    public string Title { get; set; } = string.Empty;
    public string Tag { get; set; } = string.Empty;
    public string Icon { get; set; } = "📌";
    public string Subtitle { get; set; } = string.Empty;
}

public class TableItem : ISearchSuggestion
{
    public string SearchTitle => TenBan;
    public string SearchInfo => $"{MaBan} · {TrangThai}";
    public int BanID { get; set; }
    public string MaBan { get; set; } = string.Empty;
    public string TenBan { get; set; } = string.Empty;
    public int SucChua { get; set; } = 4;
    public string TrangThai { get; set; } = "Trống";
    public string KhuVuc { get; set; } = "Tầng 1";
    public DateTime? CheckIn { get; set; }
    public decimal TongTienTamTinh { get; set; }

    public bool CanReserve => BanID > 0 && string.Equals(TrangThai?.Trim(), "Trống", StringComparison.OrdinalIgnoreCase);
    public DateTime? ThoiGianDat { get; set; }
    public int? SoLuongKhachDat { get; set; }
    public string? ReservationSummary => TrangThai == "Đã Đặt" && ThoiGianDat is { } time
        ? $"{time:HH:mm · dd/MM/yyyy} · {SoLuongKhachDat} khách" : null;

    public string StatusBadgeColor => TrangThai switch
    {
        "Có Khách" => "#F97316",
        "Đã Đặt" => "#2563EB",
        "Chờ Dọn" => "#64748B",
        _ => "#16A34A"
    };

    public string StatusBadgeBackground => TrangThai switch
    {
        "Có Khách" => "#FFEDD5",
        "Đã Đặt" => "#DBEAFE",
        "Chờ Dọn" => "#F1F5F9",
        _ => "#DCFCE7"
    };

    public string StatusIcon => TrangThai switch
    {
        "Có Khách" => "👥",
        "Đã Đặt" => "📅",
        "Chờ Dọn" => "🧹",
        _ => "🪑"
    };
}

public class OrderDetailItem : ViewModelBase, IPromotionLine
{
    private int _soLuong = 1;
    private bool _canIncrease = true;
    private decimal _donGia;
    private string _tenMon = string.Empty;

    public OrderDetailItem WithQuantity(int quantity) => new()
    {
        ChiTietID = ChiTietID, MonID = MonID, MaMon = MaMon, TenMon = TenMon,
        SoLuong = quantity, DonGia = DonGia, TrangThai = TrangThai,
        CanIncreaseQuantity = CanIncreaseQuantity, GhiChu = GhiChu
    };

    public int ChiTietID { get; set; }
    public int MonID { get; set; }
    public string MaMon { get; set; } = string.Empty;
    public string TenMon { get => _tenMon; set => SetProperty(ref _tenMon, value); }
    public int SoLuong
    {
        get => _soLuong;
        set { if (SetProperty(ref _soLuong, value)) OnPropertyChanged(nameof(ThanhTien)); }
    }
    public decimal DonGia
    {
        get => _donGia;
        set { if (SetProperty(ref _donGia, value)) OnPropertyChanged(nameof(ThanhTien)); }
    }
    public decimal ThanhTien => SoLuong * DonGia;
    public string TrangThai { get; set; } = "Đang phục vụ";
    public bool CanIncreaseQuantity { get => _canIncrease; set => SetProperty(ref _canIncrease, value); }
    public string GhiChu { get; set; } = string.Empty;
}

public class MenuItemModel : ISearchSuggestion
{
    public string SearchTitle => TenMon;
    public string SearchInfo => ConMon ? $"{DonGia:N0} đ" : StatusText;
    public int MonID { get; set; }
    public int DanhMucID { get; set; }
    public string MaMon { get; set; } = string.Empty;
    public string TenMon { get; set; } = string.Empty;
    public string DanhMuc { get; set; } = string.Empty;
    public decimal DonGia { get; set; }
    public string DonViTinh { get; set; } = "Đĩa";
    public string? TrangThai { get; init; }
    public bool ConMon => DishDATA.IsAvailableForOrdering(TrangThai);
    public IReadOnlyList<RecipeIngredient> DinhLuong { get; init; } = [];
    public decimal? Capacity => DinhLuong.Min(r => (decimal?)r.Capacity());
    public decimal? Remaining { get; set; }
    public bool CanPick => ConMon && Remaining != 0;
    public string PickLabel => !ConMon ? StatusText : Remaining switch
    {
        null => "+ Chọn món",
        0 => Capacity == 0 ? "Thiếu nguyên liệu" : "Đã chọn tối đa",
        _ => $"+ Chọn · còn {Remaining:0} {DonViTinh}"
    };
    public string StockLabel => !ConMon ? StatusText : Capacity switch
    {
        null => "Chưa định lượng",
        0 => "Thiếu nguyên liệu",
        _ => $"Còn {Capacity:0} {DonViTinh}"
    };
    public bool HetMon => string.Equals(TrangThai?.Trim(), "Hết món", StringComparison.OrdinalIgnoreCase);
    public string Icon { get; set; } = "🍲";
    public string MoTa { get; set; } = string.Empty;
    public System.Windows.Media.ImageSource? PreviewImage { get; set; }
    public string StatusText => ConMon ? "Đang phục vụ" : HetMon ? "Hết món" : "Ngừng bán";
    public string StatusBg => ConMon ? "#DCFCE7" : "#FEE2E2";
    public string StatusFg => ConMon ? "#16A34A" : "#EF4444";
}

public class StaffItemModel(StaffDATA staff) : ISearchSuggestion
{
    public string SearchTitle => HoTen;
    public string SearchInfo => $"{MaNV} · {VaiTro}";
    public int NhanVienID { get; } = staff.NhanVienID;
    public string MaNV { get; } = staff.MaNV;
    public StaffEditData Details { get; } = StaffEditData.FromStaff(staff);
    public string HoTen => Details.HoTen;
    public string VaiTro => Details.VaiTro;
    public string SoDienThoai => Details.SoDienThoai ?? "—";
    public string Email => Details.Email ?? "—";
    public string TrangThai => Details.TrangThai;
}

// Bản nháp riêng để nút Hủy bỏ không làm thay đổi thẻ đang hiển thị.
public class StaffEditModel(StaffItemModel item)
{
    public StaffItemModel Item { get; } = item;
    public string HoTen { get; set; } = item.HoTen;
    public DateTime? NgaySinh { get; set; } = item.Details.NgaySinh?.ToDateTime(TimeOnly.MinValue);
    public string GioiTinh { get; set; } = item.Details.GioiTinh ?? "";
    public string? SoDienThoai { get; set; } = item.Details.SoDienThoai;
    public string? Email { get; set; } = item.Details.Email;
    public string? DiaChi { get; set; } = item.Details.DiaChi;
    public string VaiTro { get; set; } = item.VaiTro;
    public string TrangThai { get; set; } = item.TrangThai;

    public StaffEditData ToData() => new StaffEditData(HoTen,
        NgaySinh.HasValue ? DateOnly.FromDateTime(NgaySinh.Value) : null,
        GioiTinh, SoDienThoai, Email, DiaChi, VaiTro, TrangThai).Normalize();
}

public class InvoiceItemModel : ISearchSuggestion
{
    public string SearchTitle => MaHD;
    public string SearchInfo => TenBan;
    public int HoaDonID { get; set; }
    public int BanID { get; set; }
    public string MaHD { get; set; } = string.Empty;
    public List<OrderDetailItem> BillItems { get; set; } = [];
    public string TenBan { get; set; } = string.Empty;
    public DateTime NgayLap { get; set; } = DateTime.Now;
    public string NhanVienLap { get; set; } = string.Empty;
    public string? TenThuNgan { get; set; }
    public string ThuNganHienThi =>
        string.Equals(TrangThai?.Trim(), "Đã thanh toán", StringComparison.OrdinalIgnoreCase)
        && !string.IsNullOrWhiteSpace(TenThuNgan) ? TenThuNgan.Trim() : "—";
    public decimal TongTienHang { get; set; }
    public decimal ThueVAT { get; set; }
    public decimal GiamGia { get; set; }
    public decimal PhuThu { get; set; }
    public decimal TongTien { get; set; }
    public string PhuongThuc { get; set; } = "Tiền mặt";
    public string TrangThai { get; set; } = "Đã thanh toán";
    public string StatusBg => TrangThai == "Đã thanh toán" ? "#DCFCE7" : "#FFEDD5";
    public string StatusFg => TrangThai == "Đã thanh toán" ? "#16A34A" : "#F97316";
}

public class ChatContactModel : ViewModelBase
{
    private bool? _isOnline;
    private int _unreadCount;
    public int NhanVienID { get; set; }
    public string MaNV { get; set; } = string.Empty;
    public string HoTen { get; set; } = string.Empty;
    public string VaiTro { get; set; } = string.Empty;
    public int UnreadCount
    {
        get => _unreadCount;
        set
        {
            if (SetProperty(ref _unreadCount, value)) OnPropertyChanged(nameof(DisplayText));
        }
    }

    // null khi máy đang xem chat chưa đồng bộ được trạng thái với Hub.
    public bool? IsOnline
    {
        get => _isOnline;
        set
        {
            if (!SetProperty(ref _isOnline, value)) return;
            OnPropertyChanged(nameof(StatusText));
            OnPropertyChanged(nameof(StatusColor));
            OnPropertyChanged(nameof(StatusTextColor));
            OnPropertyChanged(nameof(IsOffline));
        }
    }
    public bool IsOffline => IsOnline == false;
    public string StatusText => IsOnline switch { true => "Trực tuyến", false => "Ngoại tuyến", null => "Chưa rõ" };
    public string StatusColor => IsOnline == true ? "#16A34A" : "#94A3B8";
    public string StatusTextColor => IsOnline == true ? "#137741" : "#5C6D83";
    public string DisplayText => UnreadCount > 0
        ? $"{HoTen} · {VaiTro} ({UnreadCount} mới)"
        : $"{HoTen} · {VaiTro}";
}

public class ChatMessageModel
{
    public int TinNhanID { get; set; }
    public int NguoiGuiID { get; set; }
    public int NguoiNhanID { get; set; }
    public string SenderName { get; set; } = string.Empty;
    public string SenderRole { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;
    public string TimeText { get; set; } = string.Empty;
    public bool IsMe { get; set; }
    public string BubbleBackground => IsMe ? "#234569" : "#F0F4F9";
    public string BubbleForeground => IsMe ? "#FFFFFF" : "#1D2E48";
    public string HorizontalAlign => IsMe ? "Right" : "Left";
}

public class PromoItemModel : ISearchSuggestion
{
    public PromotionDto Source { get; init; } = new();
    public string ToggleIcon => Source.IsPaused ? "\uE768" : "\uE769";
    public string ToggleHint => Source.IsPaused ? "Kích hoạt lại" : "Tạm ngưng";
    public string EditHint => Source.CanModify ? "Sửa mã" : "Mã đã dùng chỉ có thể tạm ngưng";
    public string SearchTitle => TenChuongTrinh;
    public string SearchInfo => MaVoucher;
    public string MaVoucher { get; set; } = string.Empty;
    public string TenChuongTrinh { get; set; } = string.Empty;
    public string HinhThuc { get; set; } = "Giảm 10%";
    public string DieuKien { get; set; } = "Hóa đơn từ 500k";
    public string HanDung { get; set; } = "31/12/2026";
    public string TrangThai { get; set; } = "Đang áp dụng";
    public string StatusBg => TrangThai == "Đang áp dụng" ? "#DCFCE7" : "#FEE2E2";
    public string StatusFg => TrangThai == "Đang áp dụng" ? "#16A34A" : "#EF4444";
}

public class LogItemModel : ISearchSuggestion
{
    public string SearchTitle => HanhDong;
    public string SearchInfo => $"{NguoiThucHien} · {ChucNang}";
    public string ThoiGian { get; set; } = string.Empty;
    public string NguoiThucHien { get; set; } = string.Empty;
    public string ChucNang { get; set; } = string.Empty;
    public string HanhDong { get; set; } = string.Empty;
    public string KetQua { get; set; } = "Thành công";
    public string ResultBg => KetQua == "Thành công" ? "#DCFCE7" : "#FEE2E2";
    public string ResultFg => KetQua == "Thành công" ? "#16A34A" : "#EF4444";
}
