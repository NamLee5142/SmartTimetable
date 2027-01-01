using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SmartTimetable.Domain.Academic;
using SmartTimetable.Domain.Identity;
using SmartTimetable.Infrastructure.Persistence;

namespace SmartTimetable.Infrastructure.Audit;

/// <summary>
/// Audit records point to other records by id. This finds the names those records have today,
/// by the type of the record and its id.
/// </summary>
internal sealed class AuditNames(SmartTimetableDbContext context)
{
    /// <summary>The properties of audited values that hold an id.</summary>
    private static readonly Dictionary<string, string> TypeOfProperty = new()
    {
        ["classId"] = nameof(SchoolClass),
        ["copiedFromSemesterId"] = nameof(Semester),
        ["homeRoomId"] = nameof(Room),
        ["homeroomTeacherId"] = nameof(Teacher),
        ["roomId"] = nameof(Room),
        ["roomTypeId"] = nameof(RoomType),
        ["semesterId"] = nameof(Semester),
        ["subjectId"] = nameof(Subject),
        ["subjectIds"] = nameof(Subject),
        ["teacherId"] = nameof(Teacher),
        ["timeSlotId"] = nameof(TimeSlot),
    };

    private readonly Dictionary<string, HashSet<long>> _wanted = [];

    public void Want(string? type, long? id)
    {
        if (type is null || id is null)
        {
            return;
        }

        if (!_wanted.TryGetValue(type, out var ids))
        {
            _wanted[type] = ids = [];
        }

        ids.Add(id.Value);
    }

    /// <param name="json">An audited value. Every id in it is looked up.</param>
    public void WantAllIn(string? json)
    {
        if (json is not null)
        {
            using var document = JsonDocument.Parse(json);
            Collect(document.RootElement, null);
        }
    }

    public async Task<Dictionary<string, Dictionary<long, string>>> FindAsync(CancellationToken cancellationToken)
    {
        var names = new Dictionary<string, Dictionary<long, string>>();
        foreach (var (type, ids) in _wanted)
        {
            if (Query(type, [.. ids]) is { } query)
            {
                names[type] = await query.ToDictionaryAsync(item => item.Id, item => item.Name, cancellationToken);
            }
        }

        return names;
    }

    private void Collect(JsonElement value, string? property)
    {
        switch (value.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var item in value.EnumerateObject())
                {
                    Collect(item.Value, item.Name);
                }

                break;
            case JsonValueKind.Array:
                foreach (var item in value.EnumerateArray())
                {
                    Collect(item, property);
                }

                break;

            // School rules keep their parameters as JSON inside a text
            case JsonValueKind.String when property == "parameters":
                WantAllIn(value.GetString());
                break;
            case JsonValueKind.Number when property is not null && TypeOfProperty.TryGetValue(property, out var type):
                Want(type, value.GetInt64());
                break;
        }
    }

    private IQueryable<Named>? Query(string type, long[] ids) => type switch
    {
        nameof(User) => context.Users
            .Where(user => ids.Contains(user.Id))
            .Select(user => new Named(user.Id, user.Username)),
        nameof(SchoolYear) => context.SchoolYears
            .Where(year => ids.Contains(year.Id))
            .Select(year => new Named(year.Id, year.Name)),
        nameof(Semester) =>
            from semester in context.Semesters
            join year in context.SchoolYears on semester.SchoolYearId equals year.Id
            where ids.Contains(semester.Id)
            select new Named(semester.Id, semester.Name + ", " + year.Name),
        nameof(RoomType) => context.RoomTypes
            .Where(roomType => ids.Contains(roomType.Id))
            .Select(roomType => new Named(roomType.Id, roomType.Name)),
        nameof(Room) => context.Rooms
            .Where(room => ids.Contains(room.Id))
            .Select(room => new Named(room.Id, room.Code)),
        nameof(Subject) => context.Subjects
            .Where(subject => ids.Contains(subject.Id))
            .Select(subject => new Named(subject.Id, subject.Name)),
        nameof(Teacher) => context.Teachers
            .Where(teacher => ids.Contains(teacher.Id))
            .Select(teacher => new Named(teacher.Id, teacher.Code + " " + teacher.FullName)),
        nameof(SchoolClass) =>
            from item in context.Classes
            join year in context.SchoolYears on item.SchoolYearId equals year.Id
            where ids.Contains(item.Id)
            select new Named(item.Id, item.Name + " (" + year.Name + ")"),
        nameof(TeachingAssignment) =>
            from assignment in context.TeachingAssignments
            join item in context.Classes on assignment.ClassSemester.ClassId equals item.Id
            join semester in context.Semesters on assignment.SemesterId equals semester.Id
            join year in context.SchoolYears on semester.SchoolYearId equals year.Id
            where ids.Contains(assignment.Id)
            select new Named(
                assignment.Id,
                assignment.Subject!.Name + " " + item.Name + " (" + semester.Name + ", " + year.Name + ")"),
        nameof(SchoolRule) =>
            from rule in context.SchoolRules
            join semester in context.Semesters on rule.SemesterId equals semester.Id
            join year in context.SchoolYears on semester.SchoolYearId equals year.Id
            where ids.Contains(rule.Id)
            select new Named(rule.Id, rule.RuleCode + " (" + semester.Name + ", " + year.Name + ")"),
        nameof(TimeSlot) =>
            from session in context.Set<TeachingSession>()
            from slot in session.Slots
            where ids.Contains(slot.Id)
            select new Named(slot.Id, PlaceOf(session.DayOfWeek, session.Session, slot.PeriodIndex)),
        _ => null,
    };

    /// <summary>Codes instead of words, for example "1 MORNING 3". The screen turns them into text.</summary>
    private static string PlaceOf(int dayOfWeek, Session session, int period) =>
        $"{dayOfWeek} {session.ToString().ToUpperInvariant()} {period}";

    private sealed record Named(long Id, string Name);
}
