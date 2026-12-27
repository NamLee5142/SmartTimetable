using SmartTimetable.Scheduling.Solver;

namespace SmartTimetable.Scheduling.Validation;

/// <summary>The mandatory rules. The codes refer to the scheduling rules catalogue.</summary>
public enum HardRule
{
    /// <summary>H01</summary>
    TeacherClash,

    /// <summary>H02</summary>
    ClassClash,

    /// <summary>H03</summary>
    RoomClash,

    /// <summary>H04</summary>
    UnknownSlot,

    /// <summary>H05</summary>
    SessionNotAllowed,

    /// <summary>H06</summary>
    PinnedLessonMoved,

    /// <summary>H07</summary>
    InvalidAssignment,

    /// <summary>H08</summary>
    UnsuitableRoom,

    /// <summary>H09</summary>
    WrongLessonCount,

    /// <summary>H10</summary>
    GapInSession,

    /// <summary>H11</summary>
    MissingDoublePeriod,

    /// <summary>H12</summary>
    TooManyLessonsPerDay,
}

/// <param name="Lessons">The lessons that break the rule together. Empty when lessons are missing.</param>
/// <param name="AssignmentId">Set when the rule is about one assignment.</param>
public sealed record Violation(
    HardRule Rule,
    IReadOnlyList<ScheduledLesson> Lessons,
    long? AssignmentId = null);
