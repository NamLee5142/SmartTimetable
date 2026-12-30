namespace SmartTimetable.Domain.Academic;

public sealed class Room
{
    public long Id { get; private set; }

    public required string Code { get; set; }

    public required string Name { get; set; }

    /// <summary>Empty for an ordinary classroom.</summary>
    public long? RoomTypeId { get; set; }

    public bool IsActive { get; set; } = true;
}
