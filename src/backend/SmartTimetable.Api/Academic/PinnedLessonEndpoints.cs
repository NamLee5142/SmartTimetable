using SmartTimetable.Api.Authentication;
using SmartTimetable.Api.Authorization;
using SmartTimetable.Api.Errors;
using SmartTimetable.Domain.Identity;
using SmartTimetable.Infrastructure.Academic;

namespace SmartTimetable.Api.Academic;

/// <param name="Problem">Why the lesson can no longer take place there. Empty when all is well.</param>
public sealed record PinnedLessonDetails(
    long Id,
    long TeachingAssignmentId,
    long ClassId,
    long SubjectId,
    long TeacherId,
    long TimeSlotId,
    long? RoomId,
    string? Problem);

public sealed record PinLessonRequest(long? TeachingAssignmentId, long? TimeSlotId, long? RoomId);

public sealed record PinSubjectRequest(long? SubjectId, long? TimeSlotId);

public sealed record RefusedPin(long TeachingAssignmentId, long ClassId, string Code);

public sealed record PinSubjectAnswer(int Pinned, IReadOnlyList<RefusedPin> Refused);

public static class PinnedLessonEndpoints
{
    public static void MapPinnedLessons(this IEndpointRouteBuilder api)
    {
        var pinned = api.MapGroup("/semesters/{id:long}/pinned-lessons");
        pinned.MapGet("", ListAsync).RequirePermission(PermissionCodes.AcademicRead);
        pinned.MapPost("", PinAsync).RequirePermission(PermissionCodes.AcademicManage);
        pinned.MapPost("/by-subject", PinSubjectAsync).RequirePermission(PermissionCodes.AcademicManage);
        pinned.MapDelete("/by-subject", UnpinSubjectAsync).RequirePermission(PermissionCodes.AcademicManage);
        api.MapDelete("/pinned-lessons/{id:long}", UnpinAsync).RequirePermission(PermissionCodes.AcademicManage);
    }

    private static async Task<IResult> ListAsync(
        long id, PinnedLessonService lessons, CancellationToken cancellationToken) =>
        await lessons.ListAsync(id, cancellationToken) is { } rows
            ? Results.Ok(rows.Select(Describe))
            : ApiErrors.Problem(StatusCodes.Status404NotFound, "semester_not_found");

    private static async Task<IResult> PinAsync(
        long id,
        PinLessonRequest request,
        HttpContext http,
        PinnedLessonService lessons,
        CancellationToken cancellationToken) =>
        ApiErrors.Validate(
            ("teachingAssignmentId", request.TeachingAssignmentId is null ? "required" : null),
            ("timeSlotId", request.TimeSlotId is null ? "required" : null))
        ?? Answers.Saved(null, await lessons.PinAsync(
            http.SessionUser().Id,
            id,
            request.TeachingAssignmentId!.Value,
            request.TimeSlotId!.Value,
            request.RoomId,
            cancellationToken));

    private static async Task<IResult> PinSubjectAsync(
        long id,
        PinSubjectRequest request,
        HttpContext http,
        PinnedLessonService lessons,
        CancellationToken cancellationToken)
    {
        if (CheckSubject(request.SubjectId, request.TimeSlotId) is { } invalid)
        {
            return invalid;
        }

        var (change, result) = await lessons.PinSubjectAsync(
            http.SessionUser().Id, id, request.SubjectId!.Value, request.TimeSlotId!.Value, cancellationToken);
        return ApiErrors.Refusal(change) ?? Results.Ok(new PinSubjectAnswer(
            result!.Pinned,
            [
                .. result.Refused.Select(item => new RefusedPin(
                    item.Assignment.Id, item.Assignment.ClassSemester.ClassId, item.Code)),
            ]));
    }

    private static async Task<IResult> UnpinSubjectAsync(
        long id,
        long? subjectId,
        long? timeSlotId,
        HttpContext http,
        PinnedLessonService lessons,
        CancellationToken cancellationToken) =>
        CheckSubject(subjectId, timeSlotId)
        ?? Answers.Saved(id, await lessons.UnpinSubjectAsync(
            http.SessionUser().Id, id, subjectId!.Value, timeSlotId!.Value, cancellationToken));

    private static async Task<IResult> UnpinAsync(
        long id, HttpContext http, PinnedLessonService lessons, CancellationToken cancellationToken) =>
        Answers.Saved(id, await lessons.UnpinAsync(http.SessionUser().Id, id, cancellationToken));

    private static IResult? CheckSubject(long? subjectId, long? timeSlotId) => ApiErrors.Validate(
        ("subjectId", subjectId is null ? "required" : null),
        ("timeSlotId", timeSlotId is null ? "required" : null));

    private static PinnedLessonDetails Describe(PinnedLessonRow row) => new(
        row.Lesson.Id,
        row.Lesson.TeachingAssignmentId,
        row.Lesson.TeachingAssignment.ClassSemester.ClassId,
        row.Lesson.TeachingAssignment.SubjectId,
        row.Lesson.TeachingAssignment.TeacherId,
        row.Lesson.TimeSlotId,
        row.Lesson.RoomId,
        row.Problem);
}
