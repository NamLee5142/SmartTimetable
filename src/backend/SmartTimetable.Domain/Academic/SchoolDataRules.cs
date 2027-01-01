namespace SmartTimetable.Domain.Academic;

/// <summary>Checks what a person types for school data. Each check returns an error code or nothing.</summary>
public static class SchoolDataRules
{
    public const int MaxCodeLength = 20;
    public const int MaxNameLength = 100;
    public const int MaxGrade = 12;

    public static string? CheckCode(string? code)
    {
        var trimmed = code?.Trim() ?? "";
        return trimmed.Length is < 1 or > MaxCodeLength ? "length"
            : trimmed.Any(letter => char.IsWhiteSpace(letter) || char.IsControl(letter)) ? "characters"
            : null;
    }

    public static string? CheckName(string? name) =>
        string.IsNullOrWhiteSpace(name) || name.Trim().Length > MaxNameLength ? "length" : null;

    /// <summary>Short, because it has to fit into a timetable. Spaces are allowed, as in "10 Toán".</summary>
    public static string? CheckClassName(string? name) =>
        string.IsNullOrWhiteSpace(name) || name.Trim().Length > MaxCodeLength ? "length" : null;

    public static string? CheckGrade(int? grade) =>
        grade is null ? "required"
        : grade is < 1 or > MaxGrade ? "range"
        : null;

    /// <summary>A room type belongs to subjects that need a special room, and only to them.</summary>
    public static string? CheckRoomType(RoomNeed? need, long? roomTypeId) =>
        need == RoomNeed.Special && roomTypeId is null ? "required"
        : need != RoomNeed.Special && roomTypeId is not null ? "not_allowed"
        : null;

    /// <summary>Codes are kept in upper case, so that "gv01" and "GV01" are the same.</summary>
    public static string NormalizeCode(string code) => code.Trim().ToUpperInvariant();
}
