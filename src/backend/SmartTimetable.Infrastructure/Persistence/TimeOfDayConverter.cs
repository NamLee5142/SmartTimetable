using System.Globalization;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace SmartTimetable.Infrastructure.Persistence;

/// <summary>Stores times as HH:MM, which also sorts correctly as text.</summary>
internal sealed class TimeOfDayConverter() : ValueConverter<TimeOnly, string>(
    time => time.ToString(Format, CultureInfo.InvariantCulture),
    text => TimeOnly.ParseExact(text, Format, CultureInfo.InvariantCulture))
{
    private const string Format = "HH:mm";
}
