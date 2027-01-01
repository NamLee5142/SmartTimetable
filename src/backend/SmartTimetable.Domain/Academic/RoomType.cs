namespace SmartTimetable.Domain.Academic;

/// <summary>A kind of special room, for example a computer room or a laboratory.</summary>
public sealed class RoomType
{
    public long Id { get; private set; }

    public required string Name { get; set; }
}
