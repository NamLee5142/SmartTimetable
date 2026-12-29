namespace SmartTimetable.Domain.Academic;

public sealed record PeriodTimes(TimeOnly? Start, TimeOnly? End);

/// <summary>The periods of one session in their order.</summary>
public sealed record SessionTimes(int DayOfWeek, Session? Session, IReadOnlyList<PeriodTimes>? Periods);

/// <summary>Checks what a person types for years, semesters and periods. Each check returns error codes.</summary>
public static class SchoolCalendarRules
{
    public const int MaxNameLength = 50;
    public const int MaxPeriodsPerSession = 6;

    public static string? CheckName(string? name) =>
        string.IsNullOrWhiteSpace(name) || name.Trim().Length > MaxNameLength ? "length" : null;

    public static string? CheckStart(DateOnly? start) => start is null ? "required" : null;

    public static string? CheckEnd(DateOnly? start, DateOnly? end) =>
        end is null ? "required"
        : end <= start ? "before_start"
        : null;

    /// <summary>Checks a whole week. An empty week is allowed and means "not planned yet".</summary>
    /// <returns>The wrong fields, for example "sessions[2].periods[0]", with their codes.</returns>
    public static IReadOnlyList<(string Field, string Code)> CheckWeek(IReadOnlyList<SessionTimes>? sessions)
    {
        if (sessions is null)
        {
            return [("sessions", "required")];
        }

        var errors = new List<(string Field, string Code)>();
        var seen = new HashSet<(int, Session)>();
        for (var index = 0; index < sessions.Count; index++)
        {
            var field = $"sessions[{index}]";
            if (sessions[index] is not { Session: { } session } item)
            {
                errors.Add((field, "required"));
            }
            else if (item.DayOfWeek is < 1 or > 7)
            {
                errors.Add(($"{field}.dayOfWeek", "range"));
            }
            else if (!seen.Add((item.DayOfWeek, session)))
            {
                errors.Add((field, "duplicate"));
            }
            else if (item.Periods is not { Count: >= 1 and <= MaxPeriodsPerSession } periods)
            {
                errors.Add(($"{field}.periods", "count"));
            }
            else
            {
                errors.AddRange(CheckPeriods($"{field}.periods", periods));
            }
        }

        return errors.Count == 0 ? CheckAfternoons(sessions) : errors;
    }

    private static IEnumerable<(string Field, string Code)> CheckPeriods(
        string field, IReadOnlyList<PeriodTimes> periods)
    {
        var previousEnd = TimeOnly.MinValue;
        for (var index = 0; index < periods.Count; index++)
        {
            if (periods[index] is not { Start: { } start, End: { } end })
            {
                yield return ($"{field}[{index}]", "required");
                continue;
            }

            var code = !IsFullMinute(start) || !IsFullMinute(end) ? "minutes"
                : end <= start ? "before_start"
                : start < previousEnd ? "overlap"
                : null;
            if (code is not null)
            {
                yield return ($"{field}[{index}]", code);
            }

            previousEnd = end;
        }
    }

    /// <summary>An afternoon starts after the morning of the same day has ended.</summary>
    private static List<(string Field, string Code)> CheckAfternoons(IReadOnlyList<SessionTimes> sessions)
    {
        var morningEnds = sessions
            .Where(item => item.Session == Session.Morning)
            .ToDictionary(item => item.DayOfWeek, item => item.Periods![^1].End);
        return
        [
            .. sessions.Index()
                .Where(row => row.Item.Session == Session.Afternoon
                    && row.Item.Periods![0].Start < morningEnds.GetValueOrDefault(row.Item.DayOfWeek))
                .Select(row => ($"sessions[{row.Index}]", "overlap")),
        ];
    }

    private static bool IsFullMinute(TimeOnly time) => time.Ticks % TimeSpan.TicksPerMinute == 0;
}
