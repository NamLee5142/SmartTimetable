namespace SmartTimetable.Domain.Academic;

public sealed class SchoolYear
{
    public long Id { get; private set; }

    public required string Name { get; set; }

    public required DateOnly StartDate { get; set; }

    public required DateOnly EndDate { get; set; }

    public bool IsActive { get; set; } = true;

    public ICollection<Semester> Semesters { get; } = [];
}
