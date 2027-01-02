using SmartTimetable.Domain.Academic;

namespace SmartTimetable.Infrastructure.Import;

/// <param name="IsRequired">A new record needs a value. For an existing record an empty cell keeps the old one.</param>
/// <param name="Help">Explains the column in the template.</param>
/// <param name="Maximum">Only for columns with whole numbers from 1.</param>
/// <param name="Choices">Only for columns with a fixed set of words.</param>
public sealed record ImportColumn(
    string Title,
    bool IsRequired,
    string Example,
    string Help,
    int? Maximum = null,
    IReadOnlyCollection<string>? Choices = null);

public sealed record ImportSheet(string Name, IReadOnlyList<ImportColumn> Columns);

/// <summary>In which sessions of the week a class has lessons, as far as the semester has them.</summary>
public enum ClassSessions
{
    Morning,
    Afternoon,
    All,
}

/// <summary>The sheets and columns of an import file. The template and the reader both follow it.</summary>
public static class ImportLayout
{
    public const int MaxRows = 5_000;

    public static readonly IReadOnlyDictionary<string, SubjectKind> SubjectKinds = new Dictionary<string, SubjectKind>
    {
        ["Văn hóa"] = SubjectKind.Academic,
        ["Hoạt động"] = SubjectKind.Activity,
    };

    public static readonly IReadOnlyDictionary<string, RoomNeed> RoomNeeds = new Dictionary<string, RoomNeed>
    {
        ["Thường"] = RoomNeed.Standard,
        ["Chức năng"] = RoomNeed.Special,
        ["Không cần"] = RoomNeed.None,
    };

    public static readonly IReadOnlyDictionary<string, ClassSessions> Sessions = new Dictionary<string, ClassSessions>
    {
        ["Sáng"] = ClassSessions.Morning,
        ["Chiều"] = ClassSessions.Afternoon,
        ["Cả ngày"] = ClassSessions.All,
    };

    public static readonly ImportSheet Subjects = new("Môn học",
    [
        new(ImportColumns.Code, true, "TOAN", "Ngắn gọn, không có khoảng trắng."),
        new(ImportColumns.Name, true, "Toán", "Tên đầy đủ của môn."),
        new(ImportColumns.Kind, true, "Văn hóa", "Chào cờ và Sinh hoạt lớp là hoạt động.", Choices: [.. SubjectKinds.Keys]),
        new(ImportColumns.RoomNeed, true, "Thường", "Môn cần phòng máy, phòng thí nghiệm thì chọn Chức năng.",
            Choices: [.. RoomNeeds.Keys]),
        new(ImportColumns.RoomType, false, "", "Chỉ điền khi phòng cần dùng là Chức năng. Loại phòng phải có sẵn trên phần mềm."),
    ]);

    public static readonly ImportSheet Rooms = new("Phòng",
    [
        new(ImportColumns.Code, true, "P101", "Ngắn gọn, không có khoảng trắng."),
        new(ImportColumns.Name, true, "Phòng 101", "Tên đầy đủ của phòng."),
        new(ImportColumns.RoomType, false, "", "Để trống nếu là phòng học thường. Loại phòng phải có sẵn trên phần mềm."),
    ]);

    public static readonly ImportSheet Teachers = new("Giáo viên",
    [
        new(ImportColumns.Code, true, "GV01", "Ngắn gọn, không có khoảng trắng."),
        new(ImportColumns.FullName, true, "Nguyễn Văn A", "Họ và tên của giáo viên."),
        new(ImportColumns.SubjectCode, true, "TOAN", "Mỗi giáo viên dạy một môn văn hóa, cho nhiều lớp."),
    ]);

    public static readonly ImportSheet Classes = new("Lớp",
    [
        new(ImportColumns.ClassName, true, "10A1", "Tên lớp trong năm học của học kỳ này."),
        new(ImportColumns.Grade, true, "10", "Số của khối.", Maximum: SchoolDataRules.MaxGrade),
        new(ImportColumns.HomeroomTeacher, false, "GV01", "Mỗi giáo viên chủ nhiệm tối đa một lớp."),
        new(ImportColumns.HomeRoom, false, "P101", "Để trống nếu lớp không có phòng riêng."),
        new(ImportColumns.Sessions, true, "Sáng", "Theo các buổi có trong khung tiết học. Chỉnh riêng từng buổi trên phần mềm.",
            Choices: [.. Sessions.Keys]),
    ]);

    public static readonly ImportSheet Assignments = new("Phân công",
    [
        new(ImportColumns.ClassName, true, "10A1", "Mỗi lớp và môn chỉ có một dòng."),
        new(ImportColumns.SubjectCode, true, "TOAN", "Mã trong mục Môn học."),
        new(ImportColumns.TeacherCode, true, "GV01", "Chào cờ và Sinh hoạt lớp để trống thì lấy giáo viên chủ nhiệm."),
        new(ImportColumns.LessonsPerWeek, true, "4", "Số tiết của môn này trong một tuần.",
            Maximum: AssignmentRules.MaxLessonsPerWeek),
        new(ImportColumns.DoublePeriods, false, "1", "Để trống nếu không cần tiết đôi.",
            Maximum: AssignmentRules.MaxLessonsPerWeek / 2),
        new(ImportColumns.MaxPerDay, false, "2", "Để trống nếu không giới hạn.",
            Maximum: AssignmentRules.MaxLessonsPerDay),
    ]);

    public static readonly IReadOnlyList<ImportSheet> All = [Subjects, Rooms, Teachers, Classes, Assignments];
}
