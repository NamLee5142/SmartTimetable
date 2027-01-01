namespace SmartTimetable.Domain.Auditing;

public static class AuditActions
{
    public const string SetupCompleted = "SETUP_COMPLETED";
    public const string LoginSucceeded = "LOGIN_SUCCEEDED";
    public const string LoginFailed = "LOGIN_FAILED";
    public const string AccountLocked = "ACCOUNT_LOCKED";
    public const string PasswordChanged = "PASSWORD_CHANGED";
    public const string LoggedOut = "LOGGED_OUT";
    public const string UserCreated = "USER_CREATED";
    public const string UserNameChanged = "USER_NAME_CHANGED";
    public const string UserActivated = "USER_ACTIVATED";
    public const string UserDeactivated = "USER_DEACTIVATED";
    public const string UserRolesChanged = "USER_ROLES_CHANGED";
    public const string PasswordReset = "PASSWORD_RESET";
    public const string SchoolYearCreated = "SCHOOL_YEAR_CREATED";
    public const string SchoolYearChanged = "SCHOOL_YEAR_CHANGED";
    public const string SemesterCreated = "SEMESTER_CREATED";
    public const string SemesterChanged = "SEMESTER_CHANGED";
    public const string TimeSlotsChanged = "TIME_SLOTS_CHANGED";
    public const string RoomTypeCreated = "ROOM_TYPE_CREATED";
    public const string RoomTypeChanged = "ROOM_TYPE_CHANGED";
    public const string RoomCreated = "ROOM_CREATED";
    public const string RoomChanged = "ROOM_CHANGED";
    public const string SubjectCreated = "SUBJECT_CREATED";
    public const string SubjectChanged = "SUBJECT_CHANGED";
    public const string TeacherCreated = "TEACHER_CREATED";
    public const string TeacherChanged = "TEACHER_CHANGED";
    public const string ClassCreated = "CLASS_CREATED";
    public const string ClassChanged = "CLASS_CHANGED";
    public const string ClassSettingsChanged = "CLASS_SETTINGS_CHANGED";
    public const string AssignmentCreated = "TEACHING_ASSIGNMENT_CREATED";
    public const string AssignmentChanged = "TEACHING_ASSIGNMENT_CHANGED";
    public const string LessonPinned = "LESSON_PINNED";
    public const string LessonUnpinned = "LESSON_UNPINNED";
    public const string SchoolRuleChanged = "SCHOOL_RULE_CHANGED";
}
