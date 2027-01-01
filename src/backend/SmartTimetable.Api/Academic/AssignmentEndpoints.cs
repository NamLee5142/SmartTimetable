using SmartTimetable.Api.Authentication;
using SmartTimetable.Api.Authorization;
using SmartTimetable.Api.Errors;
using SmartTimetable.Domain.Academic;
using SmartTimetable.Domain.Identity;
using SmartTimetable.Infrastructure.Academic;

namespace SmartTimetable.Api.Academic;

/// <param name="DiffersFromHomeroomTeacher">
/// An activity that somebody else than the current homeroom teacher leads. That may be on purpose, or left over
/// from a change of the homeroom teacher, so the Academic Manager should look at it.
/// </param>
/// <param name="Version">Send it back with a change, so that nobody overwrites a newer change.</param>
public sealed record AssignmentDetails(
    long Id,
    long ClassId,
    long SubjectId,
    long TeacherId,
    int LessonsPerWeek,
    int? DoublePeriodCount,
    int? MaxLessonsPerDay,
    bool IsActive,
    bool DiffersFromHomeroomTeacher,
    int Version);

public sealed record CreateAssignmentRequest(
    long? ClassId,
    long? SubjectId,
    long? TeacherId,
    int? LessonsPerWeek,
    int? DoublePeriodCount,
    int? MaxLessonsPerDay);

public sealed record ChangeAssignmentRequest(
    long? TeacherId,
    int? LessonsPerWeek,
    int? DoublePeriodCount,
    int? MaxLessonsPerDay,
    int Version,
    bool IsActive = true);

public static class AssignmentEndpoints
{
    public static void MapAssignments(this IEndpointRouteBuilder api)
    {
        var assignments = api.MapGroup("/semesters/{id:long}/teaching-assignments");
        assignments.MapGet("", ListAsync).RequirePermission(PermissionCodes.AcademicRead);
        assignments.MapPost("", CreateAsync).RequirePermission(PermissionCodes.AcademicManage);
        api.MapPut("/teaching-assignments/{id:long}", ChangeAsync)
            .RequirePermission(PermissionCodes.AcademicManage);
    }

    private static async Task<IResult> ListAsync(
        long id,
        [AsParameters] AssignmentFilter filter,
        AssignmentService assignments,
        CancellationToken cancellationToken) =>
        await assignments.ListAsync(id, filter, cancellationToken) is { } rows
            ? Results.Ok(rows.Select(Describe))
            : ApiErrors.Problem(StatusCodes.Status404NotFound, "semester_not_found");

    private static async Task<IResult> CreateAsync(
        long id,
        CreateAssignmentRequest request,
        HttpContext http,
        AssignmentService assignments,
        CancellationToken cancellationToken) =>
        ApiErrors.Validate(
        [
            ("classId", request.ClassId is null ? "required" : null),
            ("subjectId", request.SubjectId is null ? "required" : null),
            .. CheckLessons(request.LessonsPerWeek, request.DoublePeriodCount, request.MaxLessonsPerDay),
        ])
        ?? Answers.Saved(null, await assignments.CreateAsync(
            http.SessionUser().Id,
            id,
            request.ClassId!.Value,
            request.SubjectId!.Value,
            new AssignmentValues(
                request.TeacherId,
                request.LessonsPerWeek!.Value,
                request.DoublePeriodCount,
                request.MaxLessonsPerDay,
                IsActive: true),
            cancellationToken));

    private static async Task<IResult> ChangeAsync(
        long id,
        ChangeAssignmentRequest request,
        HttpContext http,
        AssignmentService assignments,
        CancellationToken cancellationToken) =>
        ApiErrors.Validate(
            CheckLessons(request.LessonsPerWeek, request.DoublePeriodCount, request.MaxLessonsPerDay))
        ?? Answers.Saved(id, await assignments.ChangeAsync(
            http.SessionUser().Id,
            id,
            request.Version,
            new AssignmentValues(
                request.TeacherId,
                request.LessonsPerWeek!.Value,
                request.DoublePeriodCount,
                request.MaxLessonsPerDay,
                request.IsActive),
            cancellationToken));

    private static (string Field, string? Code)[] CheckLessons(int? perWeek, int? pairs, int? maxPerDay) =>
    [
        ("lessonsPerWeek", AssignmentRules.CheckLessonsPerWeek(perWeek)),
        ("doublePeriodCount", AssignmentRules.CheckDoublePeriods(pairs, perWeek)),
        ("maxLessonsPerDay", AssignmentRules.CheckMaxPerDay(maxPerDay, pairs)),
    ];

    private static AssignmentDetails Describe(TeachingAssignment assignment) => new(
        assignment.Id,
        assignment.ClassSemester.ClassId,
        assignment.SubjectId,
        assignment.TeacherId,
        assignment.LessonsPerWeek,
        assignment.DoublePeriodCount,
        assignment.MaxLessonsPerDay,
        assignment.IsActive,
        assignment.IsActive
            && assignment.Subject!.Kind == SubjectKind.Activity
            && assignment.TeacherId != assignment.ClassSemester.HomeroomTeacherId,
        assignment.RowVersion);
}
