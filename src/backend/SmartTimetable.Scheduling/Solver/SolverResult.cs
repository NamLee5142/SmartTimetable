namespace SmartTimetable.Scheduling.Solver;

public enum SolverStatus
{
    /// <summary>A timetable was found and no better one exists.</summary>
    Optimal,

    /// <summary>A timetable was found, but a better one may exist.</summary>
    Feasible,

    /// <summary>It is proven that no timetable satisfies all mandatory rules.</summary>
    Infeasible,

    /// <summary>The solver stopped before it could decide.</summary>
    Unknown,

    /// <summary>The model itself is wrong. This is a programming error.</summary>
    ModelInvalid,
}

/// <param name="RoomId">Empty when the lesson needs no room.</param>
public sealed record ScheduledLesson(long AssignmentId, long SlotId, long? RoomId);

/// <param name="Lessons">Empty unless the status is optimal or feasible.</param>
public sealed record SolverResult(
    SolverStatus Status,
    IReadOnlyList<ScheduledLesson> Lessons,
    TimeSpan Duration);
