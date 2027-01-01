using System.Globalization;
using System.Text;

namespace SmartTimetable.Domain.Common;

/// <summary>Finds "Nguyễn Đức" when a person types "nguyen duc", or only a part of it.</summary>
public static class SearchText
{
    public static bool Contains(string text, string search) =>
        Simplify(text).Contains(Simplify(search.Trim()), StringComparison.Ordinal);

    private static string Simplify(string text) => string.Concat(text
        .Normalize(NormalizationForm.FormD)
        .Where(letter => CharUnicodeInfo.GetUnicodeCategory(letter) != UnicodeCategory.NonSpacingMark))
        .ToLowerInvariant()
        .Replace('đ', 'd');
}
