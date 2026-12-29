namespace SmartTimetable.Domain.Academic;

/// <summary>One period of a session. Lessons point to it, so changed times keep the same record.</summary>
public sealed class TimeSlot
{
    public long Id { get; private set; }

    public long DaySessionId { get; private set; }

    /// <summary>Counts from 1 in every session.</summary>
    public required int PeriodIndex { get; init; }

    public required TimeOnly StartTime { get; set; }

    public required TimeOnly EndTime { get; set; }
}
