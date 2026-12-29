using SmartTimetable.Domain.Common;

namespace SmartTimetable.Domain.Academic;

/// <summary>The period a timetable is made for. All scheduling settings belong to one semester.</summary>
public sealed class Semester : IVersioned
{
    public long Id { get; private set; }

    public long SchoolYearId { get; private set; }

    public required string Name { get; set; }

    public required DateOnly StartDate { get; set; }

    public required DateOnly EndDate { get; set; }

    /// <summary>"Do classes have fixed rooms?" Empty while the question has not been answered.</summary>
    public bool? ClassesHaveFixedRoom { get; set; }

    public TimetableVisibility TimetableVisibility { get; set; } = TimetableVisibility.School;

    public int RowVersion { get; private set; } = 1;

    public ICollection<TeachingSession> Sessions { get; } = [];
}
