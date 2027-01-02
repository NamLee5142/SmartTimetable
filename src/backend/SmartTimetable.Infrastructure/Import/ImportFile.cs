using SmartTimetable.Domain.Academic;

namespace SmartTimetable.Infrastructure.Import;

public interface IImportRow
{
    /// <summary>The row number that Excel shows.</summary>
    int Row { get; }
}

public sealed record SubjectRow(
    int Row, string? Code, string? Name, SubjectKind? Kind, RoomNeed? RoomNeed, string? RoomType) : IImportRow;

public sealed record RoomRow(int Row, string? Code, string? Name, string? RoomType) : IImportRow;

public sealed record TeacherRow(int Row, string? Code, string? FullName, string? SubjectCode) : IImportRow;

public sealed record ClassRow(
    int Row, string? Name, int? Grade, string? HomeroomTeacherCode, string? HomeRoomCode, ClassSessions? Sessions) : IImportRow;

public sealed record AssignmentRow(
    int Row,
    string? ClassName,
    string? SubjectCode,
    string? TeacherCode,
    int? LessonsPerWeek,
    int? DoublePeriodCount,
    int? MaxLessonsPerDay) : IImportRow;

/// <summary>What a person typed, not yet compared with the data of the school. Empty cells hold nothing.</summary>
public sealed record ImportFile(
    IReadOnlyList<SubjectRow> Subjects,
    IReadOnlyList<RoomRow> Rooms,
    IReadOnlyList<TeacherRow> Teachers,
    IReadOnlyList<ClassRow> Classes,
    IReadOnlyList<AssignmentRow> Assignments);

/// <summary>Where a mistake is, and its code. Without a sheet it concerns the whole file.</summary>
public sealed record ImportError(string Code, string? Sheet = null, int? Row = null, string? Column = null);

/// <param name="File">Empty when the file cannot be read at all.</param>
public sealed record ImportReadResult(ImportFile? File, IReadOnlyList<ImportError> Errors);
