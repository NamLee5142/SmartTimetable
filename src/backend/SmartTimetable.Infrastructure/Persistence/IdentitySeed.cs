using SmartTimetable.Domain.Identity;

namespace SmartTimetable.Infrastructure.Persistence;

/// <summary>
/// The roles, permissions and their links that every database contains.
/// Existing ids must never change. After an edit, create a new migration.
/// </summary>
internal static class IdentitySeed
{
    public static readonly Role[] Roles =
    [
        new() { Id = 1, Code = RoleCodes.Teacher, Name = "Giáo viên" },
        new() { Id = 2, Code = RoleCodes.AcademicManager, Name = "Giáo vụ" },
        new() { Id = 3, Code = RoleCodes.Principal, Name = "Hiệu trưởng" },
        new() { Id = 4, Code = RoleCodes.SystemAdmin, Name = "Quản trị hệ thống" },
    ];

    public static readonly Permission[] Permissions =
    [
        Permission(1, PermissionCodes.AcademicRead, "Xem dữ liệu trường"),
        Permission(2, PermissionCodes.AcademicManage, "Quản lý dữ liệu trường"),
        Permission(3, PermissionCodes.UsersRead, "Xem tài khoản"),
        Permission(4, PermissionCodes.UsersManage, "Quản lý tài khoản"),
        Permission(5, PermissionCodes.TeacherRequestsSubmit, "Gửi yêu cầu giáo viên"),
        Permission(6, PermissionCodes.TeacherRequestsReadOwn, "Xem yêu cầu giáo viên của mình"),
        Permission(7, PermissionCodes.TeacherRequestsReadAll, "Xem mọi yêu cầu giáo viên"),
        Permission(8, PermissionCodes.TeacherRequestsReview, "Xét yêu cầu giáo viên"),
        Permission(9, PermissionCodes.ConstraintsRead, "Xem ràng buộc xếp lịch"),
        Permission(10, PermissionCodes.ConstraintsManage, "Quản lý ràng buộc xếp lịch"),
        Permission(11, PermissionCodes.SchedulingRead, "Xem các lần xếp lịch"),
        Permission(12, PermissionCodes.SchedulingRun, "Chạy xếp lịch"),
        Permission(13, PermissionCodes.SchedulingCancel, "Hủy xếp lịch"),
        Permission(14, PermissionCodes.TimetableReadPublished, "Xem thời khóa biểu đã công bố"),
        Permission(15, PermissionCodes.TimetableReadPreview, "Xem trước thời khóa biểu đã duyệt"),
        Permission(16, PermissionCodes.TimetableReadAll, "Xem mọi thời khóa biểu, kể cả bản nháp"),
        Permission(17, PermissionCodes.TimetableEditDraft, "Sửa thời khóa biểu nháp"),
        Permission(18, PermissionCodes.TimetableApprove, "Duyệt thời khóa biểu"),
        Permission(19, PermissionCodes.TimetablePublish, "Công bố thời khóa biểu"),
        Permission(20, PermissionCodes.ReportsRead, "Xem báo cáo"),
        Permission(21, PermissionCodes.AuditRead, "Xem nhật ký"),
        Permission(22, PermissionCodes.SystemConfigure, "Cấu hình hệ thống"),
        Permission(23, PermissionCodes.BackupCreate, "Sao lưu dữ liệu"),
        Permission(24, PermissionCodes.BackupRestore, "Khôi phục dữ liệu"),
    ];

    /// <summary>The administrator deliberately gets no business permission.</summary>
    private static readonly Dictionary<string, string[]> PermissionsOfRole = new()
    {
        [RoleCodes.Teacher] =
        [
            PermissionCodes.TeacherRequestsSubmit,
            PermissionCodes.TeacherRequestsReadOwn,
            PermissionCodes.TimetableReadPublished,
            PermissionCodes.TimetableReadPreview,
        ],
        [RoleCodes.AcademicManager] =
        [
            PermissionCodes.AcademicRead,
            PermissionCodes.AcademicManage,
            PermissionCodes.TeacherRequestsReadAll,
            PermissionCodes.TeacherRequestsReview,
            PermissionCodes.ConstraintsRead,
            PermissionCodes.ConstraintsManage,
            PermissionCodes.SchedulingRead,
            PermissionCodes.SchedulingRun,
            PermissionCodes.SchedulingCancel,
            PermissionCodes.TimetableReadPublished,
            PermissionCodes.TimetableReadPreview,
            PermissionCodes.TimetableReadAll,
            PermissionCodes.TimetableEditDraft,
            PermissionCodes.TimetableApprove,
            PermissionCodes.TimetablePublish,
            PermissionCodes.ReportsRead,
            PermissionCodes.AuditRead,
        ],
        [RoleCodes.Principal] =
        [
            PermissionCodes.TimetableReadPublished,
            PermissionCodes.ReportsRead,
        ],
        [RoleCodes.SystemAdmin] =
        [
            PermissionCodes.UsersRead,
            PermissionCodes.UsersManage,
            PermissionCodes.SystemConfigure,
            PermissionCodes.BackupCreate,
            PermissionCodes.BackupRestore,
        ],
    };

    /// <summary>Rows of the table that links roles and permissions.</summary>
    public static IEnumerable<object> RolePermissions =>
        from role in Roles
        from code in PermissionsOfRole[role.Code]
        select new { RoleId = role.Id, PermissionId = Permissions.Single(item => item.Code == code).Id };

    private static Permission Permission(long id, string code, string description) =>
        new() { Id = id, Code = code, Description = description };
}
