using System.Collections.ObjectModel;
using RestaurantModern.Dialogs;
using RestaurantModern.Models;
using RestaurantModern.Services;
using RestaurantModern.ViewModels.Common;
using RestaurantShared.Models.SQLData;

namespace RestaurantModern.ViewModels;

public class InvoiceViewModel : ViewModelBase
{
    private readonly IApiService _api;
    private readonly OrderInboxViewModel _inbox;
    private readonly Action<string, object?> _navigate;
    private readonly List<InvoiceItemModel> _allInvoices = [];

    private string _selectedFilter = "Tất cả";
    private string _searchText = string.Empty;
    private InvoiceItemModel? _selectedInvoice;
    private bool _isLoading;
    private bool _reloadInvoices;
    private InvoicePreview? _preview;

    public bool IsLoading
    {
        get => _isLoading;
        set => SetBusy(ref _isLoading, value);
    }

    public ObservableCollection<InvoiceItemModel> FilteredInvoices { get; } = [];

    public string SelectedFilter
    {
        get => _selectedFilter;
        set { if (SetProperty(ref _selectedFilter, value)) ApplyFilters(); }
    }

    public string SearchText
    {
        get => _searchText;
        set { if (SetProperty(ref _searchText, value)) ApplyFilters(); }
    }

    public InvoiceItemModel? SelectedInvoice
    {
        get => _selectedInvoice;
        set => SetProperty(ref _selectedInvoice, value);
    }

    public RelayCommand FilterCommand { get; }
    public AsyncRelayCommand RefreshCommand { get; }
    public RelayCommand OpenTablesCommand { get; }
    public AsyncRelayCommand ViewDetailCommand { get; }

    public InvoiceViewModel(IApiService api, Action<string, object?> navigate, OrderInboxViewModel inbox)
    {
        _api = api;
        _inbox = inbox;
        _navigate = navigate;

        FilterCommand = new RelayCommand(p => { if (p is string f) SelectedFilter = f; });
        RefreshCommand = new AsyncRelayCommand(async () => await LoadInvoicesAsync(), () => !IsLoading);
        OpenTablesCommand = new RelayCommand(() => _navigate("tables", null));
        ViewDetailCommand = new AsyncRelayCommand(ViewDetailAsync, _ => !IsLoading);

        _ = LoadInvoicesAsync();
    }

    private static InvoiceItemModel FromBill(BillDATA b) => new()
    {
        HoaDonID = b.HoaDonID,
        BanID = b.BanID,
        MaHD = b.MaHoaDon,
        TenBan = !string.IsNullOrWhiteSpace(b.TenBan) ? b.TenBan : (b.BanID > 0 ? $"Bàn {b.BanID:D2}" : "Mang về"),
        NgayLap = b.ThoiGianRa ?? b.ThoiGianVao,
        NhanVienLap = !string.IsNullOrWhiteSpace(b.TenNhanVien) ? b.TenNhanVien : "Nhân viên",
        TenThuNgan = b.TenThuNgan,
        TongTienHang = b.TongTienHang,
        VatRate = b.VatRate,
        ThueVAT = b.ThueVAT,
        GiamGia = b.GiamGia,
        PhuThu = b.PhuThu,
        TongTien = b.TongThanhToan,
        PhuongThuc = !string.IsNullOrWhiteSpace(b.PhuongThucThanhToan) ? b.PhuongThucThanhToan : (b.TrangThai == "Đã thanh toán" ? "Tiền mặt" : "Chưa thanh toán"),
        TrangThai = b.TrangThai
    };

    private async Task<InvoiceItemModel?> GetDetailAsync(int hoaDonId)
    {
        var result = await _api.GetBillDetailsAsync(hoaDonId);
        // Nếu danh sách đã nhận checkout trong lúc đọc chi tiết, bỏ phản hồi cũ.
        if (result.IsSuccess && result.Bill?.TrangThai != "Đã thanh toán"
            && _allInvoices.Any(x => x.HoaDonID == hoaDonId && x.TrangThai == "Đã thanh toán"))
            result = await _api.GetBillDetailsAsync(hoaDonId);

        if (!result.IsSuccess || result.Bill?.HoaDonID != hoaDonId || result.Items == null)
        {
            System.Windows.MessageBox.Show(result.Message ?? "Không thể tải chi tiết hóa đơn.", "Hóa đơn");
            return null;
        }

        var invoice = FromBill(result.Bill);
        invoice.BillItems = result.Items.Select(d => new OrderDetailItem
        {
            ChiTietID = d.ChiTietID,
            MonID = d.MonID,
            MaMon = d.MaMon,
            TenMon = d.TenMon,
            SoLuong = d.SoLuong,
            DonGia = d.DonGia,
            GhiChu = d.GhiChu ?? string.Empty
        }).ToList();

        // Đồng bộ cả khi máy này bỏ lỡ thông báo checkout.
        var index = _allInvoices.FindIndex(x => x.HoaDonID == hoaDonId);
        if (index >= 0 && PaymentChanged(_allInvoices[index], invoice))
        {
            _allInvoices[index] = invoice;
            ApplyFilters();
        }
        return invoice;
    }

    private static bool PaymentChanged(InvoiceItemModel previous, InvoiceItemModel current) =>
        previous.TrangThai != current.TrangThai || previous.TenThuNgan != current.TenThuNgan ||
        previous.ThueVAT != current.ThueVAT || previous.TongTien != current.TongTien;

    private async Task ViewDetailAsync(object? parameter)
    {
        if (parameter is not InvoiceItemModel row) return;

        var noticeId = _inbox.UnreadNoticeId(row.HoaDonID);
        var invoice = row.HoaDonID > 0 ? await GetDetailAsync(row.HoaDonID) : row;
        if (invoice == null) return;

        var dialog = new InvoicePreview(invoice, GetDetailAsync);
        if (noticeId is int id)
            dialog.ContentRendered += async (_, _) => await _inbox.MarkReadAsync(id);
        var owner = System.Windows.Application.Current.MainWindow;
        if (owner != null && owner.IsVisible) dialog.Owner = owner;
        _preview = dialog;
        try { dialog.ShowDialog(); }
        finally { _preview = null; }
    }

    public async Task LoadInvoicesAsync()
    {
        if (IsLoading)
        {
            // Checkout qua SignalR có thể đến khi GET trước đó chưa hoàn tất.
            _reloadInvoices = true;
            return;
        }

        IsLoading = true;
        try
        {
            do
            {
                _reloadInvoices = false;
                var bills = await _api.GetBillsAsync();
                if (_reloadInvoices) continue;

                if (!_api.IsServerConnected && _api.IsLoggedIn)
                    return;

                _allInvoices.Clear();
                if (_api.IsServerConnected)
                    _allInvoices.AddRange(bills.Select(FromBill));
                else
                    _allInvoices.AddRange(DemoInvoiceData.Create());

                ApplyFilters();

                if (_preview is { Invoice.HoaDonID: > 0 } preview)
                {
                    var current = preview.Invoice;
                    var row = _allInvoices.Find(x => x.HoaDonID == current.HoaDonID);
                    if (row != null && PaymentChanged(current, row))
                        await preview.RefreshAsync();
                }
            } while (_reloadInvoices);
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(GetRequestError(ex), "Hóa đơn");
        }
        finally
        {
            IsLoading = false;
        }
    }

    private void ApplyFilters()
    {
        FilteredInvoices.Clear();
        var q = _allInvoices.AsEnumerable();
        if (SelectedFilter != "Tất cả")
        {
            if (SelectedFilter.Equals("Chờ thanh toán", StringComparison.OrdinalIgnoreCase))
            {
                q = q.Where(x => x.TrangThai.Equals("Chờ thanh toán", StringComparison.OrdinalIgnoreCase)
                              || x.TrangThai.Equals("Chưa thanh toán", StringComparison.OrdinalIgnoreCase));
            }
            else
            {
                q = q.Where(x => x.TrangThai.Equals(SelectedFilter, StringComparison.OrdinalIgnoreCase));
            }
        }
        var search = new SearchQuery(SearchText);
        if (!search.IsEmpty)
            q = q.Where(x => search.Matches(x.MaHD) || search.Matches(x.TenBan));

        foreach (var item in q) FilteredInvoices.Add(item);
    }
}
