using Microsoft.EntityFrameworkCore;
using SmartTimetable.Domain.Academic;
using SmartTimetable.Domain.Auditing;
using SmartTimetable.Infrastructure.Audit;
using SmartTimetable.Infrastructure.Changes;
using SmartTimetable.Infrastructure.Persistence;

namespace SmartTimetable.Infrastructure.Academic;

public sealed record AssignmentFilter(long? ClassId, long? TeacherId, long? SubjectId);

/// <param name="TeacherId">May be left empty for a new activity, which then goes to the homeroom teacher.</param>
public sealed record AssignmentValues(
    long? TeacherId, int LessonsPerWeek, int? DoublePeriodCount, int? MaxLessonsPerDay, bool IsActive);

/// <summary>Who teaches what to which class. Callers check the input first.</summary>
public sealed class AssignmentService(
    SmartTimetableDbContext context, PinnedLessonService pinnedLessons, AuditTrail audit)
{
    /// <returns>The assignments, or nothing for an unknown semester.</returns>
    public async Task<IReadOnlyList<TeachingAssignment>?> ListAsync(
        long semesterId, AssignmentFilter filter, CancellationToken cancellationToken)
    {
        if (!await context.Semesters.AnyAsync(semester => semester.Id == semesterId, cancellationToken))
        {
            return null;
        }

        return await context.TeachingAssignments.AsNoTracking()
            .Include(item => item.ClassSemester)
            .Include(item => item.Subject)
            .Where(item => item.SemesterId == semesterId
                && (filter.ClassId == null || item.ClassSemester.ClassId == filter.ClassId)
                && (filter.TeacherId == null || item.TeacherId == filter.TeacherId)
                && (filter.SubjectId == null || item.SubjectId == filter.SubjectId))
            .OrderBy(item => item.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<ChangeResult> CreateAsync(
        long actorId,
        long semesterId,
        long classId,
        long subjectId,
        AssignmentValues values,
        CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var semester = await context.Semesters.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == semesterId, cancellationToken);
        if (semester is null)
        {
            return ChangeResult.NotFound("semester_not_found");
        }

        if (!await context.Classes.AnyAsync(
            item => item.Id == classId && item.SchoolYearId == semester.SchoolYearId && item.IsActive,
            cancellationToken))
        {
            return ChangeResult.Invalid("classId", "unknown");
        }

        var settings = await context.ClassSemesters.SingleOrDefaultAsync(
            item => item.ClassId == classId && item.SemesterId == semesterId, cancellationToken);
        if (settings is null)
        {
            return ChangeResult.Invalid("classId", "not_set_up");
        }

        var subject = await context.Subjects.SingleOrDefaultAsync(
            item => item.Id == subjectId && item.IsActive, cancellationToken);
        if (subject is null)
        {
            return ChangeResult.Invalid("subjectId", "unknown");
        }

        var teacherId = values.TeacherId
            ?? (subject.Kind == SubjectKind.Activity ? settings.HomeroomTeacherId : null);
        if (teacherId is null)
        {
            return ChangeResult.Invalid(
                "teacherId", subject.Kind == SubjectKind.Activity ? "no_homeroom_teacher" : "required");
        }

        if (await CheckAsync(null, settings.Id, subject, teacherId.Value, cancellationToken) is { } refusal)
        {
            return refusal;
        }

        var created = new TeachingAssignment
        {
            ClassSemester = settings,
            SubjectId = subjectId,
            TeacherId = teacherId.Value,
            LessonsPerWeek = values.LessonsPerWeek,
            DoublePeriodCount = values.DoublePeriodCount,
            MaxLessonsPerDay = values.MaxLessonsPerDay,
        };
        context.TeachingAssignments.Add(created);
        await context.SaveChangesAsync(cancellationToken);
        audit.Add(
            AuditActions.AssignmentCreated,
            actorId,
            nameof(TeachingAssignment),
            created.Id,
            newValue: AssignmentSummary.Of(created));
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ChangeResult.Done(created.Id);
    }

    /// <summary>The class and the subject stay. For another subject the assignment is ended and a new one made.</summary>
    public async Task<ChangeResult> ChangeAsync(
        long actorId, long assignmentId, int version, AssignmentValues values, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var assignment = await context.TeachingAssignments
            .Include(item => item.ClassSemester)
            .Include(item => item.Subject)
            .SingleOrDefaultAsync(item => item.Id == assignmentId, cancellationToken);
        if (assignment is null)
        {
            return ChangeResult.NotFound("teaching_assignment_not_found");
        }

        if (assignment.RowVersion != version)
        {
            return ChangeResult.Outdated;
        }

        if (values.TeacherId is not { } teacherId)
        {
            return ChangeResult.Invalid("teacherId", "required");
        }

        // Also when an old assignment is used again, because its teacher may have changed since
        var needsCheck = values.IsActive && (teacherId != assignment.TeacherId || !assignment.IsActive);
        if (needsCheck
            && await CheckAsync(
                assignmentId, assignment.ClassSemesterId, assignment.Subject!, teacherId, cancellationToken)
                is { } refusal)
        {
            return refusal;
        }

        if (!values.IsActive && teacherId != assignment.TeacherId)
        {
            return ChangeResult.Invalid("teacherId", "assignment_inactive");
        }

        if (assignment.IsActive && !values.IsActive)
        {
            await pinnedLessons.RemoveForAssignmentAsync(actorId, assignmentId, cancellationToken);
        }

        var before = AssignmentSummary.Of(assignment);
        assignment.TeacherId = teacherId;
        assignment.LessonsPerWeek = values.LessonsPerWeek;
        assignment.DoublePeriodCount = values.DoublePeriodCount;
        assignment.MaxLessonsPerDay = values.MaxLessonsPerDay;
        assignment.IsActive = values.IsActive;
        var after = AssignmentSummary.Of(assignment);
        if (before != after)
        {
            audit.Add(
                AuditActions.AssignmentChanged, actorId, nameof(TeachingAssignment), assignmentId, before, after);
        }

        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ChangeResult.Done(assignmentId);
    }

    private async Task<ChangeResult?> CheckAsync(
        long? assignmentId,
        long classSemesterId,
        Subject subject,
        long teacherId,
        CancellationToken cancellationToken)
    {
        if (await context.TeachingAssignments.AnyAsync(
            item => item.Id != assignmentId
                && item.ClassSemesterId == classSemesterId
                && item.SubjectId == subject.Id
                && item.IsActive,
            cancellationToken))
        {
            return ChangeResult.Conflict("subject_already_assigned");
        }

        var teacher = await context.Teachers.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == teacherId && item.IsActive, cancellationToken);
        return teacher is null ? ChangeResult.Invalid("teacherId", "unknown")
            : !AssignmentRules.MayTeach(teacher, subject) ? ChangeResult.Invalid("teacherId", "other_subject")
            : null;
    }
}
