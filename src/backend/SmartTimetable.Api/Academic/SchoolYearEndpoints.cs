using SmartTimetable.Api.Authentication;
using SmartTimetable.Api.Authorization;
using SmartTimetable.Api.Errors;
using SmartTimetable.Domain.Academic;
using SmartTimetable.Domain.Identity;
using SmartTimetable.Infrastructure.Academic;

namespace SmartTimetable.Api.Academic;

public sealed record SemesterSummary(long Id, string Name, DateOnly StartDate, DateOnly EndDate);

public sealed record SchoolYearDetails(
    long Id,
    string Name,
    DateOnly StartDate,
    DateOnly EndDate,
    bool IsActive,
    IReadOnlyList<SemesterSummary> Semesters);

public sealed record SchoolYearRequest(string? Name, DateOnly? StartDate, DateOnly? EndDate, bool IsActive = true);

public static class SchoolYearEndpoints
{
    public static void MapSchoolYears(this IEndpointRouteBuilder api)
    {
        var years = api.MapGroup("/school-years");
        years.MapGet("", ListAsync).RequirePermission(PermissionCodes.AcademicRead);
        years.MapGet("/{id:long}", FindAsync).RequirePermission(PermissionCodes.AcademicRead);
        years.MapPost("", CreateAsync).RequirePermission(PermissionCodes.AcademicManage);
        years.MapPut("/{id:long}", ChangeAsync).RequirePermission(PermissionCodes.AcademicManage);
    }

    /// <summary>A school adds one year at a time, so the list is not paged.</summary>
    private static async Task<IReadOnlyList<SchoolYearDetails>> ListAsync(
        SchoolCalendarService calendar, CancellationToken cancellationToken) =>
        [.. (await calendar.ListYearsAsync(cancellationToken)).Select(Describe)];

    private static async Task<IResult> FindAsync(
        long id, SchoolCalendarService calendar, CancellationToken cancellationToken) =>
        await calendar.FindYearAsync(id, cancellationToken) is { } year
            ? Results.Ok(Describe(year))
            : ApiErrors.Problem(StatusCodes.Status404NotFound, "school_year_not_found");

    private static async Task<IResult> CreateAsync(
        SchoolYearRequest request,
        HttpContext http,
        SchoolCalendarService calendar,
        CancellationToken cancellationToken)
    {
        if (Check(request) is { } invalid)
        {
            return invalid;
        }

        var result = await calendar.CreateYearAsync(http.SessionUser().Id, ValuesOf(request), cancellationToken);
        return ApiErrors.Refusal(result) ?? Results.Created(
            $"/api/school-years/{result.Id}",
            Describe((await calendar.FindYearAsync(result.Id, cancellationToken))!));
    }

    private static async Task<IResult> ChangeAsync(
        long id,
        SchoolYearRequest request,
        HttpContext http,
        SchoolCalendarService calendar,
        CancellationToken cancellationToken) =>
        Check(request)
            ?? ApiErrors.Refusal(await calendar.ChangeYearAsync(
                http.SessionUser().Id, id, ValuesOf(request), cancellationToken))
            ?? Results.NoContent();

    private static IResult? Check(SchoolYearRequest request) => ApiErrors.Validate(
        ("name", SchoolCalendarRules.CheckName(request.Name)),
        ("startDate", SchoolCalendarRules.CheckStart(request.StartDate)),
        ("endDate", SchoolCalendarRules.CheckEnd(request.StartDate, request.EndDate)));

    private static SchoolYearValues ValuesOf(SchoolYearRequest request) => new(
        request.Name!.Trim(), request.StartDate!.Value, request.EndDate!.Value, request.IsActive);

    private static SchoolYearDetails Describe(SchoolYear year) => new(
        year.Id,
        year.Name,
        year.StartDate,
        year.EndDate,
        year.IsActive,
        [.. year.Semesters
            .OrderBy(semester => semester.StartDate)
            .Select(semester => new SemesterSummary(
                semester.Id, semester.Name, semester.StartDate, semester.EndDate))]);
}
