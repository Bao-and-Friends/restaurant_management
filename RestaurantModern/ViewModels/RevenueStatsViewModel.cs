using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Media;
using RestaurantModern.Services;
using RestaurantModern.ViewModels.Common;
using RestaurantShared.DTOs;

namespace RestaurantModern.ViewModels;

public class RevenueBarItem
{
    public string Label { get; set; } = string.Empty;
    public decimal Revenue { get; set; }
    public int PaidBills { get; set; }
    public double BarHeight { get; set; }
    public bool IsPeak { get; set; }
    public string ValueLabel { get; set; } = "0";
    public string BarColor => IsPeak && Revenue > 0 ? "#2563EB" : "#7FB7FF";
    public string ToolTipText => $"{Label}: {Revenue:N0} đ ({PaidBills} hóa đơn)";
}

public class DonutSliceModel
{
    public Geometry? Geometry { get; set; }
    public string ColorHex { get; set; } = "#2563EB";
    public string ToolTipText { get; set; } = string.Empty;
}

public class TopDishLegendItem
{
    public string TenMon { get; set; } = string.Empty;
    public int TotalQuantity { get; set; }
    public string ColorHex { get; set; } = "#2563EB";
    public string PercentageText { get; set; } = "0%";
}

public class RevenueStatsViewModel : ViewModelBase
{
    private readonly IApiService _api;

    private DateTime _fromDate = DateTime.Today.AddDays(-6);
    private DateTime _toDate = DateTime.Today;
    private decimal _totalRevenue;
    private int _paidBills;
    private decimal _averageBillValue;
    private int _activeTablesCount;
    private int _totalSoldQuantity;
    private string _statusSubtitle = "Đang tải dữ liệu doanh thu...";
    private string _rangeChartTitle = "Doanh thu 7 ngày";
    private string _summaryTotalText = "0 đ";
    private string _peakDayText = "Chưa có dữ liệu";
    private string _bestDishText = "Chưa có dữ liệu";
    private string _yAxisTopLabel = "10";
    private string _yAxisMidLabel = "5";
    private bool _isLoading;
    private bool _hasDonutData;

    public DateTime FromDate
    {
        get => _fromDate;
        set
        {
            if (SetProperty(ref _fromDate, value))
                OnPropertyChanged(nameof(DateRangeDisplay));
        }
    }

    public DateTime ToDate
    {
        get => _toDate;
        set
        {
            if (SetProperty(ref _toDate, value))
                OnPropertyChanged(nameof(DateRangeDisplay));
        }
    }

    public string DateRangeDisplay => $"{FromDate:dd/MM/yyyy} → {ToDate:dd/MM/yyyy}";

    public decimal TotalRevenue { get => _totalRevenue; set => SetProperty(ref _totalRevenue, value); }
    public int PaidBills { get => _paidBills; set => SetProperty(ref _paidBills, value); }
    public decimal AverageBillValue { get => _averageBillValue; set => SetProperty(ref _averageBillValue, value); }
    public int ActiveTablesCount { get => _activeTablesCount; set => SetProperty(ref _activeTablesCount, value); }
    public int TotalSoldQuantity { get => _totalSoldQuantity; set => SetProperty(ref _totalSoldQuantity, value); }

    public string StatusSubtitle { get => _statusSubtitle; set => SetProperty(ref _statusSubtitle, value); }
    public string RangeChartTitle { get => _rangeChartTitle; set => SetProperty(ref _rangeChartTitle, value); }
    public string SummaryTotalText { get => _summaryTotalText; set => SetProperty(ref _summaryTotalText, value); }
    public string PeakDayText { get => _peakDayText; set => SetProperty(ref _peakDayText, value); }
    public string BestDishText { get => _bestDishText; set => SetProperty(ref _bestDishText, value); }
    public string YAxisTopLabel { get => _yAxisTopLabel; set => SetProperty(ref _yAxisTopLabel, value); }
    public string YAxisMidLabel { get => _yAxisMidLabel; set => SetProperty(ref _yAxisMidLabel, value); }
    public bool IsLoading { get => _isLoading; set => SetBusy(ref _isLoading, value); }
    public bool HasDonutData { get => _hasDonutData; set => SetProperty(ref _hasDonutData, value); }

    public ObservableCollection<RevenueBarItem> DailyBars { get; } = [];
    public ObservableCollection<DonutSliceModel> DonutSlices { get; } = [];
    public ObservableCollection<TopDishLegendItem> TopDishLegends { get; } = [];

    public AsyncRelayCommand RefreshCommand { get; }
    public AsyncRelayCommand SelectRangeCommand { get; }

    public RevenueStatsViewModel(IApiService api)
    {
        _api = api;
        RefreshCommand = new AsyncRelayCommand(async () => await LoadStatsAsync(), () => !IsLoading);
        SelectRangeCommand = new AsyncRelayCommand(async p =>
        {
            if (p is string daysStr && int.TryParse(daysStr, out int days) && days > 0)
            {
                ToDate = DateTime.Today;
                FromDate = DateTime.Today.AddDays(-(days - 1));
                await LoadStatsAsync();
            }
        }, _ => !IsLoading);

        _ = LoadStatsAsync();
    }

    public async Task LoadStatsAsync()
    {
        if (IsLoading) return;
        IsLoading = true;
        try
        {
            var report = await _api.GetRevenueReportAsync(FromDate, ToDate);
            if (report.IsSuccess)
            {
                ApplyReport(report, isLive: true);
            }
            else if (!_api.IsServerConnected)
            {
                ApplyOfflineFallback();
            }
            else
            {
                StatusSubtitle = report.Message ?? "Không thể tải báo cáo doanh thu.";
            }
        }
        catch (Exception ex)
        {
            StatusSubtitle = GetRequestError(ex);
        }
        finally
        {
            IsLoading = false;
        }
    }

    private void ApplyReport(RevenueReportResponse report, bool isLive)
    {
        TotalRevenue = report.TotalRevenue;
        PaidBills = report.PaidBillCount;
        AverageBillValue = report.AverageBillValue;
        ActiveTablesCount = report.ActiveTableCount;
        TotalSoldQuantity = report.TotalSoldQuantity;

        int daySpan = (report.ToDate.Date - report.FromDate.Date).Days + 1;
        RangeChartTitle = daySpan == 7 ? "Doanh thu 7 ngày" : $"Doanh thu {daySpan} ngày";
        StatusSubtitle = isLive
            ? $"Kỳ {report.FromDate:dd/MM}–{report.ToDate:dd/MM/yyyy} • Dữ liệu thực tế từ hệ thống"
            : $"Kỳ {report.FromDate:dd/MM}–{report.ToDate:dd/MM/yyyy} • Chế độ ngoại tuyến (minh họa)";

        BuildBarChart(report.DailyRevenue);
        BuildDonutChart(report.TopDishes);

        SummaryTotalText = FormatCompactVnd(report.TotalRevenue);

        var peakDay = report.DailyRevenue.OrderByDescending(d => d.Revenue).FirstOrDefault();
        PeakDayText = peakDay is { Revenue: > 0 }
            ? $"{peakDay.Label} · {FormatCompactVnd(peakDay.Revenue)}"
            : "Chưa có phát sinh doanh thu";

        var bestDish = report.TopDishes.FirstOrDefault();
        BestDishText = bestDish != null
            ? $"{bestDish.TenMon} · {bestDish.Percentage:0.#}%"
            : "Chưa bán món chính";
    }

    private void BuildBarChart(IReadOnlyList<DailyRevenueItem> items)
    {
        DailyBars.Clear();
        if (items.Count == 0) return;

        // Giới hạn hiển thị tối đa 14 cột trên biểu đồ để tránh quá chật
        var display = items.Count > 14 ? items.Skip(items.Count - 14).ToList() : items;
        decimal maxRev = display.Max(x => x.Revenue);
        if (maxRev <= 0)
        {
            YAxisTopLabel = "1,0 tr";
            YAxisMidLabel = "0,5 tr";
        }
        else
        {
            YAxisTopLabel = FormatCompactBarValue(maxRev);
            YAxisMidLabel = FormatCompactBarValue(maxRev / 2m);
        }

        const double maxPixelHeight = 160.0;
        foreach (var item in display)
        {
            bool isPeak = maxRev > 0 && item.Revenue == maxRev;
            double barHeight = maxRev > 0 && item.Revenue > 0
                ? Math.Max(10.0, (double)(item.Revenue / maxRev) * maxPixelHeight)
                : 4.0;

            DailyBars.Add(new RevenueBarItem
            {
                Label = item.Label,
                Revenue = item.Revenue,
                PaidBills = item.PaidBills,
                BarHeight = barHeight,
                IsPeak = isPeak,
                ValueLabel = item.Revenue > 0 ? FormatCompactBarValue(item.Revenue) : "0"
            });
        }
    }

    private void BuildDonutChart(IReadOnlyList<TopSellingDishItem> topDishes)
    {
        DonutSlices.Clear();
        TopDishLegends.Clear();

        var totalQty = topDishes.Sum(x => x.TotalQuantity);
        HasDonutData = totalQty > 0;
        if (totalQty <= 0)
            return;

        const double centerX = 88.0;
        const double centerY = 88.0;
        const double outerRadius = 82.0;
        const double innerRadius = 52.0;

        double startAngle = -90.0;

        for (int i = 0; i < topDishes.Count; i++)
        {
            var dish = topDishes[i];
            TopDishLegends.Add(new TopDishLegendItem
            {
                TenMon = dish.TenMon,
                TotalQuantity = dish.TotalQuantity,
                ColorHex = dish.ColorHex,
                PercentageText = $"{dish.Percentage:0.#}%"
            });

            if (dish.TotalQuantity <= 0) continue;

            double sweepAngle = (double)dish.TotalQuantity / totalQty * 360.0;
            Geometry sliceGeom = sweepAngle >= 359.9
                ? BuildFullDonutRing(centerX, centerY, outerRadius, innerRadius)
                : BuildDonutSector(centerX, centerY, outerRadius, innerRadius, startAngle, sweepAngle);

            DonutSlices.Add(new DonutSliceModel
            {
                Geometry = sliceGeom,
                ColorHex = dish.ColorHex,
                ToolTipText = $"{dish.TenMon}: {dish.TotalQuantity} phần ({dish.Percentage:0.#}%)"
            });

            startAngle += sweepAngle;
        }
    }

    private static Geometry BuildFullDonutRing(double cx, double cy, double rOut, double rIn)
    {
        var outer = new EllipseGeometry(new Point(cx, cy), rOut, rOut);
        var inner = new EllipseGeometry(new Point(cx, cy), rIn, rIn);
        var combined = new CombinedGeometry(GeometryCombineMode.Exclude, outer, inner);
        combined.Freeze();
        return combined;
    }

    private static Geometry BuildDonutSector(
        double cx, double cy, double rOut, double rIn, double startDeg, double sweepDeg)
    {
        double endDeg = startDeg + sweepDeg;
        double startRad = startDeg * Math.PI / 180.0;
        double endRad = endDeg * Math.PI / 180.0;

        var outerStart = new Point(cx + rOut * Math.Cos(startRad), cy + rOut * Math.Sin(startRad));
        var outerEnd = new Point(cx + rOut * Math.Cos(endRad), cy + rOut * Math.Sin(endRad));
        var innerEnd = new Point(cx + rIn * Math.Cos(endRad), cy + rIn * Math.Sin(endRad));
        var innerStart = new Point(cx + rIn * Math.Cos(startRad), cy + rIn * Math.Sin(startRad));

        bool isLargeArc = sweepDeg > 180.0;

        var figure = new PathFigure { StartPoint = outerStart, IsClosed = true };
        figure.Segments.Add(new ArcSegment(outerEnd, new Size(rOut, rOut), 0, isLargeArc, SweepDirection.Clockwise, true));
        figure.Segments.Add(new LineSegment(innerEnd, true));
        figure.Segments.Add(new ArcSegment(innerStart, new Size(rIn, rIn), 0, isLargeArc, SweepDirection.Counterclockwise, true));

        var geometry = new PathGeometry();
        geometry.Figures.Add(figure);
        geometry.Freeze();
        return geometry;
    }

    private static string FormatCompactBarValue(decimal value)
    {
        if (value >= 1_000_000m)
            return $"{value / 1_000_000m:0.#} tr";
        if (value >= 1_000m)
            return $"{value / 1_000m:0.#}k";
        return $"{value:N0}";
    }

    private static string FormatCompactVnd(decimal value)
    {
        if (value >= 1_000_000m)
            return $"{value / 1_000_000m:0.##} triệu đ";
        return $"{value:N0} đ";
    }

    private void ApplyOfflineFallback()
    {
        var today = DateTime.Today;
        var daily = new List<DailyRevenueItem>
        {
            new(today.AddDays(-6), today.AddDays(-6).ToString("dd/MM"), 4_200_000m, 8),
            new(today.AddDays(-5), today.AddDays(-5).ToString("dd/MM"), 5_100_000m, 10),
            new(today.AddDays(-4), today.AddDays(-4).ToString("dd/MM"), 3_800_000m, 7),
            new(today.AddDays(-3), today.AddDays(-3).ToString("dd/MM"), 6_500_000m, 12),
            new(today.AddDays(-2), today.AddDays(-2).ToString("dd/MM"), 8_200_000m, 15),
            new(today.AddDays(-1), today.AddDays(-1).ToString("dd/MM"), 9_400_000m, 18),
            new(today, today.ToString("dd/MM"), 7_800_000m, 14)
        };
        var dishes = new List<TopSellingDishItem>
        {
            new(19, "Mì Xào Hải Sản", 80, 7_920_000m, 32m, "#2563EB"),
            new(3, "Bò Nướng Sa Tế", 60, 8_940_000m, 24m, "#60A5FA"),
            new(21, "Cơm Chiên Hải Sản", 45, 4_905_000m, 18m, "#10B981"),
            new(14, "Ếch Xào Sả Ớt", 40, 4_760_000m, 16m, "#F59E0B"),
            new(5, "Lẩu Thái Hải Sản", 25, 7_475_000m, 10m, "#8B5CF6")
        };
        ApplyReport(new RevenueReportResponse(
            false,
            "Chế độ ngoại tuyến",
            today.AddDays(-6),
            today,
            45_000_000m,
            84,
            535_714m,
            4,
            daily,
            dishes,
            dishes.Sum(d => d.TotalQuantity)), isLive: false);
    }
}
