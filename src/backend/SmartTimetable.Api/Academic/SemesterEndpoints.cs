using SmartTimetable.Api.Authentication;
using SmartTimetable.Api.Authorization;
using SmartTimetable.Api.Errors;
using SmartTimetable.Domain.Academic;
using SmartTimetable.Domain.Identity;
using SmartTimetable.Infrastructure.Academic;

namespace SmartTimetable.Api.Academic;

public sealed record PeriodDetails(long Id, int Index, TimeOnly Start, TimeOnly End);

public sealed record SessionDetails(
    long Id, int DayOfWeek, Session Session, IReadOnlyList<PeriodDetails> Periods);

/// <param name="Version">Send it back with a change, so that nobody overwrites a newer change.</param>
public sealed record SemesterDetails(
    long Id,
    long SchoolYearId,
    string Name,
    DateOnly StartDate,
    DateOnly EndDate,
    bool? ClassesHaveFixedRoom,
    TimetableVisibility TimetableVisibility,
    IReadOnlyList<SessionDetails> Sessions,
    int Version);

public sealed record CreateSemesterRequest(
    string? Name, DateOnly? StartDate, DateOnly? EndDate, long? CopyFromSemesterId);

public sealed record ChangeSemesterRequest(
    string? Name,
    DateOnly? StartDate,
    DateOnly? EndDate,
    bool? ClassesHaveFixedRoom,
    TimetableVisibility? TimetableVisibility,
    int Version);

public sealed record ChangeWeekRequest(IReadOnlyList<SessionTimes>? Sessions, int Version);

public static class SemesterEndpoints
{
    public static void MapSemesters(this IEndpointRouteBuilder api)
    {
        api.MapPost("/school-years/{id:long}/semesters", CreateAsync)
            .RequirePermission(PermissionCodes.AcademicManage);
        var semesters = api.MapGroup("/semesters/{id:long}");
        semesters.MapGet("", FindAsync).RequirePermission(PermissionCodes.AcademicRead);
        semesters.MapPut("", ChangeAsync).RequirePermission(PermissionCodes.AcademicManage);
        semesters.MapPut("/time-slots", ChangeWeekAsync).RequirePermission(PermissionCodes.AcademicManage);
    }

    private static async Task<IResult> FindAsync(
        long id, SchoolCalendarService calendar, CancellationToken cancellationToken) =>
        await calendar.FindSemesterAsync(id, cancellationToken) is { } semester
            ? Results.Ok(Describe(semester))
            : ApiErrors.Problem(StatusCodes.Status404NotFound, "semester_not_found");

    private static async Task<IResult> CreateAsync(
        long id,
        CreateSemesterRequest request,
        HttpContext http,
        SchoolCalendarService calendar,
        CancellationToken cancellationToken)
    {
        if (ApiErrors.Validate(
            ("name", SchoolCalendarRules.CheckName(request.Name)),
            ("startDate", SchoolCalendarRules.CheckStart(request.StartDate)),
            ("endDate", SchoolCalendarRules.CheckEnd(request.StartDate, request.EndDate))) is { } invalid)
        {
            return invalid;
        }

        var result = await calendar.CreateSemesterAsync(
            http.SessionUser().Id,
            id,
            request.Name!.Trim(),
            request.StartDate!.Value,
            request.EndDate!.Value,
            request.CopyFromSemesterId,
            cancellationToken);
        return ApiErrors.Refusal(result) ?? Results.Created(
            $"/api/semesters/{result.Id}",
            Describe((await calendar.FindSemesterAsync(result.Id, cancellationToken))!));
    }

    private static async Task<IResult> ChangeAsync(
        long id,
        ChangeSemesterRequest request,
        HttpContext http,
        SchoolCalendarService calendar,
        CancellationToken cancellationToken) =>
        ApiErrors.Validate(
            ("name", SchoolCalendarRules.CheckName(request.Name)),
            ("startDate", SchoolCalendarRules.CheckStart(request.StartDate)),
            ("endDate", SchoolCalendarRules.CheckEnd(request.StartDate, request.EndDate)),
            ("timetableVisibility", request.TimetableVisibility is null ? "required" : null))
        ?? ApiErrors.Refusal(await calendar.ChangeSemesterAsync(
            http.SessionUser().Id,
            id,
            request.Version,
            new SemesterValues(
                request.Name!.Trim(),
                request.StartDate!.Value,
                request.EndDate!.Value,
                request.ClassesHaveFixedRoom,
                request.TimetableVisibility!.Value),
            cancellationToken))
        ?? Results.NoContent();

    private static async Task<IResult> ChangeWeekAsync(
        long id,
        ChangeWeekRequest request,
        HttpContext http,
        SchoolCalendarService calendar,
        CancellationToken cancellationToken) =>
        ApiErrors.Validate(
            [.. SchoolCalendarRules.CheckWeek(request.Sessions).Select(error => (error.Field, (string?)error.Code))])
        ?? ApiErrors.Refusal(await calendar.ChangeWeekAsync(
            http.SessionUser().Id, id, request.Version, request.Sessions!, cancellationToken))
        ?? Results.NoContent();

    private static SemesterDetails Describe(Semester semester) => new(
        semester.Id,
        semester.SchoolYearId,
        semester.Name,
        semester.StartDate,
        semester.EndDate,
        semester.ClassesHaveFixedRoom,
        semester.TimetableVisibility,
        [.. semester.Sessions
            .OrderBy(session => session.DayOfWeek)
            .ThenBy(session => session.Session)
            .Select(session => new SessionDetails(
                session.Id,
                session.DayOfWeek,
                session.Session,
                [.. session.Slots
                    .OrderBy(slot => slot.PeriodIndex)
                    .Select(slot => new PeriodDetails(slot.Id, slot.PeriodIndex, slot.StartTime, slot.EndTime))]))],
        semester.RowVersion);
}
