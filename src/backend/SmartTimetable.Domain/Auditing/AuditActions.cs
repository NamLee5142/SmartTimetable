namespace SmartTimetable.Domain.Auditing;

public static class AuditActions
{
    public const string SetupCompleted = "SETUP_COMPLETED";
    public const string LoginSucceeded = "LOGIN_SUCCEEDED";
    public const string LoginFailed = "LOGIN_FAILED";
    public const string AccountLocked = "ACCOUNT_LOCKED";
    public const string PasswordChanged = "PASSWORD_CHANGED";
    public const string LoggedOut = "LOGGED_OUT";
}
