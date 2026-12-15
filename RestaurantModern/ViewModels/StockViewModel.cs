using System.Collections.ObjectModel;
using RestaurantModern.Services;
using RestaurantModern.ViewModels.Common;
using RestaurantShared.DTOs;

namespace RestaurantModern.ViewModels;

public class StockItemModel
{
    public int NguyenLieuID { get; set; }
    public string MaNL { get; set; } = string.Empty;
    public string TenNL { get; set; } = string.Empty;
    public decimal SoLuongTon { get; set; }
    public string DonViTinh { get; set; } = "kg";
    public decimal DinhMucToiThieu { get; set; }
    public string TrangThai => SoLuongTon <= 0
        ? "Hết hàng"
        : (SoLuongTon <= DinhMucToiThieu ? "Cảnh báo hết" : "Đủ tồn kho");
    public string StatusColor => SoLuongTon <= DinhMucToiThieu ? "#EF4444" : "#16A34A";
}

public class StockViewModel : ViewModelBase
{
    private readonly IApiService? _api;
    private bool _isLoading;
    private string _dataSourceNote = "Cảnh báo định mức tối thiểu tự động để chuẩn bị nguồn hàng";

    public ObservableCollection<StockItemModel> StockItems { get; } = [];

    public bool IsLoading
    {
        get => _isLoading;
        set => SetBusy(ref _isLoading, value);
    }

    public string DataSourceNote
    {
        get => _dataSourceNote;
        set => SetProperty(ref _dataSourceNote, value);
    }

    public AsyncRelayCommand RefreshCommand { get; }

    public StockViewModel(IApiService? api = null)
    {
        _api = api;
        RefreshCommand = new AsyncRelayCommand(async () => await LoadStockAsync(), () => !IsLoading);
        _ = LoadStockAsync();
    }

    public async Task LoadStockAsync()
    {
        if (IsLoading) return;
        IsLoading = true;
        try
        {
            await LoadStockCoreAsync();
        }
        catch (Exception ex)
        {
            DataSourceNote = GetRequestError(ex);
        }
        finally
        {
            IsLoading = false;
        }
    }

    private async Task LoadStockCoreAsync()
    {
        if (_api != null)
        {
            var items = await _api.GetStockAsync();
            if (_api.IsServerConnected)
            {
                StockItems.Clear();
                foreach (var item in items)
                {
                    StockItems.Add(new StockItemModel
                    {
                        NguyenLieuID = item.NguyenLieuID,
                        MaNL = item.MaNL,
                        TenNL = item.TenNL,
                        SoLuongTon = item.SoLuongTon,
                        DonViTinh = item.DonViTinh,
                        DinhMucToiThieu = item.DinhMucToiThieu
                    });
                }
                DataSourceNote = $"Đang hiển thị {StockItems.Count} nguyên liệu từ cơ sở dữ liệu.";
                return;
            }
        }

        if (StockItems.Count == 0)
        {
            StockItems.Add(new StockItemModel { MaNL = "NL01", TenNL = "Thịt Bò Mỹ Ba Chỉ", SoLuongTon = 18.5m, DonViTinh = "kg", DinhMucToiThieu = 5.0m });
            StockItems.Add(new StockItemModel { MaNL = "NL02", TenNL = "Mực Lá Tươi Phú Quốc", SoLuongTon = 3.2m, DonViTinh = "kg", DinhMucToiThieu = 5.0m });
            StockItems.Add(new StockItemModel { MaNL = "NL03", TenNL = "Tôm Sú Biển Loại 1", SoLuongTon = 12.0m, DonViTinh = "kg", DinhMucToiThieu = 4.0m });
            StockItems.Add(new StockItemModel { MaNL = "NL04", TenNL = "Bia Tiger Bạc 24 lon/thùng", SoLuongTon = 45, DonViTinh = "Thùng", DinhMucToiThieu = 10 });
            StockItems.Add(new StockItemModel { MaNL = "NL05", TenNL = "Rau Cần, Nấm, Bắp Cay", SoLuongTon = 25.0m, DonViTinh = "kg", DinhMucToiThieu = 8.0m });
            StockItems.Add(new StockItemModel { MaNL = "NL06", TenNL = "Nước Cốt Lẩu Thái Đậm Đà", SoLuongTon = 8.0m, DonViTinh = "Lít", DinhMucToiThieu = 10.0m });
        }
        DataSourceNote = "Đang hiển thị dữ liệu ngoại tuyến.";
    }

    public Task<StockActionResponse> ImportStockAsync(StockReceiptRequest request)
        => SaveStockAsync(api => api.ImportStockAsync(request));

    public Task<StockActionResponse> AddIngredientAsync(AddIngredientRequest request)
        => SaveStockAsync(api => api.AddIngredientAsync(request));

    private async Task<StockActionResponse> SaveStockAsync(Func<IApiService, Task<StockActionResponse>> save)
    {
        if (IsLoading) return new(false, "Kho đang xử lý một thao tác.");
        if (_api is null) return new(false, "Chưa kết nối API.");

        IsLoading = true;
        try
        {
            var result = await save(_api);
            if (result.IsSuccess)
            {
                try
                {
                    await LoadStockCoreAsync();
                }
                catch (Exception ex)
                {
                    DataSourceNote = $"Đã lưu. Chưa tải lại được tồn kho. {GetRequestError(ex)}";
                }
            }
            return result;
        }
        catch (Exception)
        {
            return new(false, "Chưa xác định được kết quả. Hãy kiểm tra tồn kho trước khi thao tác lại.");
        }
        finally
        {
            IsLoading = false;
        }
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
