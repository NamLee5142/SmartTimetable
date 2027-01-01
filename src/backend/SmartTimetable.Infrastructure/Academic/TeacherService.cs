using Microsoft.EntityFrameworkCore;
using SmartTimetable.Domain.Academic;
using SmartTimetable.Domain.Auditing;
using SmartTimetable.Domain.Identity;
using SmartTimetable.Infrastructure.Audit;
using SmartTimetable.Infrastructure.Changes;
using SmartTimetable.Infrastructure.Persistence;

namespace SmartTimetable.Infrastructure.Academic;

/// <param name="Username">The account of the teacher, or nothing.</param>
public sealed record TeacherValues(string Code, string FullName, long SubjectId, string? Username, bool IsActive);

/// <summary>Teachers. Callers check the input first.</summary>
public sealed class TeacherService(SmartTimetableDbContext context, AuditTrail audit)
{
    public Task<List<Teacher>> ListAsync(CancellationToken cancellationToken) =>
        context.Teachers.AsNoTracking()
            .Include(teacher => teacher.User)
            .OrderBy(teacher => teacher.Code)
            .ToListAsync(cancellationToken);

    public Task<Teacher?> FindAsync(long teacherId, CancellationToken cancellationToken) =>
        context.Teachers.AsNoTracking()
            .Include(teacher => teacher.User)
            .SingleOrDefaultAsync(teacher => teacher.Id == teacherId, cancellationToken);

    /// <param name="teacherId">Empty to create a new teacher.</param>
    public async Task<ChangeResult> SaveAsync(
        long actorId, long? teacherId, int version, TeacherValues values, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var teacher = await context.Teachers
            .Include(item => item.User)
            .SingleOrDefaultAsync(item => item.Id == teacherId, cancellationToken);
        if (teacherId is not null && teacher is null)
        {
            return ChangeResult.NotFound("teacher_not_found");
        }

        if (teacher is not null && teacher.RowVersion != version)
        {
            return ChangeResult.Outdated;
        }

        if (await context.Teachers.AnyAsync(
            item => item.Id != teacherId && item.Code == values.Code, cancellationToken))
        {
            return ChangeResult.Conflict("code_taken");
        }

        if (teacher?.SubjectId != values.SubjectId
            && await CheckSubjectAsync(values.SubjectId, cancellationToken) is { } wrongSubject)
        {
            return ChangeResult.Invalid("subjectId", wrongSubject);
        }

        if (teacher is not null
            && teacher.SubjectId != values.SubjectId
            && await context.TeachingAssignments.AnyAsync(
                item => item.TeacherId == teacherId
                    && item.IsActive
                    && item.Subject!.Kind == SubjectKind.Academic,
                cancellationToken))
        {
            return ChangeResult.Invalid("subjectId", "has_assignments");
        }

        User? account = null;
        if (values.Username is not null)
        {
            var username = User.NormalizeUsername(values.Username);
            account = await context.Users.SingleOrDefaultAsync(
                user => user.UsernameNormalized == username, cancellationToken);
            if (account is null)
            {
                return ChangeResult.Invalid("username", "unknown");
            }

            if (await context.Teachers.AnyAsync(
                item => item.Id != teacherId && item.UserId == account.Id, cancellationToken))
            {
                return ChangeResult.Invalid("username", "taken");
            }
        }

        var before = teacher is null ? null : Summarize(teacher);
        var nameChanged = teacher is not null && teacher.FullName != values.FullName;
        if (teacher is null)
        {
            teacher = new Teacher
            {
                Code = values.Code,
                FullName = values.FullName,
                SubjectId = values.SubjectId,
            };
            context.Teachers.Add(teacher);
        }

        teacher.Code = values.Code;
        teacher.FullName = values.FullName;
        teacher.SubjectId = values.SubjectId;
        teacher.User = account;
        teacher.IsActive = values.IsActive;
        await context.SaveChangesAsync(cancellationToken);

        var after = Summarize(teacher) with { NameChanged = nameChanged };
        if (before != after)
        {
            audit.Add(
                before is null ? AuditActions.TeacherCreated : AuditActions.TeacherChanged,
                actorId, nameof(Teacher), teacher.Id, before, after);
        }

        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ChangeResult.Done(teacher.Id);
    }

    private async Task<string?> CheckSubjectAsync(long subjectId, CancellationToken cancellationToken)
    {
        var subject = await context.Subjects.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == subjectId, cancellationToken);
        return subject is null ? "unknown"
            : subject.Kind != SubjectKind.Academic ? "not_academic"
            : !subject.IsActive ? "inactive"
            : null;
    }

    private static TeacherSummary Summarize(Teacher teacher) =>
        new(teacher.Code, teacher.SubjectId, teacher.User?.Username, teacher.IsActive);

    /// <summary>For the audit log, which cannot be corrected later and so holds no personal names.</summary>
    private sealed record TeacherSummary(
        string Code, long SubjectId, string? Username, bool IsActive, bool NameChanged = false);
}
