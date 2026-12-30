using SmartTimetable.Domain.Common;
using SmartTimetable.Domain.Identity;

namespace SmartTimetable.Domain.Academic;

/// <summary>Teaches exactly one academic subject, to any number of classes.</summary>
public sealed class Teacher : IVersioned
{
    public long Id { get; private set; }

    public required string Code { get; set; }

    public required string FullName { get; set; }

    public required long SubjectId { get; set; }

    public long? UserId { get; private set; }

    /// <summary>The account the teacher signs in with, if there is one.</summary>
    public User? User { get; set; }

    public bool IsActive { get; set; } = true;

    public int RowVersion { get; private set; } = 1;
}
