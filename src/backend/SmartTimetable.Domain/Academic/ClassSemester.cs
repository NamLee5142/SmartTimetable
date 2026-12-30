using SmartTimetable.Domain.Common;

namespace SmartTimetable.Domain.Academic;

/// <summary>The settings of a class in one semester.</summary>
public sealed class ClassSemester : IVersioned
{
    public long Id { get; private set; }

    public required long ClassId { get; init; }

    public required long SemesterId { get; init; }

    public long? HomeroomTeacherId { get; set; }

    /// <summary>Used when the classes of the semester have fixed rooms.</summary>
    public long? HomeRoomId { get; set; }

    public int RowVersion { get; private set; } = 1;

    /// <summary>The mornings and afternoons in which the class may have lessons.</summary>
    public ICollection<TeachingSession> AllowedSessions { get; } = [];
}
