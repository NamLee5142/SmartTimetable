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
