using Microsoft.EntityFrameworkCore;
using SmartTimetable.Domain.Academic;
using SmartTimetable.Domain.Auditing;
using SmartTimetable.Infrastructure.Audit;
using SmartTimetable.Infrastructure.Changes;
using SmartTimetable.Infrastructure.Persistence;

namespace SmartTimetable.Infrastructure.Academic;

public sealed record SchoolYearValues(string Name, DateOnly StartDate, DateOnly EndDate, bool IsActive);

public sealed record SemesterValues(
    string Name,
    DateOnly StartDate,
    DateOnly EndDate,
    bool? ClassesHaveFixedRoom,
    TimetableVisibility TimetableVisibility);

/// <summary>School years, semesters and their weekly periods. Callers check the input first.</summary>
public sealed class SchoolCalendarService(
    SmartTimetableDbContext context, SchoolRuleService rules, AuditTrail audit)
{
    private const string YearNotFound = "school_year_not_found";
    private const string SemesterNotFound = "semester_not_found";
    private const string NameTaken = "name_taken";

    public Task<List<SchoolYear>> ListYearsAsync(CancellationToken cancellationToken) =>
        context.SchoolYears.AsNoTracking()
            .Include(year => year.Semesters)
            .OrderByDescending(year => year.StartDate)
            .ThenBy(year => year.Id)
            .ToListAsync(cancellationToken);

    public Task<SchoolYear?> FindYearAsync(long yearId, CancellationToken cancellationToken) =>
        context.SchoolYears.AsNoTracking()
            .Include(year => year.Semesters)
            .SingleOrDefaultAsync(year => year.Id == yearId, cancellationToken);

    public Task<Semester?> FindSemesterAsync(long semesterId, CancellationToken cancellationToken) =>
        SemestersWithWeek().AsNoTracking()
            .SingleOrDefaultAsync(semester => semester.Id == semesterId, cancellationToken);

    public async Task<ChangeResult> CreateYearAsync(
        long actorId, SchoolYearValues values, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        if (await context.SchoolYears.AnyAsync(year => year.Name == values.Name, cancellationToken))
        {
            return ChangeResult.Conflict(NameTaken);
        }

        var year = new SchoolYear
        {
            Name = values.Name,
            StartDate = values.StartDate,
            EndDate = values.EndDate,
            IsActive = values.IsActive,
        };
        context.SchoolYears.Add(year);
        await context.SaveChangesAsync(cancellationToken);
        audit.Add(AuditActions.SchoolYearCreated, actorId, nameof(SchoolYear), year.Id, newValue: values);
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ChangeResult.Done(year.Id);
    }

    public async Task<ChangeResult> ChangeYearAsync(
        long actorId, long yearId, SchoolYearValues values, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var year = await context.SchoolYears
            .Include(item => item.Semesters)
            .SingleOrDefaultAsync(item => item.Id == yearId, cancellationToken);
        if (year is null)
        {
            return ChangeResult.NotFound(YearNotFound);
        }

        if (await context.SchoolYears.AnyAsync(
            item => item.Id != yearId && item.Name == values.Name, cancellationToken))
        {
            return ChangeResult.Conflict(NameTaken);
        }

        if (year.Semesters.Any(semester => semester.StartDate < values.StartDate))
        {
            return ChangeResult.Invalid("startDate", "semester_outside");
        }

        if (year.Semesters.Any(semester => semester.EndDate > values.EndDate))
        {
            return ChangeResult.Invalid("endDate", "semester_outside");
        }

        var before = new SchoolYearValues(year.Name, year.StartDate, year.EndDate, year.IsActive);
        if (before != values)
        {
            year.Name = values.Name;
            year.StartDate = values.StartDate;
            year.EndDate = values.EndDate;
            year.IsActive = values.IsActive;
            audit.Add(AuditActions.SchoolYearChanged, actorId, nameof(SchoolYear), yearId, before, values);
        }

        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ChangeResult.Done(yearId);
    }

    /// <param name="copyFromId">
    /// A semester whose settings, week and school rules are taken over. Within one school year the settings, the teaching
    /// assignments and the pinned lessons of the classes are taken over as well.
    /// </param>
    public async Task<ChangeResult> CreateSemesterAsync(
        long actorId,
        long yearId,
        string name,
        DateOnly startDate,
        DateOnly endDate,
        long? copyFromId,
        CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var year = await context.SchoolYears
            .Include(item => item.Semesters)
            .SingleOrDefaultAsync(item => item.Id == yearId, cancellationToken);
        if (year is null)
        {
            return ChangeResult.NotFound(YearNotFound);
        }

        if (CheckInYear(year, null, name, startDate, endDate) is { } refusal)
        {
            return refusal;
        }

        var semester = new Semester { Name = name, StartDate = startDate, EndDate = endDate };
        if (copyFromId is { } sourceId)
        {
            if (await FindSemesterAsync(sourceId, cancellationToken) is not { } source)
            {
                return ChangeResult.Invalid("copyFromSemesterId", "unknown");
            }

            semester.ClassesHaveFixedRoom = source.ClassesHaveFixedRoom;
            semester.TimetableVisibility = source.TimetableVisibility;
            SetWeek(semester, TimesOf(source));
        }

        year.Semesters.Add(semester);
        await context.SaveChangesAsync(cancellationToken);
        await CopyClassSettingsAsync(copyFromId, semester, cancellationToken);
        if (copyFromId is not null)
        {
            await rules.CopyAsync(actorId, copyFromId.Value, semester.Id, cancellationToken);
        }

        audit.Add(
            AuditActions.SemesterCreated,
            actorId,
            nameof(Semester),
            semester.Id,
            newValue: new
            {
                SchoolYear = year.Name,
                Semester = ValuesOf(semester),
                Week = Summarize(semester),
                CopiedFromSemesterId = copyFromId,
            });
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ChangeResult.Done(semester.Id);
    }

    public async Task<ChangeResult> ChangeSemesterAsync(
        long actorId, long semesterId, int version, SemesterValues values, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var year = await context.SchoolYears
            .Include(item => item.Semesters)
            .SingleOrDefaultAsync(item => item.Semesters.Any(row => row.Id == semesterId), cancellationToken);
        if (year?.Semesters.Single(item => item.Id == semesterId) is not { } semester)
        {
            return ChangeResult.NotFound(SemesterNotFound);
        }

        if (semester.RowVersion != version)
        {
            return ChangeResult.Outdated;
        }

        if (CheckInYear(year, semester, values.Name, values.StartDate, values.EndDate) is { } refusal)
        {
            return refusal;
        }

        var before = ValuesOf(semester);
        if (before != values)
        {
            semester.Name = values.Name;
            semester.StartDate = values.StartDate;
            semester.EndDate = values.EndDate;
            semester.ClassesHaveFixedRoom = values.ClassesHaveFixedRoom;
            semester.TimetableVisibility = values.TimetableVisibility;
            audit.Add(AuditActions.SemesterChanged, actorId, nameof(Semester), semesterId, before, values);
        }

        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ChangeResult.Done(semesterId);
    }

    /// <summary>Replaces the whole week. Periods that stay keep their id.</summary>
    public async Task<ChangeResult> ChangeWeekAsync(
        long actorId,
        long semesterId,
        int version,
        IReadOnlyList<SessionTimes> sessions,
        CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var semester = await SemestersWithWeek()
            .SingleOrDefaultAsync(item => item.Id == semesterId, cancellationToken);
        if (semester is null)
        {
            return ChangeResult.NotFound(SemesterNotFound);
        }

        if (semester.RowVersion != version)
        {
            return ChangeResult.Outdated;
        }

        // Checked first, so that a pinned lesson never disappears without anybody noticing
        var removedSlots = semester.Sessions
            .SelectMany(session => session.Slots
                .Where(slot => slot.PeriodIndex > (sessions
                    .SingleOrDefault(row => row.DayOfWeek == session.DayOfWeek && row.Session == session.Session)
                    ?.Periods!.Count ?? 0)))
            .Select(slot => slot.Id)
            .ToList();
        if (await context.PinnedLessons.AnyAsync(
            lesson => removedSlots.Contains(lesson.TimeSlotId), cancellationToken))
        {
            return ChangeResult.Conflict("removed_period_has_pinned_lessons");
        }

        var before = Summarize(semester);
        await RemoveFromClassesAsync(semester, sessions, cancellationToken);
        SetWeek(semester, sessions);
        var after = Summarize(semester);
        if (!before.SequenceEqual(after))
        {
            // The periods belong to the semester, so changing them counts as changing it
            context.Entry(semester).Property(item => item.RowVersion).IsModified = true;
            audit.Add(AuditActions.TimeSlotsChanged, actorId, nameof(Semester), semesterId, before, after);
        }

        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ChangeResult.Done(semesterId);
    }

    private static ChangeResult? CheckInYear(
        SchoolYear year, Semester? current, string name, DateOnly startDate, DateOnly endDate)
    {
        var others = year.Semesters.Where(item => item != current).ToList();
        return others.Any(item => item.Name == name) ? ChangeResult.Conflict(NameTaken)
            : startDate < year.StartDate ? ChangeResult.Invalid("startDate", "outside_school_year")
            : endDate > year.EndDate ? ChangeResult.Invalid("endDate", "outside_school_year")
            : others.Any(item => startDate <= item.EndDate && item.StartDate <= endDate)
                ? ChangeResult.Invalid("startDate", "overlaps_semester")
            : null;
    }

    private static List<TeachingSession> DroppedSessions(Semester semester, IReadOnlyList<SessionTimes> wanted) =>
    [
        .. semester.Sessions.Where(
            item => !wanted.Any(row => row.DayOfWeek == item.DayOfWeek && row.Session == item.Session)),
    ];

    /// <summary>Classes can no longer have lessons in sessions that the school gives up.</summary>
    private async Task RemoveFromClassesAsync(
        Semester semester, IReadOnlyList<SessionTimes> wanted, CancellationToken cancellationToken)
    {
        var dropped = DroppedSessions(semester, wanted);
        if (dropped.Count == 0)
        {
            return;
        }

        foreach (var settings in await context.ClassSemesters
            .Include(item => item.AllowedSessions)
            .Where(item => item.SemesterId == semester.Id)
            .ToListAsync(cancellationToken))
        {
            foreach (var session in dropped.Where(settings.AllowedSessions.Contains))
            {
                settings.AllowedSessions.Remove(session);
                context.Entry(settings).Property(item => item.RowVersion).IsModified = true;
            }
        }

        // The links have to be gone before the sessions themselves
        await context.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Homeroom teachers and rooms that are no longer in use are left out. Assignments keep such a teacher, so
    /// that the missing lessons stay visible until somebody else is chosen.
    /// </summary>
    private async Task CopyClassSettingsAsync(
        long? sourceId, Semester semester, CancellationToken cancellationToken)
    {
        var rows = await context.ClassSemesters.AsNoTracking()
            .Include(item => item.AllowedSessions)
            .Where(item => item.SemesterId == sourceId
                && context.Classes.Any(row => row.Id == item.ClassId
                    && row.IsActive
                    && row.SchoolYearId == semester.SchoolYearId))
            .Select(item => new
            {
                Settings = item,
                TeacherIsActive = context.Teachers.Any(row => row.Id == item.HomeroomTeacherId && row.IsActive),
                RoomIsActive = context.Rooms.Any(row => row.Id == item.HomeRoomId && row.IsActive),
            })
            .ToListAsync(cancellationToken);
        var assignments = (await context.TeachingAssignments.AsNoTracking()
            .Where(item => item.SemesterId == sourceId && item.IsActive)
            .ToListAsync(cancellationToken))
            .ToLookup(item => item.ClassSemesterId);
        var pinned = (await context.PinnedLessons.AsNoTracking()
            .Where(item => item.TeachingAssignment.SemesterId == sourceId)
            .Select(item => new
            {
                item.TeachingAssignmentId,
                item.TimeSlotId,
                RoomId = context.Rooms.Any(room => room.Id == item.RoomId && room.IsActive) ? item.RoomId : null,
            })
            .ToListAsync(cancellationToken))
            .ToLookup(item => item.TeachingAssignmentId);
        var newSlots = await MatchSlotsAsync(sourceId, semester, cancellationToken);
        foreach (var row in rows)
        {
            var copy = new ClassSemester
            {
                ClassId = row.Settings.ClassId,
                SemesterId = semester.Id,
                HomeroomTeacherId = row.TeacherIsActive ? row.Settings.HomeroomTeacherId : null,
                HomeRoomId = row.RoomIsActive ? row.Settings.HomeRoomId : null,
            };
            foreach (var old in row.Settings.AllowedSessions)
            {
                copy.AllowedSessions.Add(semester.Sessions.Single(
                    session => session.DayOfWeek == old.DayOfWeek && session.Session == old.Session));
            }

            context.ClassSemesters.Add(copy);
            foreach (var old in assignments[row.Settings.Id])
            {
                var assignment = new TeachingAssignment
                {
                    ClassSemester = copy,
                    SubjectId = old.SubjectId,
                    TeacherId = old.TeacherId,
                    LessonsPerWeek = old.LessonsPerWeek,
                    DoublePeriodCount = old.DoublePeriodCount,
                    MaxLessonsPerDay = old.MaxLessonsPerDay,
                };
                context.TeachingAssignments.Add(assignment);
                context.PinnedLessons.AddRange(pinned[old.Id].Select(lesson => new PinnedLesson
                {
                    TeachingAssignment = assignment,
                    TimeSlotId = newSlots[lesson.TimeSlotId],
                    RoomId = lesson.RoomId,
                }));
            }
        }
    }

    /// <returns>For each period of the source the same period of the copy.</returns>
    private async Task<Dictionary<long, long>> MatchSlotsAsync(
        long? sourceId, Semester copy, CancellationToken cancellationToken)
    {
        var copies = copy.Sessions
            .SelectMany(session => session.Slots, (session, slot) => (session, slot))
            .ToDictionary(
                item => (item.session.DayOfWeek, item.session.Session, item.slot.PeriodIndex),
                item => item.slot.Id);
        var source = await SemestersWithWeek().AsNoTracking()
            .SingleOrDefaultAsync(semester => semester.Id == sourceId, cancellationToken);
        return (source?.Sessions ?? [])
            .SelectMany(session => session.Slots, (session, slot) => (session, slot))
            .ToDictionary(
                item => item.slot.Id,
                item => copies[(item.session.DayOfWeek, item.session.Session, item.slot.PeriodIndex)]);
    }

    private void SetWeek(Semester semester, IReadOnlyList<SessionTimes> wanted)
    {
        foreach (var old in DroppedSessions(semester, wanted))
        {
            context.RemoveRange(old.Slots);
            context.Remove(old);
            semester.Sessions.Remove(old);
        }

        foreach (var row in wanted)
        {
            var session = semester.Sessions.SingleOrDefault(
                item => item.DayOfWeek == row.DayOfWeek && item.Session == row.Session);
            if (session is null)
            {
                session = new TeachingSession { DayOfWeek = row.DayOfWeek, Session = row.Session!.Value };
                semester.Sessions.Add(session);
            }

            SetPeriods(session, row.Periods!);
        }
    }

    private void SetPeriods(TeachingSession session, IReadOnlyList<PeriodTimes> wanted)
    {
        foreach (var old in session.Slots.Where(slot => slot.PeriodIndex > wanted.Count).ToList())
        {
            context.Remove(old);
            session.Slots.Remove(old);
        }

        foreach (var (index, times) in wanted.Index())
        {
            var (start, end) = (times.Start!.Value, times.End!.Value);
            if (session.Slots.SingleOrDefault(slot => slot.PeriodIndex == index + 1) is { } slot)
            {
                slot.StartTime = start;
                slot.EndTime = end;
            }
            else
            {
                session.Slots.Add(new TimeSlot { PeriodIndex = index + 1, StartTime = start, EndTime = end });
            }
        }
    }

    private IQueryable<Semester> SemestersWithWeek() =>
        context.Semesters.Include(semester => semester.Sessions).ThenInclude(session => session.Slots);

    private static SemesterValues ValuesOf(Semester semester) => new(
        semester.Name,
        semester.StartDate,
        semester.EndDate,
        semester.ClassesHaveFixedRoom,
        semester.TimetableVisibility);

    private static List<SessionTimes> TimesOf(Semester semester) =>
    [
        .. semester.Sessions.Select(session => new SessionTimes(
            session.DayOfWeek,
            session.Session,
            [.. session.Slots.OrderBy(slot => slot.PeriodIndex)
                .Select(slot => new PeriodTimes(slot.StartTime, slot.EndTime))])),
    ];

    /// <summary>A short form of the week for the audit log.</summary>
    private static List<SessionSummary> Summarize(Semester semester) =>
    [
        .. semester.Sessions
            .OrderBy(session => session.DayOfWeek)
            .ThenBy(session => session.Session)
            .Select(session => new SessionSummary(
                session.DayOfWeek,
                session.Session,
                string.Join(", ", session.Slots
                    .OrderBy(slot => slot.PeriodIndex)
                    .Select(slot => $"{slot.StartTime:HH\\:mm}-{slot.EndTime:HH\\:mm}")))),
    ];

    private sealed record SessionSummary(int DayOfWeek, Session Session, string Periods);
}
