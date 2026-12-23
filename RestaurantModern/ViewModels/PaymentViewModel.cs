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
    private string _cashInput = string.Empty;
    private decimal _customerCash;
    private decimal _changeAmount;
    private string _notificationMessage = string.Empty;
    private bool _isLoading;
    private bool _isLoadingBillItems;
    private bool _reloadInvoices;

    public sealed record Offer(string Code, decimal Discount, decimal Minimum, bool IsBest = false)
    {
        public string Description => $"{Code} · Giảm {Discount:N0} đ";
        public string Condition => (IsBest ? "Tốt nhất · " : "") + $"Đơn từ {Minimum:N0} đ";
    }

    private readonly Dictionary<int, Offer> _selections = [];
    private Offer? _applied;
    private string _promoInput = "";
    private string _promoMessage = "";
    private bool _showPromos;
    public IReadOnlyList<Offer> Offers { get; private set; } = [];
    public Offer? Suggested => _applied ?? Offers.FirstOrDefault();
    public bool HasOffers => Suggested != null;
    public string OfferLabel => _applied == null ? "Gợi ý giảm nhiều nhất" : "Đã áp dụng";
    public string ApplyLabel => _applied == null ? "Áp mã" : "Gỡ mã";
    public bool ShowPromos { get => _showPromos; set => SetProperty(ref _showPromos, value); }
    public string PromoInput { get => _promoInput; set => SetProperty(ref _promoInput, value); }
    public string PromoMessage { get => _promoMessage; private set => SetProperty(ref _promoMessage, value); }
    public decimal Subtotal => SelectedInvoice switch
    {
        null => 0,
        { HoaDonID: <= 0 } demo => demo.TongTien + demo.GiamGia,
        var bill => bill.TongTienHang + bill.PhuThu
    };
    public decimal Discount => _applied?.Discount ?? SelectedInvoice?.GiamGia ?? 0;
    public decimal AmountDue => Math.Max(0, Subtotal - Discount);
    public RelayCommand TogglePromosCommand { get; }
    public RelayCommand ApplyPromoCommand { get; }
    public RelayCommand ToggleBestCommand { get; }

    private void UpdateOffer(Offer? offer)
    {
        _applied = offer;
        ShowPromos = false;
        PromoInput = "";
        foreach (var property in new[] { nameof(Offers), nameof(Suggested), nameof(HasOffers), nameof(OfferLabel),
            nameof(ApplyLabel), nameof(Subtotal), nameof(Discount), nameof(AmountDue) })
            OnPropertyChanged(property);
        CalculateChange();
    }

    private void ChooseOffer(Offer? offer)
    {
        if (!CanEditPayment || SelectedInvoice is not { HoaDonID: > 0 } bill) return;
        if (offer == null) _selections.Remove(bill.HoaDonID);
        else if (Offers.Contains(offer)) _selections[bill.HoaDonID] = offer;
        else return;
        PromoMessage = "";
        UpdateOffer(offer);
    }

    private async Task LoadOffersAsync(InvoiceItemModel bill)
    {
        try
        {
            var codes = await _api.GetPromotionsAsync();
            if (!ReferenceEquals(SelectedInvoice, bill)) return;
            var eligible = codes.Select(p => new Offer(p.MaKM, p.DiscountFor(bill.TongTienHang), p.DieuKienToiThieu))
                .Where(o => o.Discount > 0 && o.Discount < Subtotal && bill.GiamGia == 0)
                .OrderByDescending(o => o.Discount).ThenBy(o => o.Code, StringComparer.Ordinal).ToList();

            if (eligible.Count > 0) eligible[0] = eligible[0] with { IsBest = true };
            Offers = eligible;
            _selections.TryGetValue(bill.HoaDonID, out var previous);
            var current = Offers.FirstOrDefault(o => o.Code == previous?.Code && o.Discount == previous.Discount);
            if (previous != null && current == null)
            {
                _selections.Remove(bill.HoaDonID);
                PromoMessage = "Ưu đãi đã thay đổi. Vui lòng chọn lại mã.";
            }
            else if (Offers.Count == 0) PromoMessage = "Không có mã đủ điều kiện.";
            UpdateOffer(current);
        }
        catch
        {
            if (!ReferenceEquals(SelectedInvoice, bill)) return;
            _selections.Remove(bill.HoaDonID);
            PromoMessage = "Không tải được ưu đãi. Chưa áp mã giảm giá.";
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
                Offers = [];
                PromoMessage = "";
                UpdateOffer(null);
                _ = LoadBillItemsAsync(value);
                CashInput = string.Empty;
                CalculateChange();
            }
        }
    }

    public string PaymentMethod
    {
        get => _paymentMethod;
        set { if (SetProperty(ref _paymentMethod, value)) CalculateChange(); }
    }

    public string CashInput
    {
        get => _cashInput;
        set
        {
            if (SetProperty(ref _cashInput, value))
            {
                CustomerCash = TryParseCash(out var cash) ? cash : 0;
                CalculateChange();
            }
        }
    }

    private bool TryParseCash(out decimal cash) =>
        decimal.TryParse(CashInput.Trim(), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out cash) && cash >= 0;

    public string CashHint => SelectedInvoice == null
        ? "Chọn hóa đơn trước."
        : !TryParseCash(out var cash)
            ? "Nhập số tiền nguyên không dấu phân cách."
            : cash < AmountDue
                ? $"Còn thiếu: {AmountDue - cash:N0} đ"
                : "Số tiền khách đưa đủ.";

    public decimal CustomerCash
    {
        get => _customerCash;
        set
        {
            if (SetProperty(ref _customerCash, value)) CalculateChange();
        }
    }

    public decimal ChangeAmount
    {
        get => _changeAmount;
        set => SetProperty(ref _changeAmount, value);
    }

    public string NotificationMessage
    {
        get => _notificationMessage;
        set => SetProperty(ref _notificationMessage, value);
    }

    public RelayCommand SelectMethodCommand { get; }
    public AsyncRelayCommand CompletePaymentCommand { get; }
    public RelayCommand BackToTablesCommand { get; }

    public PaymentViewModel(IApiService api, Action<string, object?> navigate, TableItem? preselectedTable = null)
    {
        _api = api;
        _navigate = navigate;

        TogglePromosCommand = new RelayCommand(() => ShowPromos = !ShowPromos);
        ToggleBestCommand = new RelayCommand(() => ChooseOffer(_applied == null ? Suggested : null));
        ApplyPromoCommand = new RelayCommand(parameter =>
        {
            var offer = parameter as Offer ?? Offers.FirstOrDefault(o =>
                o.Code.Equals(PromoInput.Trim(), StringComparison.OrdinalIgnoreCase));
            if (offer == null) PromoMessage = "Mã không hợp lệ hoặc không đủ điều kiện.";
            else ChooseOffer(offer);
        });
        SelectMethodCommand = new RelayCommand(p => { if (p is string m) PaymentMethod = m; });
        BackToTablesCommand = new RelayCommand(() => _navigate("tables", null));
        CompletePaymentCommand = new AsyncRelayCommand(CompletePaymentAsync, () => CanEditPayment);
        CompletePaymentCommand.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName != nameof(AsyncRelayCommand.IsExecuting)) return;
            OnPropertyChanged(nameof(CanEditPayment));
            if (!CompletePaymentCommand.IsExecuting && _reloadInvoices && _api.IsServerConnected)
                _ = LoadInvoicesAsync(null);
        };

        _ = LoadInvoicesAsync(preselectedTable);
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

        if (invoice.HoaDonID > 0 && SelectedBillItems.Count == 0)
        {
            NotificationMessage = "Hóa đơn chưa có món ăn nào. Vui lòng gọi món hoặc hủy phiên bàn.";
            return Task.CompletedTask;
        }

        bool cashMethod = PaymentMethod == "Tiền mặt";
        if (cashMethod && (!TryParseCash(out var cash) || cash < AmountDue))
        {
            NotificationMessage = "Tiền khách đưa không hợp lệ hoặc chưa đủ.";
            return Task.CompletedTask;
        }

        var request = new RestaurantShared.DTOs.CheckoutRequest(
            invoice.HoaDonID, PaymentMethod, cashMethod ? CustomerCash : 0, invoice.PhuThu, Discount,
            VatRate: 0m, MaKM: _applied?.Code, TongDuKien: AmountDue);
        bool isDemo = invoice.HoaDonID <= 0;
        var confirmation = new RestaurantModern.Dialogs.PaymentConfirmDialog(
            invoice, request, ChangeAmount, isDemo,
            () => SavePaymentAsync(invoice, request, isDemo));
        var owner = System.Windows.Application.Current.MainWindow;
        if (owner != null && owner.IsVisible) confirmation.Owner = owner;
        confirmation.ShowDialog();
        return Task.CompletedTask;
    }

    private async Task SavePaymentAsync(InvoiceItemModel invoice, RestaurantShared.DTOs.CheckoutRequest request, bool isDemo)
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
                    return;
                }

                invoice.TenThuNgan = result.Bill?.TenThuNgan;
                // Tải lại khi hộp thoại đóng, kể cả khi chưa nhận được thông báo SignalR.
                _reloadInvoices = true;
                successMessage = $"Đã thanh toán thành công {invoice.MaHD} ({invoice.TenBan}). Trạng thái bàn chuyển sang Chờ Dọn.";
            }
            catch (Exception)
            {
                NotificationMessage = "Chưa xác định được kết quả thanh toán. Hãy kiểm tra hóa đơn trước khi thử lại.";
                return;
            }
        }

        invoice.PhuongThuc = request.PhuongThucThanhToan;
        invoice.TrangThai = "Đã thanh toán";
        _selections.Remove(invoice.HoaDonID);
        PendingInvoices.Remove(invoice);
        SelectedInvoice = isDemo ? PendingInvoices.FirstOrDefault() : null;
        NotificationMessage = successMessage;
    }

    public async Task LoadInvoicesAsync(TableItem? preselectedTable)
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
                        TenBan = !string.IsNullOrWhiteSpace(b.TenBan) ? b.TenBan : (b.BanID > 0 ? $"Bàn {b.BanID:D2}" : "Mang về"),
                        NgayLap = b.ThoiGianVao,
                        NhanVienLap = !string.IsNullOrWhiteSpace(b.TenNhanVien) ? b.TenNhanVien : "Phục vụ",
                        TongTienHang = b.TongTienHang,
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
            SelectedInvoice = PendingInvoices.FirstOrDefault(i => i.HoaDonID == previousId) ?? PendingInvoices.FirstOrDefault();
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
                        invoice.ThueVAT = detailRes.Bill.ThueVAT;
                        invoice.GiamGia = detailRes.Bill.GiamGia;
                        invoice.PhuThu = detailRes.Bill.PhuThu;
                        invoice.TongTien = detailRes.Bill.TongThanhToan;
                    }
                }
            }
            if (!ReferenceEquals(SelectedInvoice, invoice)) return;
            UpdateOffer(null);
            if (invoice.HoaDonID > 0 && invoice.BillItems.Count > 0)
                await LoadOffersAsync(invoice);
            if (!ReferenceEquals(SelectedInvoice, invoice)) return;
            foreach (var item in invoice.BillItems)
                SelectedBillItems.Add(item);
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

    private void CalculateChange()
    {
        OnPropertyChanged(nameof(CashHint));
        if (SelectedInvoice == null || PaymentMethod != "Tiền mặt")
        {
            ChangeAmount = 0;
            return;
        }
        ChangeAmount = Math.Max(0, CustomerCash - AmountDue);
    }
}
