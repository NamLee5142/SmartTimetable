using Microsoft.EntityFrameworkCore;
using SmartTimetable.Domain.Academic;
using SmartTimetable.Domain.Auditing;
using SmartTimetable.Infrastructure.Audit;
using SmartTimetable.Infrastructure.Changes;
using SmartTimetable.Infrastructure.Persistence;

namespace SmartTimetable.Infrastructure.Academic;

public sealed record ClassValues(string Name, int Grade, bool IsActive);

public sealed record ClassSettingsValues(
    long? HomeroomTeacherId, long? HomeRoomId, IReadOnlyCollection<long> AllowedSessionIds);

/// <param name="Settings">Empty while the class has not been set up for the semester.</param>
public sealed record ClassWithSettings(SchoolClass Class, ClassSemester? Settings);

/// <summary>Classes and their settings in each semester. Callers check the input first.</summary>
public sealed class ClassService(SmartTimetableDbContext context, AuditTrail audit)
{
    private const string ClassNotFound = "class_not_found";

    /// <summary>10A2 comes before 10A10.</summary>
    public async Task<IReadOnlyList<SchoolClass>> ListAsync(long yearId, CancellationToken cancellationToken) =>
    [
        .. (await context.Classes.AsNoTracking()
            .Where(item => item.SchoolYearId == yearId)
            .ToListAsync(cancellationToken))
            .OrderBy(item => item.Grade)
            .ThenBy(item => item.Name.Length)
            .ThenBy(item => item.Name, StringComparer.Ordinal),
    ];

    /// <returns>All classes of the school year of the semester, or nothing for an unknown semester.</returns>
    public async Task<IReadOnlyList<ClassWithSettings>?> ListSettingsAsync(
        long semesterId, CancellationToken cancellationToken)
    {
        var semester = await context.Semesters.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == semesterId, cancellationToken);
        if (semester is null)
        {
            return null;
        }

        var settings = await context.ClassSemesters.AsNoTracking()
            .Include(item => item.AllowedSessions)
            .Where(item => item.SemesterId == semesterId)
            .ToDictionaryAsync(item => item.ClassId, cancellationToken);
        var classes = await ListAsync(semester.SchoolYearId, cancellationToken);
        return [.. classes.Select(item => new ClassWithSettings(item, settings.GetValueOrDefault(item.Id)))];
    }

    public async Task<ChangeResult> CreateAsync(
        long actorId, long yearId, ClassValues values, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        if (!await context.SchoolYears.AnyAsync(year => year.Id == yearId, cancellationToken))
        {
            return ChangeResult.NotFound("school_year_not_found");
        }

        if (await IsNameTakenAsync(yearId, null, values.Name, cancellationToken))
        {
            return ChangeResult.Conflict("name_taken");
        }

        var created = new SchoolClass
        {
            SchoolYearId = yearId,
            Name = values.Name,
            Grade = values.Grade,
            IsActive = values.IsActive,
        };
        context.Classes.Add(created);
        await context.SaveChangesAsync(cancellationToken);
        audit.Add(AuditActions.ClassCreated, actorId, nameof(SchoolClass), created.Id, newValue: values);
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ChangeResult.Done(created.Id);
    }

    public async Task<ChangeResult> ChangeAsync(
        long actorId, long classId, ClassValues values, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var changed = await context.Classes.SingleOrDefaultAsync(item => item.Id == classId, cancellationToken);
        if (changed is null)
        {
            return ChangeResult.NotFound(ClassNotFound);
        }

        if (await IsNameTakenAsync(changed.SchoolYearId, classId, values.Name, cancellationToken))
        {
            return ChangeResult.Conflict("name_taken");
        }

        var before = new ClassValues(changed.Name, changed.Grade, changed.IsActive);
        if (before != values)
        {
            changed.Name = values.Name;
            changed.Grade = values.Grade;
            changed.IsActive = values.IsActive;
            audit.Add(AuditActions.ClassChanged, actorId, nameof(SchoolClass), classId, before, values);
        }

        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ChangeResult.Done(classId);
    }

    /// <param name="version">0 when the class has not been set up for the semester.</param>
    public async Task<ChangeResult> SaveSettingsAsync(
        long actorId,
        long semesterId,
        long classId,
        int version,
        ClassSettingsValues values,
        CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var semester = await context.Semesters
            .Include(item => item.Sessions)
            .SingleOrDefaultAsync(item => item.Id == semesterId, cancellationToken);
        if (semester is null)
        {
            return ChangeResult.NotFound("semester_not_found");
        }

        if (!await context.Classes.AnyAsync(
            item => item.Id == classId && item.SchoolYearId == semester.SchoolYearId, cancellationToken))
        {
            return ChangeResult.NotFound(ClassNotFound);
        }

        var all = await context.ClassSemesters
            .Include(item => item.AllowedSessions)
            .Where(item => item.SemesterId == semesterId)
            .ToListAsync(cancellationToken);
        var settings = all.SingleOrDefault(item => item.ClassId == classId);
        if ((settings?.RowVersion ?? 0) != version)
        {
            return ChangeResult.Outdated;
        }

        if (values.HomeroomTeacherId is { } teacherId)
        {
            if (all.Any(item => item != settings && item.HomeroomTeacherId == teacherId))
            {
                return ChangeResult.Invalid("homeroomTeacherId", "taken");
            }

            if (settings?.HomeroomTeacherId != teacherId
                && !await context.Teachers.AnyAsync(
                    item => item.Id == teacherId && item.IsActive, cancellationToken))
            {
                return ChangeResult.Invalid("homeroomTeacherId", "unknown");
            }
        }

        if (values.HomeRoomId is { } roomId
            && settings?.HomeRoomId != roomId
            && !await context.Rooms.AnyAsync(item => item.Id == roomId && item.IsActive, cancellationToken))
        {
            return ChangeResult.Invalid("homeRoomId", "unknown");
        }

        var sessions = semester.Sessions.Where(item => values.AllowedSessionIds.Contains(item.Id)).ToList();
        if (sessions.Count != values.AllowedSessionIds.Distinct().Count())
        {
            return ChangeResult.Invalid("allowedSessionIds", "unknown");
        }

        var before = settings is null ? null : Summarize(settings);
        if (settings is null)
        {
            settings = new ClassSemester { ClassId = classId, SemesterId = semesterId };
            context.ClassSemesters.Add(settings);
        }

        await TransferActivitiesAsync(actorId, settings, values.HomeroomTeacherId, cancellationToken);
        settings.HomeroomTeacherId = values.HomeroomTeacherId;
        settings.HomeRoomId = values.HomeRoomId;
        foreach (var session in settings.AllowedSessions.Except(sessions).ToList())
        {
            settings.AllowedSessions.Remove(session);
        }

        foreach (var session in sessions.Except(settings.AllowedSessions).ToList())
        {
            settings.AllowedSessions.Add(session);
        }

        var after = Summarize(settings);
        if (before is not null && !before.IsSameAs(after))
        {
            // Links to sessions are separate rows, so the version has to grow explicitly
            context.Entry(settings).Property(item => item.RowVersion).IsModified = true;
        }

        if (before is null || !before.IsSameAs(after))
        {
            audit.Add(AuditActions.ClassSettingsChanged, actorId, nameof(SchoolClass), classId, before, after);
        }

        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ChangeResult.Done(settings.Id);
    }

    /// <summary>
    /// Flag ceremony and class meeting follow the homeroom teacher. A new one takes over those of the old one,
    /// or all of them when the class had none. The Academic Manager changes back what should stay.
    /// </summary>
    private async Task TransferActivitiesAsync(
        long actorId, ClassSemester settings, long? newTeacherId, CancellationToken cancellationToken)
    {
        var oldTeacherId = settings.HomeroomTeacherId;
        if (newTeacherId is not { } teacherId || teacherId == oldTeacherId)
        {
            return;
        }

        foreach (var assignment in await context.TeachingAssignments
            .Include(item => item.ClassSemester)
            .Where(item => item.ClassSemesterId == settings.Id
                && item.TeacherId != teacherId
                && (oldTeacherId == null || item.TeacherId == oldTeacherId)
                && item.IsActive
                && item.Subject!.Kind == SubjectKind.Activity)
            .ToListAsync(cancellationToken))
        {
            var before = AssignmentSummary.Of(assignment);
            assignment.TeacherId = teacherId;
            audit.Add(
                AuditActions.AssignmentChanged,
                actorId,
                nameof(TeachingAssignment),
                assignment.Id,
                before,
                AssignmentSummary.Of(assignment));
        }
    }

    private async Task<bool> IsNameTakenAsync(
        long yearId, long? classId, string name, CancellationToken cancellationToken) =>
        (await context.Classes
            .Where(item => item.SchoolYearId == yearId && item.Id != classId)
            .Select(item => item.Name)
            .ToListAsync(cancellationToken))
        .Contains(name, StringComparer.OrdinalIgnoreCase);

    private static SettingsSummary Summarize(ClassSemester settings) => new(
        settings.SemesterId,
        settings.HomeroomTeacherId,
        settings.HomeRoomId,
        [
            .. settings.AllowedSessions
                .OrderBy(session => session.DayOfWeek)
                .ThenBy(session => session.Session)
                .Select(session => new SessionName(session.DayOfWeek, session.Session)),
        ]);

    private sealed record SessionName(int DayOfWeek, Session Session);

    private sealed record SettingsSummary(
        long SemesterId, long? HomeroomTeacherId, long? HomeRoomId, IReadOnlyList<SessionName> AllowedSessions)
    {
        public bool IsSameAs(SettingsSummary other) =>
            HomeroomTeacherId == other.HomeroomTeacherId
            && HomeRoomId == other.HomeRoomId
            && AllowedSessions.SequenceEqual(other.AllowedSessions);
    }
}
