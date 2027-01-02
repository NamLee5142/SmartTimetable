using SmartTimetable.Domain.Academic;
using static SmartTimetable.Infrastructure.Import.ImportColumns;

namespace SmartTimetable.Infrastructure.Import;

/// <summary>The data of the school that an import is compared with.</summary>
/// <param name="Assignments">The assignments of the semester that are in use.</param>
/// <param name="OtherAssignments">
/// The academic assignments of other semesters that are in use, by teacher and subject.
/// </param>
internal sealed record SchoolData(
    IReadOnlyList<TeachingSession> Week,
    IReadOnlyList<RoomType> RoomTypes,
    IReadOnlyList<Subject> Subjects,
    IReadOnlyList<Room> Rooms,
    IReadOnlyList<Teacher> Teachers,
    IReadOnlyList<SchoolClass> Classes,
    IReadOnlyList<ClassSemester> Settings,
    IReadOnlyList<TeachingAssignment> Assignments,
    IReadOnlyList<(long TeacherId, long SubjectId)> OtherAssignments);

/// <summary>
/// Works out what a file changes and checks the same rules as the screens. Rules between records are checked
/// for the state after the import, so one file may for example exchange two homeroom teachers.
/// </summary>
internal sealed class ImportPlanner
{
    private readonly SchoolData _school;
    private readonly ImportErrors _errors;
    private readonly Dictionary<string, PlannedSubject> _subjects;
    private readonly Dictionary<string, PlannedRoom> _rooms;
    private readonly Dictionary<string, PlannedTeacher> _teachers;
    private readonly Dictionary<string, PlannedClass> _classes;
    private readonly Dictionary<(PlannedClass, PlannedSubject), PlannedAssignment> _assignments;

    /// <param name="errors">What the reader found. Those cells get no second error.</param>
    public ImportPlanner(SchoolData school, IEnumerable<ImportError> errors)
    {
        _school = school;
        _errors = new ImportErrors(errors);

        var types = school.RoomTypes.ToDictionary(type => type.Id);
        _subjects = Existing(school.Subjects, subject => new PlannedSubject(subject.Code)
        {
            Existing = subject,
            Name = subject.Name,
            Kind = subject.Kind,
            RoomNeed = subject.RoomNeed,
            RoomType = subject.RoomTypeId is { } type ? types[type] : null,
        }).ToDictionary(subject => subject.Code);
        _rooms = Existing(school.Rooms, room => new PlannedRoom(room.Code)
        {
            Existing = room,
            Name = room.Name,
            RoomType = room.RoomTypeId is { } type ? types[type] : null,
        }).ToDictionary(room => room.Code);

        var subjects = _subjects.Values.ToDictionary(subject => subject.Existing!.Id);
        _teachers = Existing(school.Teachers, teacher => new PlannedTeacher(teacher.Code)
        {
            Existing = teacher,
            FullName = teacher.FullName,
            Subject = subjects[teacher.SubjectId],
        }).ToDictionary(teacher => teacher.Code);

        var teachers = _teachers.Values.ToDictionary(teacher => teacher.Existing!.Id);
        var rooms = _rooms.Values.ToDictionary(room => room.Existing!.Id);
        var settingsOfClass = school.Settings.ToDictionary(settings => settings.ClassId);
        _classes = Existing(school.Classes, item =>
        {
            var settings = settingsOfClass.GetValueOrDefault(item.Id);
            return new PlannedClass(item.Name)
            {
                Existing = item,
                Settings = settings,
                Week = school.Week,
                Grade = item.Grade,
                HomeroomTeacher = settings?.HomeroomTeacherId is { } teacher ? teachers[teacher] : null,
                HomeRoom = settings?.HomeRoomId is { } room ? rooms[room] : null,
                Sessions = settings is null ? null : [.. settings.AllowedSessions],
            };
        }).ToDictionary(item => item.Name, StringComparer.OrdinalIgnoreCase);

        var classes = _classes.Values.Where(item => item.Settings is not null)
            .ToDictionary(item => item.Settings!.Id);
        _assignments = Existing(school.Assignments, item =>
            new PlannedAssignment(classes[item.ClassSemesterId], subjects[item.SubjectId])
            {
                Existing = item,
                Teacher = teachers[item.TeacherId],
                LessonsPerWeek = item.LessonsPerWeek,
                DoublePeriodCount = item.DoublePeriodCount,
                MaxLessonsPerDay = item.MaxLessonsPerDay,
            }).ToDictionary(item => (item.Class, item.Subject));
    }

    public ImportPlan Plan(ImportFile file)
    {
        foreach (var row in WithoutRepeated(file.Subjects, row => CodeOf(row.Code), ImportLayout.Subjects, Code))
        {
            Plan(row);
        }

        foreach (var row in WithoutRepeated(file.Rooms, row => CodeOf(row.Code), ImportLayout.Rooms, Code))
        {
            Plan(row);
        }

        foreach (var row in WithoutRepeated(file.Teachers, row => CodeOf(row.Code), ImportLayout.Teachers, Code))
        {
            Plan(row);
        }

        var oldHomeroomTeachers = _classes.Values.ToDictionary(item => item, item => item.HomeroomTeacher);
        foreach (var row in WithoutRepeated(
            file.Classes, row => row.Name?.ToUpperInvariant(), ImportLayout.Classes, ClassName))
        {
            Plan(row);
        }

        CheckHomeroomTeachers();
        foreach (var row in WithoutRepeated(
            file.Assignments,
            row => row.ClassName is null || row.SubjectCode is null
                ? null
                : $"{CodeOf(row.SubjectCode)} {row.ClassName.ToUpperInvariant()}",
            ImportLayout.Assignments,
            SubjectCode))
        {
            Plan(row);
        }

        foreach (var (item, oldTeacher) in oldHomeroomTeachers)
        {
            TransferActivities(item, oldTeacher);
        }

        CheckSubjectsOfTeachers();
        return Summarize();
    }

    private static List<T> Existing<TRecord, T>(IEnumerable<TRecord> records, Func<TRecord, T> plan)
        where T : Planned
    {
        var planned = records.Select(plan).ToList();
        planned.ForEach(item => item.Remember());
        return planned;
    }

    private static string? CodeOf(string? code) =>
        code is null ? null : SchoolDataRules.NormalizeCode(code);

    /// <summary>Reports rows for the same record, and goes on with the first of them.</summary>
    private IEnumerable<T> WithoutRepeated<T>(
        IReadOnlyList<T> rows, Func<T, string?> keyOf, ImportSheet sheet, string column)
        where T : IImportRow
    {
        var groups = rows.GroupBy(keyOf).ToList();
        foreach (var row in groups.Where(group => group.Key is not null && group.Count() > 1)
            .SelectMany(group => group))
        {
            _errors.Check("repeated", sheet, row.Row, column);
        }

        return groups.SelectMany(group => group.Key is null ? group.AsEnumerable() : group.Take(1));
    }

    private void Plan(SubjectRow row)
    {
        var sheet = ImportLayout.Subjects;
        if (!_errors.Check(SchoolDataRules.CheckCode(row.Code), sheet, row.Row, Code))
        {
            return;
        }

        var subject = Use(_subjects, CodeOf(row.Code)!, code => new PlannedSubject(code), row.Row);
        _errors.Check(subject.IsActive ? null : "inactive", sheet, row.Row, Code);
        subject.Name = Checked(row.Name, subject.Name, SchoolDataRules.CheckName, sheet, row.Row, Name);
        if (subject.IsNew)
        {
            subject.Kind = row.Kind;
            _errors.Check(row.Kind is null ? "required" : null, sheet, row.Row, Kind);
        }
        else if (row.Kind is not null)
        {
            _errors.Check(row.Kind == subject.Kind ? null : "cannot_change", sheet, row.Row, Kind);
        }

        subject.RoomNeed = row.RoomNeed ?? subject.RoomNeed;
        _errors.Check(subject.RoomNeed is null ? "required" : null, sheet, row.Row, ImportColumns.RoomNeed);
        var isSpecial = subject.RoomNeed == Domain.Academic.RoomNeed.Special;
        var type = FindRoomType(row.RoomType, sheet, row.Row);
        if (row.RoomType is not null && subject.RoomNeed is not null && !isSpecial)
        {
            _errors.Check("not_allowed", sheet, row.Row, ImportColumns.RoomType);
        }

        // A subject that no longer needs a special room also loses its room type
        subject.RoomType = isSpecial ? type ?? subject.RoomType : null;
        _errors.Check(
            isSpecial && subject.RoomType is null ? "required" : null, sheet, row.Row, ImportColumns.RoomType);
    }

    private void Plan(RoomRow row)
    {
        var sheet = ImportLayout.Rooms;
        if (!_errors.Check(SchoolDataRules.CheckCode(row.Code), sheet, row.Row, Code))
        {
            return;
        }

        var room = Use(_rooms, CodeOf(row.Code)!, code => new PlannedRoom(code), row.Row);
        _errors.Check(room.IsActive ? null : "inactive", sheet, row.Row, Code);
        room.Name = Checked(row.Name, room.Name, SchoolDataRules.CheckName, sheet, row.Row, Name);
        room.RoomType = FindRoomType(row.RoomType, sheet, row.Row) ?? room.RoomType;
    }

    private void Plan(TeacherRow row)
    {
        var sheet = ImportLayout.Teachers;
        if (!_errors.Check(SchoolDataRules.CheckCode(row.Code), sheet, row.Row, Code))
        {
            return;
        }

        var teacher = Use(_teachers, CodeOf(row.Code)!, code => new PlannedTeacher(code), row.Row);
        _errors.Check(teacher.IsActive ? null : "inactive", sheet, row.Row, Code);
        teacher.FullName = Checked(
            row.FullName, teacher.FullName, SchoolDataRules.CheckName, sheet, row.Row, FullName);
        var old = teacher.Subject;
        teacher.Subject = Find(_subjects, CodeOf(row.SubjectCode), old, sheet, row.Row, SubjectCode);
        if (teacher.Subject is null)
        {
            _errors.Check(row.SubjectCode is null ? "required" : null, sheet, row.Row, SubjectCode);
        }
        else if (teacher.Subject != old)
        {
            _errors.Check(
                teacher.Subject.Kind == SubjectKind.Activity ? "not_academic"
                    : !teacher.Subject.IsActive ? "inactive"
                    : null,
                sheet,
                row.Row,
                SubjectCode);
        }
    }

    private void Plan(ClassRow row)
    {
        var sheet = ImportLayout.Classes;
        if (!_errors.Check(SchoolDataRules.CheckClassName(row.Name), sheet, row.Row, ClassName))
        {
            return;
        }

        var item = Use(_classes, row.Name!, name => new PlannedClass(name) { Week = _school.Week }, row.Row);
        _errors.Check(item.IsActive ? null : "inactive", sheet, row.Row, ClassName);
        item.Grade = row.Grade ?? item.Grade;
        _errors.Check(SchoolDataRules.CheckGrade(item.Grade), sheet, row.Row, Grade);

        var oldTeacher = item.HomeroomTeacher;
        item.HomeroomTeacher = Find(
            _teachers, CodeOf(row.HomeroomTeacherCode), oldTeacher, sheet, row.Row, HomeroomTeacher);
        if (item.HomeroomTeacher is { IsActive: false } && item.HomeroomTeacher != oldTeacher)
        {
            _errors.Check("inactive", sheet, row.Row, HomeroomTeacher);
        }

        var oldRoom = item.HomeRoom;
        item.HomeRoom = Find(_rooms, CodeOf(row.HomeRoomCode), oldRoom, sheet, row.Row, HomeRoom);
        if (item.HomeRoom is { IsActive: false } && item.HomeRoom != oldRoom)
        {
            _errors.Check("inactive", sheet, row.Row, HomeRoom);
        }

        if (row.Sessions is { } sessions)
        {
            item.Sessions = PlannedClass.SessionsOf(_school.Week, sessions);
            _errors.Check(item.Sessions.Count == 0 ? "not_in_week" : null, sheet, row.Row, Sessions);
        }

        _errors.Check(item.Sessions is null ? "required" : null, sheet, row.Row, Sessions);
    }

    private void Plan(AssignmentRow row)
    {
        var sheet = ImportLayout.Assignments;
        _errors.Check(row.ClassName is null ? "required" : null, sheet, row.Row, ClassName);
        _errors.Check(row.SubjectCode is null ? "required" : null, sheet, row.Row, SubjectCode);
        var item = Find(_classes, row.ClassName, null, sheet, row.Row, ClassName);
        var subject = Find(_subjects, CodeOf(row.SubjectCode), null, sheet, row.Row, SubjectCode);
        if (item is not null)
        {
            _errors.Check(
                !item.IsActive ? "inactive"
                    : item.Row is null && item.Settings is null ? "not_set_up"
                    : null,
                sheet,
                row.Row,
                ClassName);
        }

        _errors.Check(subject is { IsActive: false } ? "inactive" : null, sheet, row.Row, SubjectCode);

        // Without both the teacher and the numbers can still be checked, so the person sees all mistakes at once
        var assignment = item is not null && subject is not null
            ? _assignments.GetValueOrDefault((item, subject))
            : null;
        var isNew = assignment is null;
        if (item is not null && subject is not null)
        {
            _assignments[(item, subject)] = assignment ??= new PlannedAssignment(item, subject);
            assignment.Row = row.Row;
        }

        var oldTeacher = assignment?.Teacher;
        var teacher = Find(_teachers, CodeOf(row.TeacherCode), oldTeacher, sheet, row.Row, TeacherCode);
        if (row.TeacherCode is null && isNew && subject?.Kind is { } kind)
        {
            teacher = kind == SubjectKind.Activity ? item?.HomeroomTeacher : null;
            if (kind == SubjectKind.Academic || (item is not null && teacher is null))
            {
                _errors.Check(
                    kind == SubjectKind.Academic ? "required" : "no_homeroom_teacher", sheet, row.Row, TeacherCode);
            }
        }

        if (teacher is { IsActive: false } && teacher != oldTeacher)
        {
            _errors.Check("inactive", sheet, row.Row, TeacherCode);
        }

        var lessons = row.LessonsPerWeek ?? assignment?.LessonsPerWeek;
        var pairs = row.DoublePeriodCount ?? assignment?.DoublePeriodCount;
        var maximum = row.MaxLessonsPerDay ?? assignment?.MaxLessonsPerDay;
        _errors.Check(AssignmentRules.CheckLessonsPerWeek(lessons), sheet, row.Row, LessonsPerWeek);
        _errors.Check(AssignmentRules.CheckDoublePeriods(pairs, lessons), sheet, row.Row, DoublePeriods);
        _errors.Check(AssignmentRules.CheckMaxPerDay(maximum, pairs), sheet, row.Row, MaxPerDay);
        if (assignment is not null)
        {
            assignment.Teacher = teacher;
            assignment.HasOwnTeacher = row.TeacherCode is not null;
            assignment.LessonsPerWeek = lessons;
            assignment.DoublePeriodCount = pairs;
            assignment.MaxLessonsPerDay = maximum;
        }
    }

    /// <summary>A teacher is homeroom teacher of at most one class of the semester.</summary>
    private void CheckHomeroomTeachers()
    {
        foreach (var item in _classes.Values
            .Where(item => item.HomeroomTeacher is not null)
            .GroupBy(item => item.HomeroomTeacher)
            .Where(group => group.Count() > 1)
            .SelectMany(group => group)
            .Where(item => item.Row is not null))
        {
            _errors.Check("taken", ImportLayout.Classes, item.Row!.Value, HomeroomTeacher);
        }
    }

    /// <summary>
    /// The same rule as on the screen: a new homeroom teacher takes over the activities of the old one, or all of
    /// them when the class had none. An assignment whose teacher is in the file keeps that teacher.
    /// </summary>
    private void TransferActivities(PlannedClass item, PlannedTeacher? oldTeacher)
    {
        if (item.HomeroomTeacher is null || item.HomeroomTeacher == oldTeacher)
        {
            return;
        }

        foreach (var assignment in _assignments.Values.Where(assignment =>
            assignment.Class == item
            && !assignment.IsNew
            && !assignment.HasOwnTeacher
            && assignment.Subject.Kind == SubjectKind.Activity
            && (oldTeacher is null || assignment.Teacher == oldTeacher)))
        {
            assignment.Teacher = item.HomeroomTeacher;
        }
    }

    /// <summary>Academic subjects are taught only by teachers of that subject.</summary>
    private void CheckSubjectsOfTeachers()
    {
        foreach (var item in _assignments.Values.Where(item =>
            item.Subject.Kind == SubjectKind.Academic
            && item.Teacher?.Subject is not null
            && item.Teacher.Subject != item.Subject))
        {
            if (item.HasOwnTeacher)
            {
                _errors.Check("other_subject", ImportLayout.Assignments, item.Row!.Value, TeacherCode);
            }
            else if (item.Teacher!.Row is { } row)
            {
                _errors.Check("has_assignments", ImportLayout.Teachers, row, SubjectCode);
            }
        }

        var others = _school.OtherAssignments.ToLookup(item => item.TeacherId, item => item.SubjectId);
        foreach (var teacher in _teachers.Values.Where(teacher =>
            teacher is { Row: not null, Existing: not null, Subject: not null }
            && others[teacher.Existing.Id].Any(subject => subject != teacher.Subject.Existing?.Id)))
        {
            _errors.Check("has_assignments", ImportLayout.Teachers, teacher.Row!.Value, SubjectCode);
        }
    }

    private ImportPlan Summarize()
    {
        IReadOnlyList<(ImportSheet Sheet, IEnumerable<Planned> Records)> sheets =
        [
            (ImportLayout.Subjects, _subjects.Values),
            (ImportLayout.Rooms, _rooms.Values),
            (ImportLayout.Teachers, _teachers.Values),
            (ImportLayout.Classes, _classes.Values),
            (ImportLayout.Assignments, _assignments.Values),
        ];
        var summaries = new List<ImportSheetSummary>();
        var changes = new List<ImportChange>();
        foreach (var (sheet, records) in sheets)
        {
            var compared = records.Select(record => (record.Row, Change: record.Compare())).ToList();
            var changed = compared.Select(item => item.Change).OfType<ImportChange>()
                .OrderBy(change => change.Row ?? int.MaxValue)
                .ThenBy(change => change.Name, StringComparer.Ordinal)
                .ToList();
            summaries.Add(new ImportSheetSummary(
                sheet.Name,
                changed.Count(change => change.IsNew),
                changed.Count(change => !change.IsNew),
                compared.Count(item => item.Row is not null && item.Change is null)));
            changes.AddRange(changed);
        }

        return new ImportPlan(_errors.ToList(), summaries, changes);
    }

    private static T Use<T>(Dictionary<string, T> records, string key, Func<string, T> create, int row)
        where T : Planned
    {
        if (!records.TryGetValue(key, out var record))
        {
            records[key] = record = create(key);
        }

        record.Row = row;
        return record;
    }

    /// <returns>The record with the key, or the old one for an empty cell.</returns>
    private T? Find<T>(
        Dictionary<string, T> records, string? key, T? old, ImportSheet sheet, int row, string column)
        where T : Planned
    {
        if (key is null)
        {
            return old;
        }

        var found = records.GetValueOrDefault(key);
        _errors.Check(found is null ? "unknown" : null, sheet, row, column);
        return found;
    }

    private RoomType? FindRoomType(string? name, ImportSheet sheet, int row)
    {
        if (name is null)
        {
            return null;
        }

        var found = _school.RoomTypes.SingleOrDefault(
            type => string.Equals(type.Name, name, StringComparison.OrdinalIgnoreCase));
        _errors.Check(found is null ? "unknown" : null, sheet, row, ImportColumns.RoomType);
        return found;
    }

    /// <returns>The typed value, or the old one for an empty cell.</returns>
    private string? Checked(
        string? typed, string? old, Func<string?, string?> check, ImportSheet sheet, int row, string column)
    {
        var value = typed ?? old;
        _errors.Check(value is null ? "required" : check(value), sheet, row, column);
        return value;
    }
}
