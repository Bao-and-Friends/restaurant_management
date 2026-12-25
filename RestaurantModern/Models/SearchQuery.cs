using System.Globalization;
using System.Text;

namespace RestaurantModern.Models;

public interface ISearchSuggestion
{
    string SearchTitle { get; }
    string SearchInfo { get; }
}

internal readonly struct SearchQuery(string? text)
{
    private readonly string _prefix = Normalize(text);
    public bool IsEmpty => _prefix.Length == 0;

    public bool MatchesAnywhere(string? value) =>
        IsEmpty || Normalize(value).Contains(_prefix, StringComparison.Ordinal);

    public bool Matches(string? value)
    {
        if (IsEmpty) return true;
        var normalized = Normalize(value);
        // Cho phép gõ số bàn hoặc phần số trong mã, ví dụ 02 cho Bàn 02.
        return char.IsDigit(_prefix[0])
            ? normalized.Contains(_prefix, StringComparison.Ordinal)
            : normalized.StartsWith(_prefix, StringComparison.Ordinal);
    }

    private static string Normalize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        var result = new StringBuilder(text.Length);
        foreach (var c in text.Trim().Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                result.Append(c is 'Đ' or 'đ' ? 'd' : char.ToLowerInvariant(c));
        }
        return result.ToString();
    }
}
