namespace SmartTimetable.Domain.Identity;

public static class RoleCodes
{
    public const string Teacher = "TEACHER";
    public const string AcademicManager = "ACADEMIC_MANAGER";
    public const string Principal = "PRINCIPAL";
    public const string SystemAdmin = "SYSTEM_ADMIN";

    public static readonly IReadOnlySet<string> All =
        new HashSet<string> { Teacher, AcademicManager, Principal, SystemAdmin };
}
