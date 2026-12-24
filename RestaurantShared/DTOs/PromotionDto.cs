namespace RestaurantShared.DTOs;

public sealed class PromotionDto
{
    public int KhuyenMaiID { get; init; }
    public string MaKM { get; init; } = "";
    public string TenKM { get; init; } = "";
    public string LoaiKM { get; init; } = "";
    public decimal GiaTri { get; init; }
    public decimal DieuKienToiThieu { get; init; }
    public DateTime NgayBatDau { get; init; }
    public int? SoLuongToiDa { get; init; }
    public int DaSuDung { get; init; }
    public bool HasBills { get; init; }
    public bool CanModify => DaSuDung == 0 && !HasBills;
    public bool IsPaused => TrangThai == "Tạm ngưng";
    public DateTime NgayKetThuc { get; init; }
    public string TrangThai { get; init; } = "";

    public int? MonTangID { get; init; }
    public int? SoLuongTang { get; init; }
    public decimal? SoPhanTangConLai { get; init; }
    public string? TenMonTang { get; init; }

    public string? GiftText() => MonTangID.HasValue ? $"Tặng {SoLuongTang} × {TenMonTang}" : null;

    public string Describe()
    {
        var discount = LoaiKM switch
        {
            "Phần trăm" => $"Giảm {GiaTri:0.##}%",
            "Tiền mặt" => $"Giảm {GiaTri:N0} đ",
            _ => ""
        };
        if (GiftText() is not { } gift) return discount.Length == 0 ? LoaiKM : discount;
        return discount.Length == 0 ? gift : $"{discount} + {gift}";
    }

    public bool HasGift() => MonTangID is > 0 && SoLuongTang is > 0;
    public bool HasDiscount() => LoaiKM is "Phần trăm" or "Tiền mặt" && GiaTri > 0;
}

public interface IPromotionLine
{
    int ChiTietID { get; }
    int MonID { get; }
    int SoLuong { get; }
    decimal DonGia { get; }
}

// WPF báo giá và API tính lại trên các dòng hóa đơn đã khóa bằng cùng một quy tắc.
public sealed record PromotionQuote(
    PromotionDto? DiscountPromo, PromotionDto? GiftPromo,
    IReadOnlyDictionary<int, int> FreeUnits, int ExtraUnits, decimal GiftCredit, decimal Discount)
{
    public decimal Savings => GiftCredit + Discount;

    public string? GiftSummary()
    {
        if (GiftPromo == null) return null;
        var matched = GiftPromo.SoLuongTang - ExtraUnits;
        if (matched == 0) return $"Tặng thêm {ExtraUnits} × {GiftPromo.TenMonTang}";
        var text = $"Miễn tiền {matched} × {GiftPromo.TenMonTang} đã gọi";
        return ExtraUnits == 0 ? text : $"{text}, tặng thêm {ExtraUnits}";
    }

    public static PromotionQuote? Calculate(decimal subtotal, IEnumerable<IPromotionLine> lines,
        IReadOnlyList<PromotionDto> promotions)
    {
        if (subtotal <= 0 || promotions.Count is < 1 or > 2) return null;
        PromotionDto? reduction = null, gift = null;
        foreach (var promo in promotions)
        {
            // Điều kiện tối thiểu của cả hai mã đều xét trên tiền món ban đầu.
            if (promo.TrangThai != "Đang áp dụng" || subtotal < promo.DieuKienToiThieu ||
                (!promo.HasGift() && !promo.HasDiscount())) return null;
            if (promo.HasDiscount())
            {
                if (reduction != null) return null;
                reduction = promo;
            }
            if (promo.HasGift())
            {
                if (gift != null) return null;
                gift = promo;
            }
        }

        var freeUnits = new Dictionary<int, int>();
        var remaining = gift?.SoLuongTang ?? 0;
        decimal credit = 0;
        if (gift != null)
        {
            // Một món có thể được gọi nhiều lần với các đơn giá và ghi chú khác nhau.
            foreach (var line in lines.Where(l => l.MonID == gift.MonTangID && l.DonGia > 0 && l.SoLuong > 0)
                                      .OrderBy(l => l.ChiTietID))
            {
                int count = Math.Min(remaining, line.SoLuong);
                freeUnits.Add(line.ChiTietID, count);
                credit += count * line.DonGia;
                remaining -= count;
                if (remaining == 0) break;
            }
        }

        // Chỉ phần tặng thêm mới tiêu hao kho khi thanh toán.
        if (gift?.SoPhanTangConLai is decimal available && remaining > available) return null;
        decimal payable = subtotal - credit;
        if (payable < 0) return null;
        var amount = reduction?.LoaiKM switch
        {
            "Phần trăm" => payable * reduction.GiaTri / 100m,
            "Tiền mặt" => reduction.GiaTri,
            _ => 0m
        };
        var discount = Math.Clamp(Math.Round(amount, 0, MidpointRounding.AwayFromZero), 0m, payable);
        if (reduction != null && discount == 0) return null;
        return new(reduction, gift, freeUnits, remaining, credit, discount);
    }
}

public sealed record CreatePromotionRequest(
    string MaKM, string TenKM, string LoaiKM, decimal GiaTri, decimal DieuKienToiThieu,
    DateTime NgayBatDau, DateTime NgayKetThuc, int? SoLuongToiDa = null,
    int? MonTangID = null, int? SoLuongTang = null)
{
    public string? Validate()
    {
        if (string.IsNullOrWhiteSpace(MaKM) || MaKM.Length > 10 || !MaKM.All(char.IsAsciiLetterOrDigit))
            return "Mã gồm 1–10 chữ cái A–Z hoặc chữ số.";
        if (string.IsNullOrWhiteSpace(TenKM) || TenKM.Trim().Length > 100)
            return "Tên chương trình cần từ 1 đến 100 ký tự.";
        if (NgayBatDau == default || NgayKetThuc.Date < NgayBatDau.Date ||
            NgayKetThuc.Date < DateTime.UtcNow.AddHours(7).Date)
            return "Vui lòng kiểm tra ngày bắt đầu và ngày kết thúc.";
        if (SoLuongToiDa is <= 0) return "Số lượt phải lớn hơn 0 hoặc để trống.";
        if (DieuKienToiThieu is < 0 or >= 10000000000000000m || DieuKienToiThieu != decimal.Truncate(DieuKienToiThieu))
            return "Hóa đơn tối thiểu phải là số nguyên không âm hợp lệ.";
        if (MonTangID.HasValue != SoLuongTang.HasValue || MonTangID is <= 0 || SoLuongTang is <= 0)
            return "Hãy chọn món tặng và số lượng nguyên dương.";
        return LoaiKM switch
        {
            "Tặng món" when MonTangID != null && GiaTri == 0 => null,
            "Phần trăm" when GiaTri is > 0 and <= 100 && decimal.Round(GiaTri, 2) == GiaTri => null,
            "Tiền mặt" when GiaTri is > 0 and < 10000000000000000m && decimal.Truncate(GiaTri) == GiaTri => null,
            _ => "Kiểm tra hình thức ưu đãi, mức giảm hoặc món tặng."
        };
    }
}
