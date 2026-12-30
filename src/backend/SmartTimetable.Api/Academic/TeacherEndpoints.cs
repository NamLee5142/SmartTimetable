using SmartTimetable.Api.Authentication;
using SmartTimetable.Api.Authorization;
using SmartTimetable.Api.Errors;
using SmartTimetable.Domain.Academic;
using SmartTimetable.Domain.Identity;
using SmartTimetable.Infrastructure.Academic;

namespace SmartTimetable.Api.Academic;

/// <param name="Version">Send it back with a change, so that nobody overwrites a newer change.</param>
public sealed record TeacherDetails(
    long Id, string Code, string FullName, long SubjectId, string? Username, bool IsActive, int Version);

public sealed record TeacherRequest(
    string? Code, string? FullName, long? SubjectId, string? Username, bool IsActive = true, int Version = 0);

public static class TeacherEndpoints
{
    public static void MapTeachers(this IEndpointRouteBuilder api)
    {
        var teachers = api.MapGroup("/teachers");
        teachers.MapGet("", ListAsync).RequirePermission(PermissionCodes.AcademicRead);
        teachers.MapGet("/{id:long}", FindAsync).RequirePermission(PermissionCodes.AcademicRead);
        teachers.MapPost("", (
            TeacherRequest request, HttpContext http, TeacherService service, CancellationToken cancellationToken) =>
            SaveAsync(null, request, http, service, cancellationToken))
            .RequirePermission(PermissionCodes.AcademicManage);
        teachers.MapPut("/{id:long}", (
            long id,
            TeacherRequest request,
            HttpContext http,
            TeacherService service,
            CancellationToken cancellationToken) =>
            SaveAsync(id, request, http, service, cancellationToken))
            .RequirePermission(PermissionCodes.AcademicManage);
    }

    /// <summary>
    /// A school has at most a few hundred teachers. The complete list lets the user interface search names
    /// with and without Vietnamese accents, which SQLite cannot do.
    /// </summary>
    private static async Task<IReadOnlyList<TeacherDetails>> ListAsync(
        TeacherService teachers, CancellationToken cancellationToken) =>
        [.. (await teachers.ListAsync(cancellationToken)).Select(Describe)];

    private static async Task<IResult> FindAsync(
        long id, TeacherService teachers, CancellationToken cancellationToken) =>
        await teachers.FindAsync(id, cancellationToken) is { } teacher
            ? Results.Ok(Describe(teacher))
            : ApiErrors.Problem(StatusCodes.Status404NotFound, "teacher_not_found");

    private static async Task<IResult> SaveAsync(
        long? id,
        TeacherRequest request,
        HttpContext http,
        TeacherService teachers,
        CancellationToken cancellationToken) =>
        ApiErrors.Validate(
            ("code", SchoolDataRules.CheckCode(request.Code)),
            ("fullName", SchoolDataRules.CheckName(request.FullName)),
            ("subjectId", request.SubjectId is null ? "required" : null))
        ?? Answers.Saved(id, await teachers.SaveAsync(
            http.SessionUser().Id,
            id,
            request.Version,
            new TeacherValues(
                SchoolDataRules.NormalizeCode(request.Code!),
                request.FullName!.Trim(),
                request.SubjectId!.Value,
                string.IsNullOrWhiteSpace(request.Username) ? null : request.Username,
                request.IsActive),
            cancellationToken));

    private static TeacherDetails Describe(Teacher teacher) => new(
        teacher.Id,
        teacher.Code,
        teacher.FullName,
        teacher.SubjectId,
        teacher.User?.Username,
        teacher.IsActive,
        teacher.RowVersion);
}
