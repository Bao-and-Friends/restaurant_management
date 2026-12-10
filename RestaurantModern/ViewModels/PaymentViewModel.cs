using System.Collections.ObjectModel;
using RestaurantModern.Models;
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

    public bool IsLoading
    {
        get => _isLoading;
        set => SetProperty(ref _isLoading, value);
    }

    public ObservableCollection<InvoiceItemModel> PendingInvoices { get; } = [];
    public ObservableCollection<OrderDetailItem> SelectedBillItems { get; } = [];

    public InvoiceItemModel? SelectedInvoice
    {
        get => _selectedInvoice;
        set
        {
            if (SetProperty(ref _selectedInvoice, value))
            {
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
            : cash < SelectedInvoice.TongTien
                ? $"Còn thiếu: {SelectedInvoice.TongTien - cash:N0} đ"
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
    public RelayCommand CompletePaymentCommand { get; }
    public RelayCommand BackToTablesCommand { get; }

    public PaymentViewModel(IApiService api, Action<string, object?> navigate, TableItem? preselectedTable = null)
    {
        _api = api;
        _navigate = navigate;

        SelectMethodCommand = new RelayCommand(p => { if (p is string m) PaymentMethod = m; });
        BackToTablesCommand = new RelayCommand(() => _navigate("tables", null));
        CompletePaymentCommand = new RelayCommand(async () => await CompletePaymentAsync());

        _ = LoadInvoicesAsync(preselectedTable);
    }

    private async Task CompletePaymentAsync()
    {
        if (IsLoading) return;

        var invoice = SelectedInvoice;
        if (invoice == null)
        {
            NotificationMessage = "Hãy chọn hóa đơn.";
            return;
        }

        if (invoice.HoaDonID > 0 && SelectedBillItems.Count == 0)
        {
            NotificationMessage = "Hóa đơn chưa có món ăn nào. Vui lòng gọi món hoặc hủy phiên bàn.";
            return;
        }

        bool cashMethod = PaymentMethod == "Tiền mặt";
        if (cashMethod && (!TryParseCash(out var cash) || cash < invoice.TongTien))
        {
            NotificationMessage = "Tiền khách đưa không hợp lệ hoặc chưa đủ.";
            return;
        }

        bool isOffline = !_api.IsServerConnected || invoice.HoaDonID <= 0;
        var confirmation = new RestaurantModern.Dialogs.PaymentConfirmDialog(invoice, PaymentMethod, CustomerCash, ChangeAmount, isOffline);
        var owner = System.Windows.Application.Current.MainWindow;
        if (owner != null && owner.IsVisible) confirmation.Owner = owner;
        if (confirmation.ShowDialog() != true) return;

        if (!isOffline)
        {
            IsLoading = true;
            try
            {
                var res = await _api.CheckoutAsync(new RestaurantShared.DTOs.CheckoutRequest(
                    invoice.HoaDonID,
                    PaymentMethod,
                    CustomerCash,
                    invoice.PhuThu,
                    invoice.GiamGia,
                    VatRate: 0m));

                if (!res.IsSuccess)
                {
                    NotificationMessage = res.Message ?? "Thanh toán thất bại.";
                    return;
                }

                invoice.PhuongThuc = PaymentMethod;
                invoice.TrangThai = "Đã thanh toán";
                PendingInvoices.Remove(invoice);
                SelectedInvoice = PendingInvoices.FirstOrDefault();
                NotificationMessage = $"Đã thanh toán thành công {invoice.MaHD} ({invoice.TenBan}). Trạng thái bàn chuyển sang Chờ Dọn.";
            }
            finally
            {
                IsLoading = false;
            }
            return;
        }

        invoice.PhuongThuc = PaymentMethod;
        invoice.TrangThai = "Đã thanh toán";
        PendingInvoices.Remove(invoice);
        SelectedInvoice = PendingInvoices.FirstOrDefault();
        NotificationMessage = $"Đã xác nhận thanh toán ngoại tuyến cho {invoice.TenBan}.";
    }

    public async Task LoadInvoicesAsync(TableItem? preselectedTable)
    {
        IsLoading = true;
        try
        {
            PendingInvoices.Clear();
            var bills = (await _api.GetBillsAsync()).ToList();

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
            SelectedInvoice = PendingInvoices.FirstOrDefault();
        }
        finally
        {
            IsLoading = false;
        }
    }

    private async Task LoadBillItemsAsync(InvoiceItemModel? invoice)
    {
        SelectedBillItems.Clear();
        if (invoice == null) return;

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
        foreach (var item in invoice.BillItems)
            SelectedBillItems.Add(item);
    }

    private void CalculateChange()
    {
        OnPropertyChanged(nameof(CashHint));
        if (SelectedInvoice == null || PaymentMethod != "Tiền mặt")
        {
            ChangeAmount = 0;
            return;
        }
        ChangeAmount = Math.Max(0, CustomerCash - SelectedInvoice.TongTien);
    }
}
