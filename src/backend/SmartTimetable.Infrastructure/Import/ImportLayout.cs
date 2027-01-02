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
        new("Mã", true, "TOAN", "Ngắn gọn, không có khoảng trắng."),
        new("Tên", true, "Toán", "Tên đầy đủ của môn."),
        new("Loại", true, "Văn hóa", "Chào cờ và Sinh hoạt lớp là hoạt động.", Choices: [.. SubjectKinds.Keys]),
        new("Phòng cần dùng", true, "Thường", "Môn cần phòng máy, phòng thí nghiệm thì chọn Chức năng.",
            Choices: [.. RoomNeeds.Keys]),
        new("Loại phòng", false, "", "Chỉ điền khi phòng cần dùng là Chức năng. Loại phòng phải có sẵn trên phần mềm."),
    ]);

    public static readonly ImportSheet Rooms = new("Phòng",
    [
        new("Mã", true, "P101", "Ngắn gọn, không có khoảng trắng."),
        new("Tên", true, "Phòng 101", "Tên đầy đủ của phòng."),
        new("Loại phòng", false, "", "Để trống nếu là phòng học thường. Loại phòng phải có sẵn trên phần mềm."),
    ]);

    public static readonly ImportSheet Teachers = new("Giáo viên",
    [
        new("Mã", true, "GV01", "Ngắn gọn, không có khoảng trắng."),
        new("Họ và tên", true, "Nguyễn Văn A", "Họ và tên của giáo viên."),
        new("Mã môn", true, "TOAN", "Mỗi giáo viên dạy một môn văn hóa, cho nhiều lớp."),
    ]);

    public static readonly ImportSheet Classes = new("Lớp",
    [
        new("Tên lớp", true, "10A1", "Tên lớp trong năm học của học kỳ này."),
        new("Khối", true, "10", "Số của khối.", Maximum: SchoolDataRules.MaxGrade),
        new("Mã GVCN", false, "GV01", "Mỗi giáo viên chủ nhiệm tối đa một lớp."),
        new("Mã phòng cố định", false, "P101", "Để trống nếu lớp không có phòng riêng."),
        new("Buổi học", true, "Sáng", "Theo các buổi có trong khung tiết học. Chỉnh riêng từng buổi trên phần mềm.",
            Choices: [.. Sessions.Keys]),
    ]);

    public static readonly ImportSheet Assignments = new("Phân công",
    [
        new("Tên lớp", true, "10A1", "Mỗi lớp và môn chỉ có một dòng."),
        new("Mã môn", true, "TOAN", "Mã trong mục Môn học."),
        new("Mã giáo viên", true, "GV01", "Chào cờ và Sinh hoạt lớp để trống thì lấy giáo viên chủ nhiệm."),
        new("Số tiết mỗi tuần", true, "4", "Số tiết của môn này trong một tuần.",
            Maximum: AssignmentRules.MaxLessonsPerWeek),
        new("Số cặp tiết đôi", false, "1", "Để trống nếu không cần tiết đôi.",
            Maximum: AssignmentRules.MaxLessonsPerWeek / 2),
        new("Tối đa tiết mỗi ngày", false, "2", "Để trống nếu không giới hạn.",
            Maximum: AssignmentRules.MaxLessonsPerDay),
    ]);

    public static readonly IReadOnlyList<ImportSheet> All = [Subjects, Rooms, Teachers, Classes, Assignments];
}
