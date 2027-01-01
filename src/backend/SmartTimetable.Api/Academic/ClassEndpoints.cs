using SmartTimetable.Api.Authentication;
using SmartTimetable.Api.Authorization;
using SmartTimetable.Api.Errors;
using SmartTimetable.Domain.Academic;
using SmartTimetable.Domain.Identity;
using SmartTimetable.Infrastructure.Academic;

namespace SmartTimetable.Api.Academic;

public sealed record ClassDetails(long Id, string Name, int Grade, bool IsActive);

public sealed record ClassRequest(string? Name, int? Grade, bool IsActive = true);

/// <param name="Version">0 while the class has not been set up for the semester.</param>
public sealed record ClassSettingsDetails(
    long ClassId,
    string Name,
    int Grade,
    bool IsActive,
    long? HomeroomTeacherId,
    long? HomeRoomId,
    IReadOnlyList<long> AllowedSessionIds,
    int Version);

public sealed record ClassSettingsRequest(
    long? HomeroomTeacherId, long? HomeRoomId, IReadOnlyList<long>? AllowedSessionIds, int Version);

public static class ClassEndpoints
{
    public static void MapClasses(this IEndpointRouteBuilder api)
    {
        var classesOfYear = api.MapGroup("/school-years/{id:long}/classes");
        classesOfYear.MapGet("", ListAsync).RequirePermission(PermissionCodes.AcademicRead);
        classesOfYear.MapPost("", CreateAsync).RequirePermission(PermissionCodes.AcademicManage);
        api.MapPut("/classes/{id:long}", ChangeAsync).RequirePermission(PermissionCodes.AcademicManage);

        var settings = api.MapGroup("/semesters/{id:long}/classes");
        settings.MapGet("", ListSettingsAsync).RequirePermission(PermissionCodes.AcademicRead);
        settings.MapPut("/{classId:long}", SaveSettingsAsync).RequirePermission(PermissionCodes.AcademicManage);
    }

    private static async Task<IReadOnlyList<ClassDetails>> ListAsync(
        long id, ClassService classes, CancellationToken cancellationToken) =>
        [
            .. (await classes.ListAsync(id, cancellationToken))
                .Select(item => new ClassDetails(item.Id, item.Name, item.Grade, item.IsActive)),
        ];

    private static async Task<IResult> CreateAsync(
        long id,
        ClassRequest request,
        HttpContext http,
        ClassService classes,
        CancellationToken cancellationToken) =>
        Check(request) ?? Answers.Saved(null, await classes.CreateAsync(
            http.SessionUser().Id, id, ValuesOf(request), cancellationToken));

    private static async Task<IResult> ChangeAsync(
        long id,
        ClassRequest request,
        HttpContext http,
        ClassService classes,
        CancellationToken cancellationToken) =>
        Check(request) ?? Answers.Saved(id, await classes.ChangeAsync(
            http.SessionUser().Id, id, ValuesOf(request), cancellationToken));

    private static async Task<IResult> ListSettingsAsync(
        long id, ClassService classes, CancellationToken cancellationToken) =>
        await classes.ListSettingsAsync(id, cancellationToken) is { } rows
            ? Results.Ok(rows.Select(Describe))
            : ApiErrors.Problem(StatusCodes.Status404NotFound, "semester_not_found");

    private static async Task<IResult> SaveSettingsAsync(
        long id,
        long classId,
        ClassSettingsRequest request,
        HttpContext http,
        ClassService classes,
        CancellationToken cancellationToken) =>
        ApiErrors.Validate(("allowedSessionIds", request.AllowedSessionIds is null ? "required" : null))
        ?? Answers.Saved(classId, await classes.SaveSettingsAsync(
            http.SessionUser().Id,
            id,
            classId,
            request.Version,
            new ClassSettingsValues(request.HomeroomTeacherId, request.HomeRoomId, request.AllowedSessionIds!),
            cancellationToken));

    private static IResult? Check(ClassRequest request) => ApiErrors.Validate(
        ("name", SchoolDataRules.CheckClassName(request.Name)),
        ("grade", SchoolDataRules.CheckGrade(request.Grade)));

    private static ClassValues ValuesOf(ClassRequest request) =>
        new(request.Name!.Trim(), request.Grade!.Value, request.IsActive);

    private static ClassSettingsDetails Describe(ClassWithSettings row) => new(
        row.Class.Id,
        row.Class.Name,
        row.Class.Grade,
        row.Class.IsActive,
        row.Settings?.HomeroomTeacherId,
        row.Settings?.HomeRoomId,
        [.. (row.Settings?.AllowedSessions ?? []).Select(session => session.Id).Order()],
        row.Settings?.RowVersion ?? 0);
}
