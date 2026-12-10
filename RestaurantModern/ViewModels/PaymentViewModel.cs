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

    public ObservableCollection<InvoiceItemModel> PendingInvoices { get; } = [];
    public ObservableCollection<OrderDetailItem> SelectedBillItems { get; } = [];

    public InvoiceItemModel? SelectedInvoice
    {
        get => _selectedInvoice;
        set
        {
            if (SetProperty(ref _selectedInvoice, value))
            {
                LoadBillItems();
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

    private bool TryParseCash(out decimal cash) => decimal.TryParse(CashInput.Trim(), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out cash) && cash >= 0;
    public string CashHint => SelectedInvoice == null ? "Chọn hóa đơn trước." : !TryParseCash(out var cash) ? "Nhập số tiền nguyên không dấu phân cách." : cash < SelectedInvoice.TongTien ? $"Còn thiếu: {SelectedInvoice.TongTien - cash:N0} đ" : "Số tiền khách đưa đủ.";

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
        CompletePaymentCommand = new RelayCommand(() =>
        {
            var invoice = SelectedInvoice;
            if (invoice == null) { NotificationMessage = "Hãy chọn hóa đơn."; return; }
            bool cashMethod = PaymentMethod == "Tiền mặt";
            if (cashMethod && (!TryParseCash(out var cash) || cash < invoice.TongTien))
            { NotificationMessage = "Tiền khách đưa không hợp lệ hoặc chưa đủ."; return; }
            var confirmation = new RestaurantModern.Dialogs.PaymentConfirmDialog(invoice, PaymentMethod, CustomerCash, ChangeAmount);
            var owner = System.Windows.Application.Current.MainWindow;
            if (owner != null && owner.IsVisible) confirmation.Owner = owner;
            if (confirmation.ShowDialog() != true) return;
            // Demo state only. Replace with checkout API when available.
            invoice.PhuongThuc = PaymentMethod;
            invoice.TrangThai = "Đã thanh toán";
            PendingInvoices.Remove(invoice);
            SelectedInvoice = PendingInvoices.FirstOrDefault();
            NotificationMessage = $"Đã xác nhận thanh toán DEMO cho {invoice.TenBan}. Chưa lưu server.";
        });

        LoadInvoices(preselectedTable);
    }

    private void LoadInvoices(TableItem? preselectedTable)
    {
        PendingInvoices.Clear();
        foreach (var invoice in DemoInvoiceData.Create().Where(x => x.TrangThai == "Chờ thanh toán"))
            PendingInvoices.Add(invoice);

        if (preselectedTable != null)
        {
            var match = PendingInvoices.FirstOrDefault(x => x.TenBan == preselectedTable.TenBan);
            SelectedInvoice = match;
            if (match == null) NotificationMessage = "Chưa có hóa đơn demo tương ứng với bàn này.";
            return;
        }
        SelectedInvoice = PendingInvoices.FirstOrDefault();
    }

    private void LoadBillItems()
    {
        SelectedBillItems.Clear();
        if (SelectedInvoice != null)
        {
            foreach (var item in SelectedInvoice.BillItems) SelectedBillItems.Add(item);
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
        ChangeAmount = Math.Max(0, CustomerCash - SelectedInvoice.TongTien);
    }
}