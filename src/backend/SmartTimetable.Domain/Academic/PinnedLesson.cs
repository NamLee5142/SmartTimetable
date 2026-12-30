namespace SmartTimetable.Domain.Academic;

/// <summary>A lesson that the Academic Manager has fixed to a period. The solver has to keep it there.</summary>
public sealed class PinnedLesson
{
    public long Id { get; private set; }

    public long TeachingAssignmentId { get; private set; }

    public required TeachingAssignment TeachingAssignment { get; init; }

    public required long TimeSlotId { get; init; }

    /// <summary>Empty to leave the choice of the room to the solver.</summary>
    public long? RoomId { get; init; }
}
