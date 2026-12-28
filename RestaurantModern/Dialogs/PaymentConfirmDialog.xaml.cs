using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Windows;
using RestaurantModern.Models;
using RestaurantModern.ViewModels.Common;
using RestaurantShared.DTOs;

namespace RestaurantModern.Dialogs;

public partial class PaymentConfirmDialog : Window, INotifyPropertyChanged
{
    private readonly decimal _amountDue;
    private readonly bool _isCash;
    private readonly Func<decimal, Task<bool>> _savePayment;
    private string _cashInput = string.Empty;
    private decimal _customerCash;
    private decimal _changeAmount;
    private bool _vatChanged;
    private bool _confirmed;

    public event PropertyChangedEventHandler? PropertyChanged;

    public AsyncRelayCommand ConfirmCommand { get; }
    public RelayCommand ExactCashCommand { get; }

    public string CashInput
    {
        get => _cashInput;
        set
        {
            if (_cashInput == value) return;
            _cashInput = value;
            OnPropertyChanged();
            _customerCash = TryParseCash(out var cash) ? cash : 0m;
            UpdateCashState();
        }
    }

    public string CashHint => !TryParseCash(out var cash)
        ? "Nhập số tiền nguyên không dấu phân cách."
        : cash < _amountDue
            ? $"Còn thiếu: {_amountDue - cash:N0} đ"
            : "Số tiền khách đưa đủ.";

    public decimal ChangeAmount
    {
        get => _changeAmount;
        private set
        {
            if (_changeAmount == value) return;
            _changeAmount = value;
            OnPropertyChanged();
        }
    }

    public PaymentConfirmDialog(
        InvoiceItemModel invoice,
        IEnumerable<OrderDetailItem> billItems,
        CheckoutRequest request,
        bool isDemoOffline,
        Func<decimal, Task<bool>> savePayment,
        string? gift,
        decimal vatAmount)
    {
        InitializeComponent();
        _amountDue = request.TongDuKien ?? invoice.TongTien;
        _isCash = request.PhuongThucThanhToan.Contains("Tiền mặt", StringComparison.OrdinalIgnoreCase);
        _savePayment = savePayment;

        ExactCashCommand = new RelayCommand(() => CashInput = _amountDue.ToString("0", CultureInfo.InvariantCulture));
        ConfirmCommand = new AsyncRelayCommand(ConfirmAsync, CanConfirm);

        DataContext = this;
        Closing += (_, args) => args.Cancel = ConfirmCommand.IsExecuting && !_confirmed;

        InvoiceText.Text = $"{invoice.MaHD} • {invoice.TenBan}";
        MethodText.Text = $"Phương thức: {request.PhuongThucThanhToan}";
        if (request.MaKM != null) MethodText.Text += $"\nMã {request.MaKM}";
        if (request.GiamGia > 0) MethodText.Text += $" · Giảm {request.GiamGia:N0} đ";
        if (request.MaKMTang != null) MethodText.Text += $"\nMã {request.MaKMTang}";
        if (gift != null) MethodText.Text += $"\n{gift} · 0 đ";
        if (invoice.BanID == 0 && request.PhuThu > 0)
            MethodText.Text += $"\nPhí đóng gói: {request.PhuThu:N0} đ";
        if (request.VatRate > 0)
            MethodText.Text += $"\nTiền trước thuế: {request.TongDuKien - vatAmount:N0} đ\nVAT ({request.VatRate * 100m:0.##}%): {vatAmount:N0} đ";
        else if (request.VatRate == 0)
            MethodText.Text += "\nKhông áp dụng VAT";

        BillItemsList.ItemsSource = billItems.ToList();
        AmountText.Text = $"{_amountDue:N0} đ";

        CashPanel.Visibility = _isCash ? Visibility.Visible : Visibility.Collapsed;
        if (_isCash && request.TienKhachDua > 0)
            CashInput = request.TienKhachDua.ToString("0", CultureInfo.InvariantCulture);

        if (invoice.BanID == 0 && !isDemoOffline)
            NoteText.Text = "Xác nhận đã nhận tiền. Đơn mang về vẫn chờ giao cho khách.";
        if (isDemoOffline)
            NoteText.Text = "Đang ở chế độ ngoại tuyến; thao tác chưa đồng bộ lên máy chủ.";

        Loaded += (_, _) =>
        {
            if (_isCash) CashInputBox.Focus();
        };
    }

    public void InvalidateVat()
    {
        if (ConfirmCommand.IsExecuting) return;
        _vatChanged = true;
        ConfirmCommand.RaiseCanExecuteChanged();
        AmountText.Text = "VAT đã thay đổi";
        NoteText.Text = "Hãy quay lại kiểm tra tổng tiền mới trước khi thanh toán.";
    }

    private bool TryParseCash(out decimal cash) =>
        decimal.TryParse(_cashInput.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out cash) && cash >= 0;

    private bool CanConfirm()
    {
        if (_vatChanged) return false;
        if (!_isCash) return true;
        return TryParseCash(out var cash) && cash >= _amountDue;
    }

    private void UpdateCashState()
    {
        OnPropertyChanged(nameof(CashHint));
        ChangeAmount = TryParseCash(out var cash) ? Math.Max(0, cash - _amountDue) : 0m;
        ConfirmCommand.RaiseCanExecuteChanged();
    }

    private async Task ConfirmAsync()
    {
        if (!CanConfirm()) return;
        bool saved = await _savePayment(_isCash ? _customerCash : 0m);
        if (!saved) return;
        _confirmed = true;
        DialogResult = true;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
