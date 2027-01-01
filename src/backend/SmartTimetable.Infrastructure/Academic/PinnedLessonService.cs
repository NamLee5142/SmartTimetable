using Microsoft.EntityFrameworkCore;
using SmartTimetable.Domain.Academic;
using SmartTimetable.Domain.Auditing;
using SmartTimetable.Infrastructure.Audit;
using SmartTimetable.Infrastructure.Changes;
using SmartTimetable.Infrastructure.Persistence;

namespace SmartTimetable.Infrastructure.Academic;

/// <param name="Problem">Why the lesson cannot take place, for example after a change of the teacher.</param>
public sealed record PinnedLessonRow(PinnedLesson Lesson, string? Problem);

/// <param name="Refused">Assignments that were left out, with the reason.</param>
public sealed record PinSubjectResult(int Pinned, IReadOnlyList<(TeachingAssignment Assignment, string Code)> Refused);

/// <summary>Lessons fixed to a period, for example the flag ceremony of the whole school.</summary>
public sealed class PinnedLessonService(SmartTimetableDbContext context, AuditTrail audit)
{
    /// <returns>The pinned lessons, or nothing for an unknown semester.</returns>
    public async Task<IReadOnlyList<PinnedLessonRow>?> ListAsync(long semesterId, CancellationToken cancellationToken)
    {
        if (await LoadCheckAsync(semesterId, cancellationToken) is not { } check)
        {
            return null;
        }

        var lessons = await LoadLessonsAsync(semesterId, cancellationToken);
        return [.. lessons.Select(lesson => new PinnedLessonRow(lesson, check.FindProblem(lesson, lessons)?.Code))];
    }

    public async Task<ChangeResult> PinAsync(
        long actorId,
        long semesterId,
        long assignmentId,
        long timeSlotId,
        long? roomId,
        CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        if (await LoadCheckAsync(semesterId, cancellationToken) is not { } check)
        {
            return ChangeResult.NotFound("semester_not_found");
        }

        var assignment = await ActiveAssignments(semesterId)
            .SingleOrDefaultAsync(item => item.Id == assignmentId, cancellationToken);
        if (assignment is null)
        {
            return ChangeResult.Invalid("teachingAssignmentId", "unknown");
        }

        if (!check.HasSlot(timeSlotId))
        {
            return ChangeResult.Invalid("timeSlotId", "unknown");
        }

        var lesson = new PinnedLesson { TeachingAssignment = assignment, TimeSlotId = timeSlotId, RoomId = roomId };
        if (check.FindProblem(lesson, await LoadLessonsAsync(semesterId, cancellationToken)) is { } problem)
        {
            return ChangeResult.Invalid(problem.Field, problem.Code);
        }

        Add(actorId, lesson);
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ChangeResult.Done(lesson.Id);
    }

    /// <summary>
    /// Pins one lesson of the subject in every class that can have it at this time. The other classes are
    /// reported, for example afternoon classes when the period is in the morning.
    /// </summary>
    public async Task<(ChangeResult Change, PinSubjectResult? Result)> PinSubjectAsync(
        long actorId, long semesterId, long subjectId, long timeSlotId, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        if (await LoadCheckAsync(semesterId, cancellationToken) is not { } check)
        {
            return (ChangeResult.NotFound("semester_not_found"), null);
        }

        if (!check.HasSlot(timeSlotId))
        {
            return (ChangeResult.Invalid("timeSlotId", "unknown"), null);
        }

        var assignments = await ActiveAssignments(semesterId)
            .Where(item => item.SubjectId == subjectId)
            .OrderBy(item => item.Id)
            .ToListAsync(cancellationToken);
        if (assignments.Count == 0)
        {
            return (ChangeResult.Invalid("subjectId", "not_assigned"), null);
        }

        var lessons = await LoadLessonsAsync(semesterId, cancellationToken);
        var refused = new List<(TeachingAssignment, string)>();
        foreach (var assignment in assignments)
        {
            var lesson = new PinnedLesson { TeachingAssignment = assignment, TimeSlotId = timeSlotId };
            if (check.FindProblem(lesson, lessons) is { } problem)
            {
                refused.Add((assignment, problem.Code));
                continue;
            }

            lessons.Add(lesson);
            Add(actorId, lesson);
        }

        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return (ChangeResult.Done(subjectId), new PinSubjectResult(assignments.Count - refused.Count, refused));
    }

    public async Task<ChangeResult> UnpinAsync(long actorId, long lessonId, CancellationToken cancellationToken)
    {
        var lesson = await context.PinnedLessons
            .Include(item => item.TeachingAssignment)
            .SingleOrDefaultAsync(item => item.Id == lessonId, cancellationToken);
        if (lesson is null)
        {
            return ChangeResult.NotFound("pinned_lesson_not_found");
        }

        Remove(actorId, [lesson]);
        await context.SaveChangesAsync(cancellationToken);
        return ChangeResult.Done(lessonId);
    }

    /// <summary>Takes back what <see cref="PinSubjectAsync"/> did.</summary>
    public async Task<ChangeResult> UnpinSubjectAsync(
        long actorId, long semesterId, long subjectId, long timeSlotId, CancellationToken cancellationToken)
    {
        Remove(actorId, await context.PinnedLessons
            .Include(item => item.TeachingAssignment)
            .Where(item => item.TeachingAssignment.SemesterId == semesterId
                && item.TeachingAssignment.SubjectId == subjectId
                && item.TimeSlotId == timeSlotId)
            .ToListAsync(cancellationToken));
        await context.SaveChangesAsync(cancellationToken);
        return ChangeResult.Done(semesterId);
    }

    /// <summary>Used when an assignment ends. The caller saves the change.</summary>
    internal async Task RemoveForAssignmentAsync(
        long actorId, long assignmentId, CancellationToken cancellationToken) =>
        Remove(actorId, await context.PinnedLessons
            .Include(item => item.TeachingAssignment)
            .Where(item => item.TeachingAssignmentId == assignmentId)
            .ToListAsync(cancellationToken));

    private void Add(long actorId, PinnedLesson lesson)
    {
        context.PinnedLessons.Add(lesson);
        audit.Add(
            AuditActions.LessonPinned,
            actorId,
            nameof(TeachingAssignment),
            lesson.TeachingAssignment.Id,
            newValue: new { lesson.TimeSlotId, lesson.RoomId });
    }

    private void Remove(long actorId, IReadOnlyList<PinnedLesson> lessons)
    {
        context.PinnedLessons.RemoveRange(lessons);
        foreach (var lesson in lessons)
        {
            audit.Add(
                AuditActions.LessonUnpinned,
                actorId,
                nameof(TeachingAssignment),
                lesson.TeachingAssignmentId,
                new { lesson.TimeSlotId, lesson.RoomId });
        }
    }

    private async Task<PinnedLessonCheck?> LoadCheckAsync(long semesterId, CancellationToken cancellationToken)
    {
        var semester = await context.Semesters.AsNoTracking()
            .Include(item => item.Sessions).ThenInclude(session => session.Slots)
            .SingleOrDefaultAsync(item => item.Id == semesterId, cancellationToken);
        return semester is null
            ? null
            : new PinnedLessonCheck(semester, await context.Rooms.AsNoTracking().ToListAsync(cancellationToken));
    }

    private IQueryable<TeachingAssignment> ActiveAssignments(long semesterId) =>
        context.TeachingAssignments
            .Include(item => item.Subject)
            .Include(item => item.ClassSemester).ThenInclude(settings => settings.AllowedSessions)
            .Where(item => item.SemesterId == semesterId && item.IsActive);

    private Task<List<PinnedLesson>> LoadLessonsAsync(long semesterId, CancellationToken cancellationToken) =>
        context.PinnedLessons
            .Include(item => item.TeachingAssignment).ThenInclude(assignment => assignment.Subject)
            .Include(item => item.TeachingAssignment).ThenInclude(assignment => assignment.ClassSemester)
            .ThenInclude(settings => settings.AllowedSessions)
            .Where(item => item.TeachingAssignment.SemesterId == semesterId)
            .OrderBy(item => item.Id)
            .ToListAsync(cancellationToken);
}
