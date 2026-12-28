using System.Collections.ObjectModel;
using RestaurantModern.Models;
using RestaurantShared.DTOs;
using RestaurantModern.Services;
using RestaurantModern.ViewModels.Common;

namespace RestaurantModern.ViewModels;

public class PaymentViewModel : ViewModelBase
{
    private readonly IApiService _api;
    private readonly Action<string, object?> _navigate;

    private InvoiceItemModel? _selectedInvoice;
    private string _paymentMethod = "Tiền mặt";
    private string _notificationMessage = string.Empty;
    private bool _isLoading;
    private bool _isLoadingBillItems;
    private bool _reloadInvoices, _reloadOffers;

    public sealed record Offer(PromotionDto Promo, PromotionQuote Quote, bool Applied, string? BlockReason, bool IsBest = false)
    {
        public string Code => Promo.MaKM;
        public bool CanApply => !Applied && BlockReason == null;
        public string Benefit
        {
            get
            {
                var gift = Promo.HasGift() ? Quote.GiftSummary() : null;
                if (!Promo.HasDiscount()) return gift ?? "";
                return $"Giảm {Quote.Discount:N0} đ" + (gift == null ? "" : $" + {gift}");
            }
        }
        public string Description => $"{Code} · {Benefit}";
        public string Condition => Applied ? "Đã áp dụng" : BlockReason ??
            ((IsBest ? "Tốt nhất · " : "") + $"Đơn từ {Promo.DieuKienToiThieu:N0} đ");
        public string Header => Applied ? "Đã áp dụng" : Quote.Savings > 0 ? "Gợi ý giảm nhiều nhất" : "Gợi ý món tặng";
        public string ActionLabel => Applied ? "Gỡ mã" : "Áp mã";
    }

    private readonly Dictionary<int, PromotionQuote> _selections = [];
    private readonly List<(PromotionDto Promo, PromotionQuote Alone)> _catalog = [];
    private IReadOnlyList<PromotionDto> _selectedCodes = [];
    private PromotionQuote? _quote;
    private string _promoInput = "";
    private string _promoMessage = "";
    private bool _showPromos;
    public IReadOnlyList<Offer> Offers { get; private set; } = [];
    public IReadOnlyList<Offer> Highlights => _quote == null ? Offers.Take(1).ToList() : Offers.Where(o => o.Applied).ToList();
    public bool HasOffers => Offers.Count > 0;
    public bool CanAddPromo => Offers.Any(o => o.CanApply);
    public string? AppliedGift => _quote?.GiftSummary();
    public bool HasGift => AppliedGift != null;
    public bool ShowPromos { get => _showPromos; set => SetProperty(ref _showPromos, value); }
    public string PromoInput { get => _promoInput; set => SetProperty(ref _promoInput, value); }
    public string PromoMessage { get => _promoMessage; private set => SetProperty(ref _promoMessage, value); }
    public decimal GiftCredit => _quote?.GiftCredit ?? 0m;
    public bool HasGiftCredit => GiftCredit > 0;
    public string GiftLabel => $"Tặng món · {_quote?.GiftPromo?.MaKM}";
    public string DiscountLabel => _quote?.DiscountPromo is { } promo ? $"Giảm giá · {promo.MaKM}" : "Giảm giá";
    public decimal Subtotal => SelectedInvoice switch
    {
        null => 0,
        { HoaDonID: <= 0 } demo => demo.TongTien + demo.GiamGia,
        var bill => bill.TongTienHang + bill.PhuThu
    };
    public bool IsTakeaway => SelectedInvoice is { BanID: 0, HoaDonID: > 0 };
    public bool FromTakeaway { get; }
    public decimal PackagingFee => IsTakeaway ? SelectedInvoice!.PhuThu : 0m;
    public bool HasPackagingFee => PackagingFee > 0;
    public decimal FoodSubtotal => Subtotal - PackagingFee;
    public decimal Discount => _quote?.Discount ?? SelectedInvoice?.GiamGia ?? 0;
    private VatQuote Totals => VatQuote.Calculate(Subtotal - GiftCredit, Discount, SelectedInvoice?.VatRate ?? 0m);
    public decimal BeforeTax => Totals.Net;
    public decimal VatAmount => Totals.Tax;
    public decimal AmountDue => Totals.Total;
    public string VatLabel => SelectedInvoice?.VatRate switch
    {
        > 0m => $"VAT ({SelectedInvoice.VatRate * 100m:0.##}%)",
        0m => "Không áp dụng VAT",
        _ => "VAT"
    };
    public bool IsManager => _api.CurrentStaff?.VaiTro?.Trim() == "Quản lý";
    public VatSettingsViewModel VatEditor { get; }
    private long _vatVersion;
    private Action? _invalidateActiveDialog;

    public async Task RefreshVatAsync(VatSettings? settings = null)
    {
        if (settings != null)
        {
            if (settings.Version <= _vatVersion) return;
            _vatVersion = settings.Version;
            VatEditor.Receive(settings);
            if (SelectedInvoice?.VatRate != settings.Rate)
                _invalidateActiveDialog?.Invoke();
            NotificationMessage = settings.Enabled
                ? $"VAT đã đổi thành {settings.RatePercent:0.##}%. Hãy kiểm tra tổng tiền."
                : "Đã tắt VAT. Hãy kiểm tra tổng tiền.";
        }
        else if (VatEditor.IsOpen)
            await VatEditor.LoadAsync();

        await LoadInvoicesAsync(null);
    }
    public RelayCommand TogglePromosCommand { get; }
    public RelayCommand ApplyPromoCommand { get; }
    public RelayCommand ToggleHighlightCommand { get; }

    private static PromotionQuote? GetQuote(InvoiceItemModel bill, IReadOnlyList<PromotionDto> codes)
    {
        var quote = PromotionQuote.Calculate(bill.TongTienHang, bill.BillItems, codes);
        return quote != null && quote.Savings < bill.TongTienHang + bill.PhuThu ? quote : null;
    }

    private Offer BuildOffer(InvoiceItemModel bill, PromotionDto promo, PromotionQuote alone)
    {
        if (_quote == null) return new(promo, alone, false, null);
        if (_selectedCodes.Contains(promo)) return new(promo, _quote, true, null);
        if (promo.HasDiscount() && _quote.DiscountPromo != null)
            return new(promo, alone, false, "Đã chọn mã giảm tiền");
        if (promo.HasGift() && _quote.GiftPromo != null)
            return new(promo, alone, false, "Đã chọn mã tặng món");
        var combined = GetQuote(bill, [.. _selectedCodes, promo]);
        return combined == null ? new(promo, alone, false, "Không thể kết hợp với mã đã chọn")
            : new(promo, combined, false, null);
    }

    private void DisplaySelection(IReadOnlyList<PromotionDto> codes, PromotionQuote? quote)
    {
        _selectedCodes = codes;
        _quote = quote;
        SelectedBillItems.Clear();
        Offers = [];
        if (SelectedInvoice is { } bill)
        {
            foreach (var item in bill.BillItems)
            {
                int free = quote?.FreeUnits.GetValueOrDefault(item.ChiTietID) ?? 0;
                if (free == 0) SelectedBillItems.Add(item);
                else if (free < item.SoLuong) SelectedBillItems.Add(item.WithQuantity(item.SoLuong - free));
            }
            var offers = _catalog.Select(c => BuildOffer(bill, c.Promo, c.Alone))
                .OrderByDescending(o => o.CanApply).ThenByDescending(o => o.Quote.Savings)
                .ThenByDescending(o => o.Promo.HasGift()).ThenBy(o => o.Code, StringComparer.Ordinal).ToList();
            if (offers.Count > 0 && offers[0].CanApply && offers[0].Quote.Savings > (quote?.Savings ?? 0))
                offers[0] = offers[0] with { IsBest = true };
            Offers = offers;
        }
        foreach (var property in new[] { nameof(Offers), nameof(Highlights), nameof(HasOffers), nameof(CanAddPromo),
            nameof(AppliedGift), nameof(HasGift), nameof(GiftCredit), nameof(HasGiftCredit),
            nameof(GiftLabel), nameof(DiscountLabel), nameof(Subtotal), nameof(FoodSubtotal), nameof(PackagingFee), nameof(HasPackagingFee), nameof(Discount), nameof(BeforeTax), nameof(VatLabel), nameof(VatAmount), nameof(AmountDue) })
            OnPropertyChanged(property);
    }

    private void ChooseOffer(Offer? offer, bool remove = false)
    {
        if (!CanEditPayment || SelectedInvoice is not { HoaDonID: > 0 } bill) return;
        if (offer == null || !Offers.Contains(offer))
        {
            PromoMessage = "Mã không hợp lệ hoặc không đủ điều kiện.";
            return;
        }
        if (remove ? !offer.Applied : !offer.CanApply)
        {
            PromoMessage = offer.BlockReason ?? "Mã đã được áp dụng.";
            return;
        }
        var codes = _selectedCodes.ToList();
        if (remove) codes.Remove(offer.Promo);
        else codes.Add(offer.Promo);
        var quote = GetQuote(bill, codes);
        if (codes.Count > 0 && quote == null)
        {
            PromoMessage = "Không thể kết hợp các mã này.";
            return;
        }
        if (quote != null) _selections[bill.HoaDonID] = quote;
        else _selections.Remove(bill.HoaDonID);
        PromoMessage = "";
        PromoInput = "";
        DisplaySelection(codes, quote);
        if (CanAddPromo) ShowPromos = true;
    }

    // Cập nhật quà còn đủ hàng mà không đặt lại số tiền khách đưa hay mã đang gõ.
    public async Task RefreshOffersAsync()
    {
        if (SelectedInvoice is not { HoaDonID: > 0, BillItems.Count: > 0 } bill) return;
        if (IsLoadingBillItems || CompletePaymentCommand.IsExecuting)
        {
            _reloadOffers = true;
            return;
        }
        IsLoadingBillItems = true;
        try
        {
            await LoadOffersAsync(bill);
        }
        finally
        {
            if (ReferenceEquals(SelectedInvoice, bill)) IsLoadingBillItems = false;
        }
    }

    private async Task LoadOffersAsync(InvoiceItemModel bill)
    {
        do
        {
            _reloadOffers = false;
            await LoadOffersCoreAsync(bill);
        } while (_reloadOffers && ReferenceEquals(SelectedInvoice, bill));
    }

    private async Task LoadOffersCoreAsync(InvoiceItemModel bill)
    {
        try
        {
            var codes = await _api.GetPromotionsAsync();
            if (!ReferenceEquals(SelectedInvoice, bill)) return;
            _catalog.Clear();
            PromoMessage = "";
            foreach (var promo in codes)
                if (bill.GiamGia == 0 && GetQuote(bill, [promo]) is { } quote)
                    _catalog.Add((promo, quote));

            if (_selections.TryGetValue(bill.HoaDonID, out var previous))
            {
                var selected = _catalog.Select(c => c.Promo).Where(p => p.MaKM == previous.DiscountPromo?.MaKM ||
                    p.MaKM == previous.GiftPromo?.MaKM).ToList();
                var current = GetQuote(bill, selected);
                if (current != null && current.DiscountPromo?.MaKM == previous.DiscountPromo?.MaKM &&
                    current.GiftPromo?.MaKM == previous.GiftPromo?.MaKM && current.Discount == previous.Discount &&
                    current.GiftCredit == previous.GiftCredit && current.GiftSummary() == previous.GiftSummary())
                {
                    DisplaySelection(selected, current);
                    return;
                }
                _selections.Remove(bill.HoaDonID);
                PromoMessage = "Ưu đãi đã thay đổi. Vui lòng chọn lại mã.";
            }
            else if (_catalog.Count == 0) PromoMessage = "Không có mã đủ điều kiện.";
            DisplaySelection([], null);
        }
        catch
        {
            if (!ReferenceEquals(SelectedInvoice, bill)) return;
            _selections.Remove(bill.HoaDonID);
            _catalog.Clear();
            DisplaySelection([], null);
            PromoMessage = "Không tải được ưu đãi. Chưa áp mã khuyến mãi.";
        }
    }

    public bool IsLoading
    {
        get => _isLoading;
        private set
        {
            if (SetBusy(ref _isLoading, value)) OnPropertyChanged(nameof(CanEditPayment));
        }
    }

    public bool IsLoadingBillItems
    {
        get => _isLoadingBillItems;
        private set
        {
            if (SetBusy(ref _isLoadingBillItems, value)) OnPropertyChanged(nameof(CanEditPayment));
        }
    }

    public bool CanEditPayment => !IsLoading && !IsLoadingBillItems && !CompletePaymentCommand.IsExecuting;

    public ObservableCollection<InvoiceItemModel> PendingInvoices { get; } = [];
    public ObservableCollection<OrderDetailItem> SelectedBillItems { get; } = [];

    public InvoiceItemModel? SelectedInvoice
    {
        get => _selectedInvoice;
        set
        {
            if (SetProperty(ref _selectedInvoice, value))
            {
                OnPropertyChanged(nameof(IsTakeaway));
                _catalog.Clear();
                ShowPromos = false;
                PromoInput = "";
                PromoMessage = "";
                DisplaySelection([], null);
                _ = LoadBillItemsAsync(value);
            }
        }
    }

    public string PaymentMethod
    {
        get => _paymentMethod;
        set => SetProperty(ref _paymentMethod, value);
    }

    public string NotificationMessage
    {
        get => _notificationMessage;
        set => SetProperty(ref _notificationMessage, value);
    }

    public RelayCommand SelectMethodCommand { get; }
    public AsyncRelayCommand CompletePaymentCommand { get; }
    public RelayCommand BackToTablesCommand { get; }

    public PaymentViewModel(IApiService api, Action<string, object?> navigate, TableItem? preselectedTable = null, int? takeawayId = null)
    {
        _api = api;
        _navigate = navigate;
        VatEditor = new(api, settings => RefreshVatAsync(settings));

        TogglePromosCommand = new RelayCommand(() => ShowPromos = !ShowPromos);
        ToggleHighlightCommand = new RelayCommand(p =>
        {
            if (p is Offer offer) ChooseOffer(offer, remove: offer.Applied);
        });
        ApplyPromoCommand = new RelayCommand(p => ChooseOffer(p as Offer ?? Offers.FirstOrDefault(o =>
            o.Code.Equals(PromoInput.Trim(), StringComparison.OrdinalIgnoreCase))));
        SelectMethodCommand = new RelayCommand(p => { if (p is string m) PaymentMethod = m; });
        FromTakeaway = takeawayId.HasValue;
        BackToTablesCommand = new RelayCommand(() => _navigate("tables", takeawayId.HasValue ? "takeaway" : null));
        CompletePaymentCommand = new AsyncRelayCommand(CompletePaymentAsync, () => CanEditPayment);
        CompletePaymentCommand.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName != nameof(AsyncRelayCommand.IsExecuting)) return;
            OnPropertyChanged(nameof(CanEditPayment));
            if (!CompletePaymentCommand.IsExecuting && _reloadInvoices && _api.IsServerConnected)
                _ = LoadInvoicesAsync(null);
            else if (!CompletePaymentCommand.IsExecuting && _reloadOffers)
                _ = RefreshOffersAsync();
        };

        _ = LoadInvoicesAsync(preselectedTable, takeawayId);
    }

    private Task CompletePaymentAsync()
    {
        if (IsLoading || IsLoadingBillItems) return Task.CompletedTask;

        var invoice = SelectedInvoice;
        if (invoice == null)
        {
            NotificationMessage = "Hãy chọn hóa đơn.";
            return Task.CompletedTask;
        }

        if (invoice.HoaDonID > 0 && invoice.BillItems.Count == 0)
        {
            NotificationMessage = "Hóa đơn chưa có món ăn nào. Vui lòng gọi món hoặc hủy phiên bàn.";
            return Task.CompletedTask;
        }

        if (invoice.HoaDonID > 0 && invoice.VatRate == null)
        {
            NotificationMessage = "Chưa tải được thuế suất. Vui lòng mở lại hóa đơn.";
            return Task.CompletedTask;
        }

        CheckoutRequest BuildRequest(decimal cashGiven, string? transactionRef) => new(
            invoice.HoaDonID,
            PaymentMethod,
            cashGiven,
            invoice.PhuThu,
            Discount,
            VatRate: invoice.VatRate,
            MaKM: (_quote?.DiscountPromo ?? _quote?.GiftPromo)?.MaKM,
            TongDuKien: AmountDue,
            MaKMTang: _selectedCodes.Count == 2 ? _quote?.GiftPromo?.MaKM : null,
            MaGiaoDich: transactionRef);

        bool isDemo = invoice.HoaDonID <= 0;
        var owner = System.Windows.Application.Current.MainWindow;

        // Bước 1: Xuất / In phiếu tạm tính cho khách kiểm tra trước khi thu tiền
        var previewSnapshot = new InvoiceItemModel
        {
            HoaDonID = invoice.HoaDonID,
            BanID = invoice.BanID,
            MaHD = invoice.MaHD,
            TenBan = invoice.TenBan,
            NgayLap = invoice.NgayLap,
            NhanVienLap = invoice.NhanVienLap,
            TenThuNgan = _api.CurrentStaff?.HoTen ?? invoice.TenThuNgan,
            TongTienHang = Subtotal,
            VatRate = invoice.VatRate,
            ThueVAT = VatAmount,
            GiamGia = Discount,
            PhuThu = invoice.PhuThu,
            TongTien = AmountDue,
            PhuongThuc = PaymentMethod,
            TrangThai = "Chờ thanh toán",
            BillItems = SelectedBillItems.ToList()
        };
        if (!string.IsNullOrWhiteSpace(AppliedGift))
        {
            previewSnapshot.BillItems.Add(new OrderDetailItem
            {
                TenMon = AppliedGift,
                SoLuong = 1,
                DonGia = 0,
                GhiChu = $"Quà tặng · {_quote?.GiftPromo?.MaKM}"
            });
        }

        var preCheckPreview = new RestaurantModern.Dialogs.InvoicePreview(
            previewSnapshot,
            _ => Task.FromResult<InvoiceItemModel?>(previewSnapshot),
            isPrePaymentCheck: true);
        if (owner != null && owner.IsVisible) preCheckPreview.Owner = owner;
        if (preCheckPreview.ShowDialog() != true)
            return Task.CompletedTask;

        // Bước 2: Sau khi khách kiểm tra bill xong mới thu tiền / chờ chuyển khoản và chốt đơn
        bool isTransfer = PaymentMethod.Contains("Chuyển khoản", StringComparison.OrdinalIgnoreCase);

        if (isTransfer)
        {
            var transferDlg = new RestaurantModern.Dialogs.TransferPaymentDialog(
                invoice,
                BuildRequest(0m, null),
                isDemo,
                txRef => SavePaymentAsync(invoice, BuildRequest(0m, txRef), isDemo),
                AppliedGift,
                VatAmount);
            if (owner != null && owner.IsVisible) transferDlg.Owner = owner;
            _invalidateActiveDialog = transferDlg.InvalidateVat;
            try { transferDlg.ShowDialog(); }
            finally { _invalidateActiveDialog = null; }
        }
        else
        {
            var confirmDlg = new RestaurantModern.Dialogs.PaymentConfirmDialog(
                invoice,
                SelectedBillItems,
                BuildRequest(0m, null),
                isDemo,
                cashGiven => SavePaymentAsync(invoice, BuildRequest(cashGiven, null), isDemo),
                AppliedGift,
                VatAmount);
            if (owner != null && owner.IsVisible) confirmDlg.Owner = owner;
            _invalidateActiveDialog = confirmDlg.InvalidateVat;
            try { confirmDlg.ShowDialog(); }
            finally { _invalidateActiveDialog = null; }
        }

        if (FromTakeaway && !isDemo && invoice.BanID == 0 && invoice.TrangThai == "Đã thanh toán")
        {
            _reloadInvoices = false;
            _navigate("tables", invoice);
        }
        return Task.CompletedTask;
    }

    private async Task<bool> SavePaymentAsync(InvoiceItemModel invoice, RestaurantShared.DTOs.CheckoutRequest request, bool isDemo)
    {
        string successMessage;
        if (isDemo)
        {
            successMessage = $"Đã xác nhận thanh toán ngoại tuyến cho {invoice.TenBan}.";
        }
        else
        {
            try
            {
                var result = await _api.CheckoutAsync(request);
                if (!result.IsSuccess)
                {
                    _reloadInvoices = _api.IsServerConnected;
                    NotificationMessage = result.Message ?? "Thanh toán thất bại.";
                    System.Windows.MessageBox.Show(NotificationMessage, "Thanh toán thất bại", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Warning);
                    return false;
                }

                invoice.TenThuNgan = result.Bill?.TenThuNgan;
                invoice.TongTienHang = result.Bill?.TongTienHang ?? Subtotal;
                invoice.ThueVAT = result.Bill?.ThueVAT ?? VatAmount;
                invoice.GiamGia = result.Bill?.GiamGia ?? Discount;
                invoice.TongTien = result.Bill?.TongThanhToan ?? AmountDue;
                invoice.NgayLap = result.Bill?.ThoiGianRa ?? DateTime.Now;
                // Tải lại khi hộp thoại đóng, kể cả khi chưa nhận được thông báo SignalR.
                _reloadInvoices = true;
                successMessage = invoice.BanID == 0
                    ? $"Đã thu tiền đơn mang về {invoice.MaHD}. Kiểm tra trạng thái trước khi giao món."
                    : $"Đã thanh toán thành công {invoice.MaHD} ({invoice.TenBan}). Trạng thái bàn chuyển sang Chờ Dọn.";
            }
            catch (Exception)
            {
                NotificationMessage = "Chưa xác định được kết quả thanh toán. Hãy kiểm tra hóa đơn trước khi thử lại.";
                System.Windows.MessageBox.Show(NotificationMessage, "Lỗi thanh toán", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Warning);
                return false;
            }
        }

        invoice.PhuongThuc = request.PhuongThucThanhToan;
        invoice.TrangThai = "Đã thanh toán";
        _selections.Remove(invoice.HoaDonID);
        PendingInvoices.Remove(invoice);
        SelectedInvoice = isDemo ? PendingInvoices.FirstOrDefault() : null;
        NotificationMessage = successMessage;
        return true;
    }

    public async Task LoadInvoicesAsync(TableItem? preselectedTable, int? takeawayId = null)
    {
        if (IsLoading || CompletePaymentCommand.IsExecuting)
        {
            _reloadInvoices = true;
            return;
        }

        _reloadInvoices = false;
        IsLoading = true;
        try
        {
            var bills = (await _api.GetBillsAsync()).ToList();
            if (!_api.IsServerConnected && _api.IsLoggedIn)
            {
                NotificationMessage = "Không tải được danh sách hóa đơn chờ thanh toán. Vui lòng kiểm tra kết nối.";
                return;
            }

            var previousId = SelectedInvoice?.HoaDonID;
            var previousCode = PromoInput;
            if (_api.IsServerConnected)
            {
                var openIds = bills.Where(b => b.TrangThai.Trim() == "Chưa thanh toán").Select(b => b.HoaDonID).ToHashSet();
                foreach (var id in _selections.Keys.Where(id => !openIds.Contains(id)).ToArray())
                    _selections.Remove(id);
            }
            PendingInvoices.Clear();
            if (_api.IsServerConnected)
            {
                var pending = bills.Where(b => string.Equals(b.TrangThai?.Trim(), "Chưa thanh toán", StringComparison.OrdinalIgnoreCase));
                foreach (var b in pending)
                {
                    PendingInvoices.Add(new InvoiceItemModel
                    {
                        HoaDonID = b.HoaDonID,
                        BanID = b.BanID,
                        MaHD = b.MaHoaDon,
                        TenBan = b.BanID == 0 ? "Mang về" : b.TenBan ?? $"Bàn {b.BanID:D2}",
                        NgayLap = b.ThoiGianVao,
                        NhanVienLap = !string.IsNullOrWhiteSpace(b.TenNhanVien) ? b.TenNhanVien : "Phục vụ",
                        TongTienHang = b.TongTienHang,
                        VatRate = b.VatRate,
                        ThueVAT = b.ThueVAT,
                        GiamGia = b.GiamGia,
                        PhuThu = b.PhuThu,
                        TongTien = b.TongThanhToan,
                        PhuongThuc = !string.IsNullOrWhiteSpace(b.PhuongThucThanhToan) ? b.PhuongThucThanhToan : "Tiền mặt",
                        TrangThai = b.TrangThai
                    });
                }
            }
            else
            {
                foreach (var invoice in DemoInvoiceData.Create().Where(x => x.TrangThai == "Chờ thanh toán"))
                    PendingInvoices.Add(invoice);
            }

            if (takeawayId.HasValue)
            {
                SelectedInvoice = PendingInvoices.FirstOrDefault(i => i.BanID == 0 && i.HoaDonID == takeawayId);
                if (SelectedInvoice == null) NotificationMessage = "Đơn mang về này không còn chờ thanh toán.";
                return;
            }

            if (preselectedTable != null)
            {
                var match = PendingInvoices.FirstOrDefault(x =>
                    (preselectedTable.BanID > 0 && x.BanID == preselectedTable.BanID)
                    || x.TenBan.Equals(preselectedTable.TenBan, StringComparison.OrdinalIgnoreCase)
                    || (!string.IsNullOrEmpty(preselectedTable.MaBan) && x.TenBan.Contains(preselectedTable.MaBan, StringComparison.OrdinalIgnoreCase)));
                SelectedInvoice = match;
                if (match == null) NotificationMessage = "Chưa có hóa đơn chờ thanh toán cho bàn này.";
                return;
            }
            SelectedInvoice = previousId > 0
                ? PendingInvoices.FirstOrDefault(i => i.HoaDonID == previousId)
                : FromTakeaway ? null : PendingInvoices.FirstOrDefault();
            if (previousId > 0 && SelectedInvoice?.HoaDonID == previousId)
            {
                PromoInput = previousCode;
            }
        }
        catch (Exception ex)
        {
            NotificationMessage = GetRequestError(ex);
        }
        finally
        {
            IsLoading = false;
            if (_reloadInvoices && _api.IsServerConnected)
                await LoadInvoicesAsync(null);
        }
    }

    private async Task LoadBillItemsAsync(InvoiceItemModel? invoice)
    {
        SelectedBillItems.Clear();
        if (invoice == null)
        {
            IsLoadingBillItems = false;
            return;
        }

        IsLoadingBillItems = true;
        try
        {
            if (invoice.BillItems.Count == 0 && invoice.HoaDonID > 0 && _api.IsServerConnected)
            {
                var detailRes = await _api.GetBillDetailsAsync(invoice.HoaDonID);
                if (detailRes.IsSuccess && detailRes.Items != null)
                {
                    invoice.BillItems = detailRes.Items.Select(d => new OrderDetailItem
                    {
                        ChiTietID = d.ChiTietID,
                        MonID = d.MonID,
                        MaMon = d.MaMon,
                        TenMon = d.TenMon,
                        SoLuong = d.SoLuong,
                        DonGia = d.DonGia,
                        GhiChu = d.GhiChu ?? string.Empty
                    }).ToList();

                    if (detailRes.Bill != null)
                    {
                        invoice.TongTienHang = detailRes.Bill.TongTienHang;
                        invoice.VatRate = detailRes.Bill.VatRate;
                        invoice.ThueVAT = detailRes.Bill.ThueVAT;
                        invoice.GiamGia = detailRes.Bill.GiamGia;
                        invoice.PhuThu = detailRes.Bill.PhuThu;
                        invoice.TongTien = detailRes.Bill.TongThanhToan;
                    }
                }
            }
            if (!ReferenceEquals(SelectedInvoice, invoice)) return;
            DisplaySelection([], null);
            if (invoice.HoaDonID > 0 && invoice.BillItems.Count > 0)
                await LoadOffersAsync(invoice);
        }
        catch (Exception ex)
        {
            if (ReferenceEquals(SelectedInvoice, invoice))
                NotificationMessage = GetRequestError(ex);
        }
        finally
        {
            if (ReferenceEquals(SelectedInvoice, invoice))
                IsLoadingBillItems = false;
        }
    }
}
