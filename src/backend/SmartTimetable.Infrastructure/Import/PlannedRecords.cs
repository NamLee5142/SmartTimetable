using System.Globalization;
using SmartTimetable.Domain.Academic;

namespace SmartTimetable.Infrastructure.Import;

/// <summary>
/// A record as it will be after the import. Records that are not in the file are planned too, unchanged,
/// so that rows can point to them and the rules can be checked for the final state.
/// </summary>
internal abstract class Planned
{
    private IReadOnlyList<string?>? _before;

    /// <summary>Where the record is in the file, if it is.</summary>
    public int? Row { get; set; }

    public bool IsNew => _before is null;

    public abstract ImportSheet Sheet { get; }

    public abstract string Title { get; }

    /// <summary>The values in the order of the columns and in the words of the file.</summary>
    protected abstract IReadOnlyList<string?> Values { get; }

    /// <summary>Call this for an existing record before anything changes.</summary>
    public void Remember() => _before = Values;

    /// <returns>Nothing when the import leaves the record as it is.</returns>
    public ImportChange? Compare()
    {
        var changed = Values
            .Select((value, index) => new ImportValue(Sheet.Columns[index].Title, _before?[index], value))
            .Where(value => value.Old != value.New)
            .ToList();
        return changed.Count == 0 ? null : new ImportChange(Sheet.Name, Row, Title, IsNew, changed);
    }

    protected static string? Text(int? number) => number?.ToString(CultureInfo.InvariantCulture);

    protected static string? Word<T>(IReadOnlyDictionary<string, T> words, T? value)
        where T : struct => value is null ? null : words.First(word => word.Value.Equals(value)).Key;
}

internal sealed class PlannedSubject(string code) : Planned
{
    public Subject? Existing { get; init; }

    public string Code { get; } = code;

    public string? Name { get; set; }

    public SubjectKind? Kind { get; set; }

    public RoomNeed? RoomNeed { get; set; }

    public RoomType? RoomType { get; set; }

    public bool IsActive => Existing?.IsActive ?? true;

    public override ImportSheet Sheet => ImportLayout.Subjects;

    public override string Title => Code;

    protected override IReadOnlyList<string?> Values =>
    [
        Code,
        Name,
        Word(ImportLayout.SubjectKinds, Kind),
        Word(ImportLayout.RoomNeeds, RoomNeed),
        RoomType?.Name,
    ];
}

internal sealed class PlannedRoom(string code) : Planned
{
    public Room? Existing { get; init; }

    public string Code { get; } = code;

    public string? Name { get; set; }

    public RoomType? RoomType { get; set; }

    public bool IsActive => Existing?.IsActive ?? true;

    public override ImportSheet Sheet => ImportLayout.Rooms;

    public override string Title => Code;

    protected override IReadOnlyList<string?> Values => [Code, Name, RoomType?.Name];
}

internal sealed class PlannedTeacher(string code) : Planned
{
    public Teacher? Existing { get; init; }

    public string Code { get; } = code;

    public string? FullName { get; set; }

    public PlannedSubject? Subject { get; set; }

    public bool IsActive => Existing?.IsActive ?? true;

    public override ImportSheet Sheet => ImportLayout.Teachers;

    public override string Title => Code;

    protected override IReadOnlyList<string?> Values => [Code, FullName, Subject?.Code];
}

internal sealed class PlannedClass(string name) : Planned
{
    public SchoolClass? Existing { get; init; }

    /// <summary>Empty while the class has not been set up for the semester.</summary>
    public ClassSemester? Settings { get; init; }

    public string Name { get; } = name;

    public int? Grade { get; set; }

    public PlannedTeacher? HomeroomTeacher { get; set; }

    public PlannedRoom? HomeRoom { get; set; }

    /// <summary>Empty when neither the file nor the school says when the class has lessons.</summary>
    public IReadOnlyList<TeachingSession>? Sessions { get; set; }

    /// <summary>All sessions of the semester.</summary>
    public required IReadOnlyList<TeachingSession> Week { get; init; }

    public bool IsActive => Existing?.IsActive ?? true;

    public override ImportSheet Sheet => ImportLayout.Classes;

    public override string Title => Name;

    protected override IReadOnlyList<string?> Values =>
        [Name, Text(Grade), HomeroomTeacher?.Code, HomeRoom?.Code, DescribeSessions()];

    public static IReadOnlyList<TeachingSession> SessionsOf(
        IReadOnlyList<TeachingSession> week, ClassSessions sessions) =>
    [
        .. week.Where(item => sessions == ClassSessions.All
            || item.Session == (sessions == ClassSessions.Morning ? Session.Morning : Session.Afternoon)),
    ];

    private string? DescribeSessions()
    {
        if (Sessions is null)
        {
            return null;
        }

        var chosen = Sessions.Select(session => session.Id).ToHashSet();
        foreach (var (word, sessions) in ImportLayout.Sessions)
        {
            if (chosen.Count > 0 && chosen.SetEquals(SessionsOf(Week, sessions).Select(session => session.Id)))
            {
                return word;
            }
        }

        return $"Chọn riêng {chosen.Count} buổi";
    }
}

internal sealed class PlannedAssignment(PlannedClass schoolClass, PlannedSubject subject) : Planned
{
    public TeachingAssignment? Existing { get; init; }

    public PlannedClass Class { get; } = schoolClass;

    public PlannedSubject Subject { get; } = subject;

    public PlannedTeacher? Teacher { get; set; }

    /// <summary>The file names the teacher, so the teacher does not follow the homeroom teacher.</summary>
    public bool HasOwnTeacher { get; set; }

    public int? LessonsPerWeek { get; set; }

    public int? DoublePeriodCount { get; set; }

    public int? MaxLessonsPerDay { get; set; }

    public override ImportSheet Sheet => ImportLayout.Assignments;

    public override string Title => $"{Class.Name}, {Subject.Code}";

    protected override IReadOnlyList<string?> Values =>
    [
        Class.Name,
        Subject.Code,
        Teacher?.Code,
        Text(LessonsPerWeek),
        Text(DoublePeriodCount),
        Text(MaxLessonsPerDay),
    ];
}
