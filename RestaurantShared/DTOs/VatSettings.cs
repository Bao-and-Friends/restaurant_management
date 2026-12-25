using System.Text.Json.Serialization;

namespace RestaurantShared.DTOs;

public sealed record VatSettings(
    [property: JsonRequired] bool Enabled,
    [property: JsonRequired] decimal RatePercent,
    [property: JsonRequired] long Version)
{
    [JsonIgnore]
    public decimal Rate => Enabled ? RatePercent / 100m : 0m;

    public static bool IsValidPercent(decimal value) =>
        value is > 0 and <= 100 && decimal.Round(value, 2) == value;
}

public sealed record VatSettingsResponse(bool IsSuccess, string? Message, VatSettings? Settings = null);

public readonly record struct VatQuote(decimal Net, decimal Tax)
{
    public decimal Total => Net + Tax;

    // Tiền món đã trừ các phần tặng. Chỉ làm tròn một lần trên cả hóa đơn.
    public static VatQuote Calculate(decimal subtotal, decimal discount, decimal rate)
    {
        var net = Math.Max(0m, subtotal - discount);
        return new(net, decimal.Round(net * rate, 0, MidpointRounding.AwayFromZero));
    }
}
