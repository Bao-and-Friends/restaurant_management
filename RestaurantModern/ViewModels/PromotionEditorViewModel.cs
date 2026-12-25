using System.Globalization;
using RestaurantModern.Services;
using RestaurantModern.ViewModels.Common;
using RestaurantShared.DTOs;
using RestaurantShared.Models.SQLData;

namespace RestaurantModern.ViewModels;

public sealed class PromotionEditorViewModel : ViewModelBase
{
    private readonly IApiService _api;
    private static DateTime Today => DateTime.UtcNow.AddHours(7).Date;

    private string _name = "", _code = "", _value = "10", _minimum = "500000", _limit = "", _quantity = "1";
    private string _kind = "Tặng món", _error = "", _dishNote = "Đang tải món…";
    private DateTime? _start = Today, _end = Today.AddDays(30);
    private bool _extraGift, _loading = true;
    private DishDATA? _dish;

    public string Name { get => _name; set => SetProperty(ref _name, value); }
    public string Code { get => _code; set => SetProperty(ref _code, value); }
    public string Value { get => _value; set => SetProperty(ref _value, value); }
    public string Minimum { get => _minimum; set => SetProperty(ref _minimum, value); }
    public string Limit { get => _limit; set => SetProperty(ref _limit, value); }
    public string Quantity { get => _quantity; set => SetProperty(ref _quantity, value); }
    public DateTime? Start { get => _start; set => SetProperty(ref _start, value); }
    public DateTime? End { get => _end; set => SetProperty(ref _end, value); }
    public DishDATA? Dish { get => _dish; set => SetProperty(ref _dish, value); }
    public bool ExtraGift { get => _extraGift; set => SetProperty(ref _extraGift, value); }

    public bool GiftOnly => _kind == "Tặng món";
    public bool HasDiscount => !GiftOnly;
    public bool HasGift => GiftOnly || ExtraGift;
    public string ValueLabel => _kind == "Phần trăm" ? "Mức giảm (%)" : "Mức giảm (đ)";
    public IReadOnlyList<DishDATA> Dishes { get; private set; } = [];
    public string DishNote { get => _dishNote; private set => SetProperty(ref _dishNote, value); }
    public string Error { get => _error; private set => SetProperty(ref _error, value); }
    public bool CanEdit => !SaveCommand.IsExecuting;
    public RelayCommand SelectKindCommand { get; }
    public AsyncRelayCommand SaveCommand { get; }
    public event Action? Created;

    private readonly PromotionDto? _original;
    public string Title => _original == null ? "Tạo mã khuyến mãi" : "Sửa mã khuyến mãi";
    public string SaveLabel => _original == null ? "+  Tạo mã" : "Lưu thay đổi";
    public bool LockCode => _original?.MaKM == "TRUANHAU";
    public bool IsPercent => _kind == "Phần trăm";
    public bool IsCash => _kind == "Tiền mặt";

    public PromotionEditorViewModel(IApiService api, PromotionDto? original = null)
    {
        _api = api;
        _original = original;
        if (original != null)
        {
            _kind = original.LoaiKM;
            Code = original.MaKM;
            Name = original.TenKM;
            Value = original.GiaTri.ToString("0.##", CultureInfo.InvariantCulture);
            Minimum = original.DieuKienToiThieu.ToString("0", CultureInfo.InvariantCulture);
            Limit = original.SoLuongToiDa?.ToString() ?? "";
            Start = original.NgayBatDau;
            End = original.NgayKetThuc;
            ExtraGift = HasDiscount && original.HasGift();
            Quantity = (original.SoLuongTang ?? 1).ToString();
        }
        SelectKindCommand = new RelayCommand(p =>
        {
            if (p is not string kind || kind == _kind) return;
            _kind = kind;
            Value = kind == "Tiền mặt" ? "50000" : "10";
            OnPropertyChanged(nameof(IsCash));
            OnPropertyChanged(nameof(IsPercent));
            OnPropertyChanged(nameof(GiftOnly));
            OnPropertyChanged(nameof(HasDiscount));
            OnPropertyChanged(nameof(ValueLabel));
        });
        SaveCommand = new AsyncRelayCommand(SaveAsync, () => !_loading);
        SaveCommand.PropertyChanged += (_, _) => OnPropertyChanged(nameof(CanEdit));
        PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(Preview) or nameof(Error) or nameof(CanEdit) or nameof(HasGift)) return;
            if (e.PropertyName is nameof(GiftOnly) or nameof(ExtraGift)) OnPropertyChanged(nameof(HasGift));
            Error = "";
            OnPropertyChanged(nameof(Preview));
        };
    }

    public async Task LoadDishesAsync()
    {
        try
        {
            var result = await _api.GetDishesAsync();
            Dishes = result.Dishes.Where(d => DishDATA.IsAvailableForOrdering(d.TrangThai))
                .OrderBy(d => d.TenMon).ToList();
            OnPropertyChanged(nameof(Dishes));
            if (_original?.MonTangID is int giftId) Dish = Dishes.FirstOrDefault(d => d.MonID == giftId);
            DishNote = !result.IsSuccess ? "Không tải được thực đơn. Hãy mở lại cửa sổ."
                : Dishes.Count == 0 ? "Không có món đang bán." : "";
        }
        catch (Exception ex) { DishNote = GetRequestError(ex); }
        finally
        {
            _loading = false;
            SaveCommand.RaiseCanExecuteChanged();
        }
    }

    private static decimal ReadMoney(string input) =>
        decimal.TryParse(input.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var amount) ? amount : -1;

    private CreatePromotionRequest Draft()
    {
        var amount = ReadMoney(Value);
        if (_kind == "Phần trăm" && decimal.TryParse(Value.Trim().Replace(',', '.'), NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture, out var percent)) amount = percent;
        return new CreatePromotionRequest(Code.Trim().ToUpperInvariant(), Name.Trim(), _kind, GiftOnly ? 0 : amount,
            ReadMoney(Minimum), Start ?? default, End ?? default,
            string.IsNullOrWhiteSpace(Limit) ? null : int.TryParse(Limit, out var limit) ? limit : 0,
            HasGift ? Dish?.MonID : null, !HasGift ? null : int.TryParse(Quantity, out var count) ? count : 0);
    }

    private async Task SaveAsync()
    {
        var request = Draft();
        if (request.Validate() is { } error) { Error = error; return; }
        try
        {
            var result = _original == null ? await _api.CreatePromotionAsync(request)
                : await _api.UpdatePromotionAsync(_original.KhuyenMaiID, request);
            if (!result.IsSuccess) { Error = result.Message ?? "Không thể lưu mã."; return; }
            Code = request.MaKM;
            Created?.Invoke();
        }
        catch (Exception ex) { Error = GetRequestError(ex); }
    }

    public sealed record PromotionPreview(string Benefit, string Condition);

    public PromotionPreview Preview
    {
        get
        {
            var request = Draft();
            var draft = new PromotionDto
            {
                LoaiKM = _kind, GiaTri = Math.Max(0, request.GiaTri), TrangThai = "Đang áp dụng",
                DieuKienToiThieu = request.DieuKienToiThieu, MonTangID = request.MonTangID,
                SoLuongTang = request.SoLuongTang, TenMonTang = Dish?.TenMon
            };
            return new(draft.Describe(), $"Đơn từ {Math.Max(0, draft.DieuKienToiThieu):N0} đ · Đến {End:dd/MM/yyyy}");
        }
    }
}
