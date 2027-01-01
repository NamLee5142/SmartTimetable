namespace SmartTimetable.Domain.Academic;

public sealed class Subject
{
    public long Id { get; init; }

    public required string Code { get; set; }

    public required string Name { get; set; }

    /// <summary>Never changes, because teachers and assignments rely on it.</summary>
    public required SubjectKind Kind { get; init; }

    public required RoomNeed RoomNeed { get; set; }

    /// <summary>Only for subjects that need a special room.</summary>
    public long? RoomTypeId { get; set; }

    public bool IsActive { get; set; } = true;
}
