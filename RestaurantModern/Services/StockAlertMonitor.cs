using System.Globalization;
using RestaurantShared.DTOs;

namespace RestaurantModern.Services;

public sealed record StockAlert(string Title, string Message, bool RestartCountdown);

// Một bộ theo dõi cho mỗi phiên quản lý, dùng chung với màn hình kho.
public sealed class StockAlertMonitor(IApiService api)
{
    private enum Level { Normal, Low, Empty }

    private readonly Dictionary<int, Level> _levels = [];
    private readonly Dictionary<int, IngredientDto> _visible = [];
    private bool _loading, _pending;
    private long _requested, _observed;
    public event Action<StockAlert?>? Changed;

    private bool CanRead => api.CurrentStaff?.VaiTro?.Trim() == "Quản lý";

    public async Task<List<IngredientDto>> ReadAsync()
    {
        if (!CanRead) throw new InvalidOperationException("Chỉ quản lý mới được xem kho.");
        var version = ++_requested;
        var items = await api.GetStockAsync();
        if (version > _observed && CanRead)
        {
            _observed = version;
            Observe(items);
        }
        return items;
    }

    public async Task RefreshAsync()
    {
        if (!CanRead) return;
        if (_loading) { _pending = true; return; }
        _loading = true;
        try
        {
            do
            {
                _pending = false;
                try { await ReadAsync(); }
                catch (Exception ex)
                {
                    // Giữ lần đọc thành công gần nhất khi mất kết nối.
                    System.Diagnostics.Debug.WriteLine($"Không cập nhật được cảnh báo kho ({ex.GetType().Name}).");
                }
            } while (_pending && CanRead);
        }
        finally { _loading = false; }
    }

    public void Dismiss() => _visible.Clear();

    internal void Observe(IEnumerable<IngredientDto> items)
    {
        bool changed = false, newWarning = false;
        foreach (var item in items)
        {
            var id = item.NguyenLieuID;
            var level = item.SoLuongTon <= 0 ? Level.Empty :
                item.SoLuongTon <= item.DinhMucToiThieu ? Level.Low : Level.Normal;
            var before = _levels.GetValueOrDefault(id);
            _levels[id] = level;
            if (level < before)
                changed |= _visible.Remove(id);
            else if (level > before || (_visible.TryGetValue(id, out var current) &&
                (current.SoLuongTon != item.SoLuongTon || current.DinhMucToiThieu != item.DinhMucToiThieu)))
            {
                // Cập nhật số dư đang hiện, chỉ bắt đầu lại 5 giây khi có cảnh báo mới.
                newWarning |= level > before;
                _visible[id] = item;
                changed = true;
            }
        }
        if (!changed) return;
        if (_visible.Count == 0) { Changed?.Invoke(null); return; }

        var rows = _visible.Values.OrderBy(n => n.SoLuongTon > 0).ThenBy(n => n.TenNL).ToList();
        var culture = CultureInfo.GetCultureInfo("vi-VN");
        string Qty(decimal value) => value.ToString("0.##", culture);
        var lines = rows.Take(3).Select(n => n.SoLuongTon <= 0
            ? $"{n.TenNL} đã hết."
            : $"{n.TenNL} còn {Qty(n.SoLuongTon)} {n.DonViTinh} (tối thiểu {Qty(n.DinhMucToiThieu)} {n.DonViTinh}).");
        var message = string.Join(Environment.NewLine, lines);
        if (rows.Count > 3) message += $"{Environment.NewLine}Và {rows.Count - 3} nguyên liệu khác.";
        Changed?.Invoke(new(rows.All(n => n.SoLuongTon <= 0) ? "Đã hết hàng" : "Cảnh báo tồn kho", message, newWarning));
    }
}
