namespace SmartTimetable.Domain.Identity;

public static class PermissionCodes
{
    public const string AcademicRead = "academic.read";
    public const string AcademicManage = "academic.manage";
    public const string UsersRead = "users.read";
    public const string UsersManage = "users.manage";
    public const string TeacherRequestsSubmit = "teacher_requests.submit";
    public const string TeacherRequestsReadOwn = "teacher_requests.read_own";
    public const string TeacherRequestsReadAll = "teacher_requests.read_all";
    public const string TeacherRequestsReview = "teacher_requests.review";
    public const string ConstraintsRead = "constraints.read";
    public const string ConstraintsManage = "constraints.manage";
    public const string SchedulingRead = "scheduling.read";
    public const string SchedulingRun = "scheduling.run";
    public const string SchedulingCancel = "scheduling.cancel";
    public const string TimetableReadPublished = "timetable.read_published";
    public const string TimetableReadPreview = "timetable.read_preview";
    public const string TimetableReadAll = "timetable.read_all";
    public const string TimetableEditDraft = "timetable.edit_draft";
    public const string TimetableApprove = "timetable.approve";
    public const string TimetablePublish = "timetable.publish";
    public const string ReportsRead = "reports.read";
    public const string AuditRead = "audit.read";
    public const string SystemConfigure = "system.configure";
    public const string BackupCreate = "backup.create";
    public const string BackupRestore = "backup.restore";
}
