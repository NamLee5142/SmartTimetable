namespace SmartTimetable.Domain.Academic;

/// <summary>Checks teaching assignments. Each check returns an error code or nothing.</summary>
public static class AssignmentRules
{
    public const int MaxLessonsPerDay = 2 * SchoolCalendarRules.MaxPeriodsPerSession;
    public const int MaxLessonsPerWeek = 7 * MaxLessonsPerDay;

    public static string? CheckLessonsPerWeek(int? lessons) =>
        lessons is null ? "required"
        : lessons is < 1 or > MaxLessonsPerWeek ? "range"
        : null;

    /// <param name="pairs">Every pair uses two of the lessons of the week.</param>
    public static string? CheckDoublePeriods(int? pairs, int? lessonsPerWeek) =>
        pairs is null ? null
        : pairs is < 1 or > MaxLessonsPerWeek ? "range"
        : pairs * 2 > lessonsPerWeek ? "too_many"
        : null;

    public static string? CheckMaxPerDay(int? maximum, int? pairs) =>
        maximum is null ? null
        : maximum is < 1 or > MaxLessonsPerDay ? "range"
        : pairs is not null && maximum < 2 ? "too_few_for_double_period"
        : null;

    /// <summary>Activities may be given to anybody, academic subjects only to a teacher of that subject.</summary>
    public static bool MayTeach(Teacher teacher, Subject subject) =>
        subject.Kind == SubjectKind.Activity || teacher.SubjectId == subject.Id;
}
