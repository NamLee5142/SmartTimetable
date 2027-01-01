namespace SmartTimetable.Domain.Academic;

public enum Session
{
    Morning,
    Afternoon,
}

public enum SubjectKind
{
    /// <summary>A teacher teaches exactly one academic subject.</summary>
    Academic,

    /// <summary>Flag ceremony or class meeting. Does not count as a subject of the teacher.</summary>
    Activity,
}

public enum RoomNeed
{
    Standard,
    Special,
    None,
}

public enum TimetableVisibility
{
    /// <summary>Teachers see the timetable of the whole school.</summary>
    School,

    /// <summary>Teachers see their own timetable and those of their classes.</summary>
    Related,
}
