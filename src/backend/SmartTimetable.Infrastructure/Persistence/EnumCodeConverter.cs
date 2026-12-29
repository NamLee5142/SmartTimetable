using System.Text.Json;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace SmartTimetable.Infrastructure.Persistence;

/// <summary>Stores an enum as readable text, for example NeedsClarification as NEEDS_CLARIFICATION.</summary>
internal sealed class EnumCodeConverter<T>()
    : ValueConverter<T, string>(value => ToCode(value), code => FromCode(code))
    where T : struct, Enum
{
    private static readonly Dictionary<string, T> Values = Enum.GetValues<T>().ToDictionary(ToCode);

    private static string ToCode(T value) => JsonNamingPolicy.SnakeCaseUpper.ConvertName(value.ToString());

    private static T FromCode(string code) => Values[code];
}
