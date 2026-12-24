using System.Collections.ObjectModel;
using RestaurantModern.Services;
using RestaurantModern.Models;
using RestaurantModern.ViewModels.Common;
using RestaurantShared.DTOs;

namespace RestaurantModern.ViewModels;

public class StockItemModel
{
    public int NguyenLieuID { get; set; }
    public string MaNL { get; set; } = string.Empty;
    public string TenNL { get; set; } = string.Empty;
    public decimal SoLuongTon { get; set; }
    public decimal ThayDoi { get; set; }
    public decimal SoLuongTruoc => SoLuongTon - ThayDoi;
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
    private readonly StockAlertMonitor? _alerts;
    private bool _isLoading, _reloadRequested;
    public ObservableCollection<MenuItemModel> TrackedDishes { get; } = [];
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

    public StockViewModel(IApiService? api = null, StockAlertMonitor? alerts = null)
    {
        _api = api;
        _alerts = alerts;
        _ = LoadStockAsync();
    }

    public async Task LoadStockAsync()
    {
        if (IsLoading) { _reloadRequested = true; return; }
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
            if (_reloadRequested) await LoadStockAsync();
        }
    }

    private async Task LoadStockCoreAsync()
    {
        _reloadRequested = false;
        if (_api == null) { DataSourceNote = "Chưa kết nối API."; return; }
        var items = await (_alerts?.ReadAsync() ?? _api.GetStockAsync());
        StockItems.Clear();
        foreach (var item in items)
        {
            StockItems.Add(new StockItemModel
            {
                NguyenLieuID = item.NguyenLieuID,
                MaNL = item.MaNL,
                TenNL = item.TenNL,
                SoLuongTon = item.SoLuongTon,
                ThayDoi = item.ThayDoi,
                DonViTinh = item.DonViTinh,
                DinhMucToiThieu = item.DinhMucToiThieu
            });
        }

        var catalog = await _api.GetDishesAsync();
        TrackedDishes.Clear();
        if (!catalog.IsSuccess) { DataSourceNote = catalog.Message ?? "Không tải được thực đơn."; return; }
        var menu = new MenuCatalog(catalog.Dishes, catalog.Categories);
        foreach (var dish in menu.Dishes.Values.Where(d => d.DinhLuong.Count > 0))
            TrackedDishes.Add(dish);
        DataSourceNote = $"{StockItems.Count} nguyên liệu · Biến động của lần nhập, trừ hoặc hoàn kho gần nhất.";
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
            if (_reloadRequested) await LoadStockAsync();
        }
    }
}
