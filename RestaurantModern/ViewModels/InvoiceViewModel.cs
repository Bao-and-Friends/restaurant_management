using System.Collections.ObjectModel;
using RestaurantModern.Models;
using RestaurantModern.Services;
using RestaurantModern.ViewModels.Common;

namespace RestaurantModern.ViewModels;

public class InvoiceViewModel : ViewModelBase
{
    private readonly IApiService _api;
    private readonly Action<string, object?> _navigate;
    private readonly List<InvoiceItemModel> _allInvoices = [];

    private string _selectedFilter = "Tất cả";
    private string _searchText = string.Empty;
    private InvoiceItemModel? _selectedInvoice;
    private bool _isLoading;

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

    public InvoiceViewModel(IApiService api, Action<string, object?> navigate)
    {
        _api = api;
        _navigate = navigate;

        FilterCommand = new RelayCommand(p => { if (p is string f) SelectedFilter = f; });
        RefreshCommand = new AsyncRelayCommand(async () => await LoadInvoicesAsync(), () => !IsLoading);
        OpenTablesCommand = new RelayCommand(() => _navigate("tables", null));
        ViewDetailCommand = new AsyncRelayCommand(async p =>
        {
            if (p is InvoiceItemModel inv)
            {
                if (inv.BillItems.Count == 0 && inv.HoaDonID > 0 && _api.IsServerConnected)
                {
                    var detailRes = await _api.GetBillDetailsAsync(inv.HoaDonID);
                    if (detailRes.IsSuccess && detailRes.Items != null)
                    {
                        inv.BillItems = detailRes.Items.Select(d => new OrderDetailItem
                        {
                            ChiTietID = d.ChiTietID,
                            MonID = d.MonID,
                            MaMon = d.MaMon,
                            TenMon = d.TenMon,
                            SoLuong = d.SoLuong,
                            DonGia = d.DonGia,
                            GhiChu = d.GhiChu ?? string.Empty
                        }).ToList();
                    }
                }

                var dialog = new RestaurantModern.Dialogs.InvoicePreview(inv);
                var owner = System.Windows.Application.Current.MainWindow;
                if (owner != null && owner.IsVisible) dialog.Owner = owner;
                dialog.ShowDialog();
            }
        }, _ => !IsLoading);

        _ = LoadInvoicesAsync();
    }

    public async Task LoadInvoicesAsync()
    {
        if (IsLoading) return;

        IsLoading = true;
        try
        {
            var bills = (await _api.GetBillsAsync()).ToList();
            _allInvoices.Clear();

            if (_api.IsServerConnected)
            {
                foreach (var b in bills)
                {
                    _allInvoices.Add(new InvoiceItemModel
                    {
                        HoaDonID = b.HoaDonID,
                        BanID = b.BanID,
                        MaHD = b.MaHoaDon,
                        TenBan = !string.IsNullOrWhiteSpace(b.TenBan) ? b.TenBan : (b.BanID > 0 ? $"Bàn {b.BanID:D2}" : "Mang về"),
                        NgayLap = b.ThoiGianRa ?? b.ThoiGianVao,
                        NhanVienLap = !string.IsNullOrWhiteSpace(b.TenNhanVien) ? b.TenNhanVien : "Nhân viên",
                        TongTienHang = b.TongTienHang,
                        ThueVAT = b.ThueVAT,
                        GiamGia = b.GiamGia,
                        PhuThu = b.PhuThu,
                        TongTien = b.TongThanhToan,
                        PhuongThuc = !string.IsNullOrWhiteSpace(b.PhuongThucThanhToan) ? b.PhuongThucThanhToan : (b.TrangThai == "Đã thanh toán" ? "Tiền mặt" : "Chưa thanh toán"),
                        TrangThai = b.TrangThai
                    });
                }
            }
            else
            {
                _allInvoices.AddRange(DemoInvoiceData.Create());
            }

            ApplyFilters();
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
        if (!string.IsNullOrWhiteSpace(SearchText))
            q = q.Where(x => x.MaHD.Contains(SearchText, StringComparison.OrdinalIgnoreCase) || x.TenBan.Contains(SearchText, StringComparison.OrdinalIgnoreCase));

        foreach (var item in q) FilteredInvoices.Add(item);
    }
}
