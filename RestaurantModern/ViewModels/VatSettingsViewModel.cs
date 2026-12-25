using System.Globalization;
using RestaurantModern.Services;
using RestaurantModern.ViewModels.Common;
using RestaurantShared.DTOs;

namespace RestaurantModern.ViewModels;

public sealed class VatSettingsViewModel : ViewModelBase
{
    private readonly IApiService _api;
    private readonly Func<VatSettings, Task> _onSaved;
    private VatSettings? _current;
    private bool _enabled, _loading;
    private string _choice = "", _custom = "", _status = "";

    public VatSettingsViewModel(IApiService api, Func<VatSettings, Task> onSaved)
    {
        _api = api;
        _onSaved = onSaved;
        ChooseCommand = new RelayCommand(p =>
        {
            if (p is not string choice || !CanEdit || !Enabled) return;
            _choice = choice;
            Changed();
        });
        SaveCommand = new AsyncRelayCommand(SaveAsync, () => CanEdit && Dirty && Valid);
        SaveCommand.PropertyChanged += (_, _) => OnPropertyChanged(nameof(CanEdit));
    }

    public RelayCommand ChooseCommand { get; }
    public AsyncRelayCommand SaveCommand { get; }
    public bool IsOpen { get; set; }
    public bool CanEdit => _api.CurrentStaff?.VaiTro?.Trim() == "Quản lý" &&
        _current != null && !_loading && !SaveCommand.IsExecuting;
    public bool Enabled
    {
        get => _enabled;
        set { if (SetProperty(ref _enabled, value)) Changed(); }
    }
    public string Custom
    {
        get => _custom;
        set { if (SetProperty(ref _custom, value)) Changed(); }
    }
    public bool Five => _choice == "5";
    public bool Eight => _choice == "8";
    public bool Ten => _choice == "10";
    public bool Other => _choice == "other";
    public string Status { get => _status; private set => SetProperty(ref _status, value); }
    public string ActiveLabel => _current == null ? "Chưa tải cấu hình" : _current.Enabled
        ? $"Đang áp dụng {_current.RatePercent:0.##}%" : "Đang tắt";

    private decimal Percent
    {
        get
        {
            var text = Other ? Custom.Trim().Replace(',', '.') : _choice;
            return decimal.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture,
                out var value) ? value : 0;
        }
    }
    public bool Valid => !Enabled || VatSettings.IsValidPercent(Percent);
    private bool Dirty => _current != null &&
        (Enabled != _current.Enabled || (Enabled && Percent != _current.RatePercent));
    private VatQuote Preview => VatQuote.Calculate(100000m, 0, Enabled && Valid ? Percent / 100m : 0m);
    public string PreviewLabel => !Enabled ? "Không áp dụng VAT" : Valid ? $"VAT ({Percent:0.##}%)" : "VAT";
    public string PreviewTax => Valid ? $"{Preview.Tax:N0} đ" : "—";
    public string PreviewTotal => Valid ? $"{Preview.Total:N0} đ" : "—";

    private void Changed()
    {
        Status = !Valid ? "Nhập từ 0,01% đến 100%, tối đa hai số lẻ." :
            Dirty ? "Chưa lưu thay đổi." : "";
        foreach (var p in new[] { nameof(Five), nameof(Eight), nameof(Ten), nameof(Other), nameof(Valid),
            nameof(PreviewLabel), nameof(PreviewTax), nameof(PreviewTotal), nameof(ActiveLabel), nameof(CanEdit) })
            OnPropertyChanged(p);
        SaveCommand.RaiseCanExecuteChanged();
    }

    private void Apply(VatSettings settings)
    {
        _current = settings;
        _enabled = settings.Enabled;
        _custom = settings.RatePercent.ToString("0.##", CultureInfo.CurrentCulture);
        _choice = settings.RatePercent is 5m or 8m or 10m ? _custom : "other";
        OnPropertyChanged(nameof(Enabled));
        OnPropertyChanged(nameof(Custom));
        Changed();
    }

    public void Receive(VatSettings settings)
    {
        if (_current != null && settings.Version <= _current.Version) return;
        Apply(settings);
        Status = "Đã tải cấu hình VAT mới từ máy chủ.";
    }

    public async Task LoadAsync(bool reset = false)
    {
        if (_loading || SaveCommand.IsExecuting) return;
        _loading = true;
        OnPropertyChanged(nameof(CanEdit));
        Status = "Đang tải cấu hình…";
        try
        {
            var value = await _api.GetVatSettingsAsync();
            if (_current == null || value.Version > _current.Version) Receive(value);
            else if (reset) Apply(_current);
            else Changed();
        }
        catch (Exception ex)
        {
            _current = null;
            OnPropertyChanged(nameof(ActiveLabel));
            Status = GetRequestError(ex) + " Hãy mở lại cấu hình.";
        }
        finally
        {
            _loading = false;
            OnPropertyChanged(nameof(CanEdit));
            SaveCommand.RaiseCanExecuteChanged();
        }
    }

    private async Task SaveAsync()
    {
        if (_current == null || !Valid || !Dirty) return;
        var proposed = new VatSettings(Enabled, Enabled ? Percent : _current.RatePercent, _current.Version);
        try
        {
            var result = await _api.UpdateVatSettingsAsync(proposed);
            if (!result.IsSuccess || result.Settings == null)
            {
                Status = result.Message ?? "Không lưu được cấu hình VAT.";
                return;
            }
            if (_current.Version > result.Settings.Version) return;
            Apply(result.Settings);
            Status = "Đã lưu cấu hình VAT.";
            await _onSaved(result.Settings);
        }
        catch (Exception ex) { Status = GetRequestError(ex); }
    }
}
