namespace SmartTimetable.Domain.Academic;

/// <summary>One morning or afternoon of the week in which the school teaches.</summary>
public sealed class TeachingSession
{
    public long Id { get; private set; }

    public long SemesterId { get; private set; }

    /// <summary>1 is Monday, 7 is Sunday.</summary>
    public required int DayOfWeek { get; init; }

    public required Session Session { get; init; }

    public ICollection<TimeSlot> Slots { get; } = [];
}
