using System.Globalization;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace SmartTimetable.Infrastructure.Persistence;

/// <summary>Stores times as UTC ISO 8601 text of fixed length, so that text order is time order.</summary>
internal sealed class UtcDateTimeConverter() : ValueConverter<DateTime, string>(
    value => ToText(value),
    text => FromText(text))
{
    private const string Format = "yyyy-MM-dd'T'HH:mm:ss.fff'Z'";

    private static string ToText(DateTime value) =>
        value.Kind == DateTimeKind.Utc
            ? value.ToString(Format, CultureInfo.InvariantCulture)
            : throw new InvalidOperationException("Only UTC times can be stored.");

    private static DateTime FromText(string text) =>
        DateTime.ParseExact(
            text,
            Format,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);
}
