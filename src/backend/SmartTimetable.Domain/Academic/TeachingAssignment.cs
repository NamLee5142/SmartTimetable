using SmartTimetable.Domain.Common;

namespace SmartTimetable.Domain.Academic;

/// <summary>One teacher gives one subject to one class for a whole semester.</summary>
public sealed class TeachingAssignment : IVersioned
{
    public long Id { get; private set; }

    public long SemesterId { get; private set; }

    public long ClassSemesterId { get; private set; }

    /// <summary>The class together with the semester.</summary>
    public required ClassSemester ClassSemester { get; init; }

    public required long SubjectId { get; init; }

    public Subject? Subject { get; private set; }

    public required long TeacherId { get; set; }

    public required int LessonsPerWeek { get; set; }

    /// <summary>How many pairs of consecutive lessons are wanted. Empty means the rule does not apply.</summary>
    public int? DoublePeriodCount { get; set; }

    /// <summary>Empty means the rule does not apply.</summary>
    public int? MaxLessonsPerDay { get; set; }

    public bool IsActive { get; set; } = true;

    public int RowVersion { get; private set; } = 1;
}
