namespace SmartTimetable.Domain.Academic;

/// <summary>A class of one school year, for example 10A1.</summary>
public sealed class SchoolClass
{
    public long Id { get; private set; }

    public required long SchoolYearId { get; init; }

    public required string Name { get; set; }

    public required int Grade { get; set; }

    public bool IsActive { get; set; } = true;
}
