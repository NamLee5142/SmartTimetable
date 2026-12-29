using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SmartTimetable.Api.Academic;
using SmartTimetable.Api.Paging;
using SmartTimetable.Domain.Academic;
using SmartTimetable.Domain.Identity;
using SmartTimetable.Infrastructure.Audit;
using SmartTimetable.Infrastructure.Persistence;

namespace SmartTimetable.IntegrationTests;

public sealed class SchoolCalendarTests : IDisposable
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseUpper, allowIntegerValues: false) },
    };

    private readonly ApiFactory _factory = new();

    [Fact]
    public async Task Years_and_semesters_can_be_created_and_changed()
    {
        using var manager = await _factory.SignInAsync("manager", RoleCodes.AcademicManager);
        var year = await CreateYear(manager, " 2026-2027 ", "2026-09-05", "2027-05-31");
        var second = await CreateSemester(manager, year.Id, "Học kỳ II", "2027-01-18", "2027-05-31");
        var first = await CreateSemester(manager, year.Id, "Học kỳ I", "2026-09-05", "2027-01-17");
        await CreateYear(manager, "2027-2028", "2027-09-05", "2028-05-31");

        await Change(manager, first, first.Version, name: "HK1").AssertStatusAsync(HttpStatusCode.NoContent);
        await manager.PutAsJsonAsync(
            $"/api/school-years/{year.Id}", Year("2026-2027", "2026-08-31", "2027-05-31", isActive: false))
            .AssertStatusAsync(HttpStatusCode.NoContent);

        var years = (await manager.GetFromJsonAsync<List<SchoolYearDetails>>("/api/school-years", Json))!;
        Assert.Equal(["2027-2028", "2026-2027"], years.Select(item => item.Name));
        Assert.False(years[1].IsActive);
        Assert.Equal(new DateOnly(2026, 8, 31), years[1].StartDate);
        Assert.Equal(["HK1", "Học kỳ II"], years[1].Semesters.Select(item => item.Name));
        var changed = await Find(manager, first.Id);
        Assert.True(changed.ClassesHaveFixedRoom);
        Assert.Equal(TimetableVisibility.Related, changed.TimetableVisibility);
        Assert.Equal(2, changed.Version);
        Assert.Null(second.ClassesHaveFixedRoom);
        Assert.Equal(TimetableVisibility.School, second.TimetableVisibility);
    }

    [Fact]
    public async Task Wrong_years_and_semesters_are_refused()
    {
        using var manager = await _factory.SignInAsync("manager", RoleCodes.AcademicManager);
        var year = await CreateYear(manager, "2026-2027", "2026-09-05", "2027-05-31");
        var other = await CreateYear(manager, "2027-2028", "2027-09-05", "2028-05-31");
        var first = await CreateSemester(manager, year.Id, "HK1", "2026-09-05", "2027-01-17");
        var address = $"/api/school-years/{year.Id}";

        await manager.PostAsJsonAsync("/api/school-years", Year("2026-2027", "2026-09-05", "2027-05-31"))
            .AssertProblemAsync(HttpStatusCode.Conflict, "name_taken");
        await manager.PutAsJsonAsync($"/api/school-years/{other.Id}", Year("2026-2027", "2027-09-05", "2028-05-31"))
            .AssertProblemAsync(HttpStatusCode.Conflict, "name_taken");
        await AssertInvalid(manager.PostAsJsonAsync("/api/school-years", new { }), "name", "length");
        await AssertInvalid(
            manager.PostAsJsonAsync("/api/school-years", Year("x", "2027-05-31", "2026-09-05")),
            "endDate", "before_start");
        await AssertInvalid(
            manager.PutAsJsonAsync(address, Year("2026-2027", "2026-10-01", "2027-05-31")),
            "startDate", "semester_outside");
        await AssertInvalid(
            manager.PutAsJsonAsync(address, Year("2026-2027", "2026-09-05", "2027-01-01")),
            "endDate", "semester_outside");

        var semesters = address + "/semesters";
        await manager.PostAsJsonAsync(semesters, NewSemester("HK1", "2027-01-18", "2027-05-31"))
            .AssertProblemAsync(HttpStatusCode.Conflict, "name_taken");
        await AssertInvalid(
            manager.PostAsJsonAsync(semesters, NewSemester("HK2", "2027-01-17", "2027-05-31")),
            "startDate", "overlaps_semester");
        await AssertInvalid(
            manager.PostAsJsonAsync(semesters, NewSemester("HK2", "2027-01-18", "2027-06-01")),
            "endDate", "outside_school_year");
        await AssertInvalid(
            manager.PostAsJsonAsync(semesters, NewSemester("HK2", "2027-01-18", "2027-05-31", copyFrom: 999)),
            "copyFromSemesterId", "unknown");
        await manager.PostAsJsonAsync("/api/school-years/999/semesters", NewSemester("HK2", "2027-01-18", "2027-05-31"))
            .AssertProblemAsync(HttpStatusCode.NotFound, "school_year_not_found");
        await Change(manager, first, version: 7).AssertProblemAsync(HttpStatusCode.Conflict, "changed_by_someone_else");
        await manager.GetAsync("/api/semesters/999").AssertProblemAsync(HttpStatusCode.NotFound, "semester_not_found");
    }

    [Fact]
    public async Task A_changed_week_keeps_the_periods_that_stay()
    {
        using var manager = await _factory.SignInAsync("manager", RoleCodes.AcademicManager);
        var semester = await CreateFirstSemester(manager);
        await PutWeek(manager, semester, Morning(1, 7, 8, 9), Morning(2, 7)).AssertStatusAsync(HttpStatusCode.NoContent);
        var before = await Find(manager, semester.Id);

        await PutWeek(manager, before, Morning(6, 7), Morning(1, 7, 10)).AssertStatusAsync(HttpStatusCode.NoContent);

        var after = await Find(manager, semester.Id);
        Assert.Equal([1, 6], after.Sessions.Select(session => session.DayOfWeek));
        Assert.Equal(before.Sessions[0].Id, after.Sessions[0].Id);
        Assert.Equal(
            before.Sessions[0].Periods.Take(2).Select(period => period.Id),
            after.Sessions[0].Periods.Select(period => period.Id));
        Assert.Equal(new TimeOnly(10, 0), after.Sessions[0].Periods[1].Start);
        Assert.Equal([1, 2, 3], new[] { semester.Version, before.Version, after.Version });
    }

    [Fact]
    public async Task Wrong_and_outdated_weeks_are_refused()
    {
        using var manager = await _factory.SignInAsync("manager", RoleCodes.AcademicManager);
        var semester = await CreateFirstSemester(manager);

        await AssertInvalid(PutWeek(manager, semester, Morning(1, 8, 7)), "sessions[0].periods[1]", "overlap");
        await PutWeek(manager, semester, Morning(1, 7)).AssertStatusAsync(HttpStatusCode.NoContent);
        await PutWeek(manager, semester, Morning(2, 7))
            .AssertProblemAsync(HttpStatusCode.Conflict, "changed_by_someone_else");
        await PutWeek(manager, semester with { Id = 999 }, Morning(2, 7))
            .AssertProblemAsync(HttpStatusCode.NotFound, "semester_not_found");
        await manager.PutAsJsonAsync(
            $"/api/semesters/{semester.Id}/time-slots",
            new { version = 2, sessions = new[] { new { dayOfWeek = 1, session = "EVENING" } } })
            .AssertStatusAsync(HttpStatusCode.BadRequest);

        Assert.Equal(1, Assert.Single((await Find(manager, semester.Id)).Sessions).DayOfWeek);
    }

    [Fact]
    public async Task A_new_semester_can_take_over_the_settings_of_another()
    {
        using var manager = await _factory.SignInAsync("manager", RoleCodes.AcademicManager);
        var first = await CreateFirstSemester(manager);
        await PutWeek(manager, first, Morning(1, 7, 8), Morning(5, 7)).AssertStatusAsync(HttpStatusCode.NoContent);
        await Change(manager, first, version: 2).AssertStatusAsync(HttpStatusCode.NoContent);

        var second = await CreateSemester(
            manager, first.SchoolYearId, "HK2", "2027-01-18", "2027-05-31", copyFrom: first.Id);

        Assert.True(second.ClassesHaveFixedRoom);
        Assert.Equal(TimetableVisibility.Related, second.TimetableVisibility);
        Assert.Equal([(1, 2), (5, 1)], second.Sessions.Select(item => (item.DayOfWeek, item.Periods.Count)));
        Assert.Equal(2, (await Find(manager, first.Id)).Sessions.Count);
    }

    [Fact]
    public async Task Changes_are_audited_and_repeated_values_are_not()
    {
        using var manager = await _factory.SignInAsync("manager", RoleCodes.AcademicManager);
        var semester = await CreateFirstSemester(manager);
        await PutWeek(manager, semester, Morning(1, 7, 8)).AssertStatusAsync(HttpStatusCode.NoContent);
        await PutWeek(manager, semester with { Version = 2 }, Morning(1, 7, 8))
            .AssertStatusAsync(HttpStatusCode.NoContent);

        Assert.Equal(2, (await Find(manager, semester.Id)).Version);
        var logs = (await manager.GetFromJsonAsync<Page<AuditLogEntry>>(
            $"/api/audit-logs?entityType=Semester&entityId={semester.Id}"))!.Items;
        Assert.Equal(["TIME_SLOTS_CHANGED", "SEMESTER_CREATED"], logs.Select(log => log.Action));
        Assert.Equal("[]", logs[0].OldValue);
        Assert.Equal(
            """[{"dayOfWeek":1,"session":"MORNING","periods":"07:00-07:45, 08:00-08:45"}]""", logs[0].NewValue);
        Assert.Contains("\"timetableVisibility\":\"SCHOOL\"", logs[1].NewValue, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_database_stores_readable_values_and_refuses_wrong_ones()
    {
        using var manager = await _factory.SignInAsync("manager", RoleCodes.AcademicManager);
        var semester = await CreateFirstSemester(manager);
        await PutWeek(manager, semester, Morning(1, 7)).AssertStatusAsync(HttpStatusCode.NoContent);
        await using var scope = _factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<SmartTimetableDbContext>().Database;

        var stored = await database.SqlQueryRaw<string>(
            """
            SELECT s.start_date || ' ' || s.timetable_visibility || ' ' || d.session || ' ' || t.start_time AS Value
            FROM semesters s JOIN day_sessions d ON d.semester_id = s.id JOIN time_slots t ON t.day_session_id = d.id
            """).SingleAsync();

        Assert.Equal("2026-09-05 SCHOOL MORNING 07:00", stored);
        foreach (var statement in new[]
        {
            "UPDATE school_years SET end_date = start_date",
            "UPDATE semesters SET timetable_visibility = 'NOBODY'",
            "UPDATE day_sessions SET day_of_week = 8",
            "UPDATE time_slots SET period_index = 7",
            "UPDATE time_slots SET end_time = '06:00'",
            "DELETE FROM semesters",
        })
        {
            await Assert.ThrowsAsync<SqliteException>(() => database.ExecuteSqlRawAsync(statement));
        }
    }

    public void Dispose()
    {
        _factory.Dispose();
        _factory.DeleteDataDirectory();
    }

    private static object Year(string name, string start, string end, bool isActive = true) =>
        new { name, startDate = start, endDate = end, isActive };

    private static object NewSemester(string name, string start, string end, long? copyFrom = null) =>
        new { name, startDate = start, endDate = end, copyFromSemesterId = copyFrom };

    private static async Task<SchoolYearDetails> CreateYear(HttpClient client, string name, string start, string end) =>
        await Created<SchoolYearDetails>(client.PostAsJsonAsync("/api/school-years", Year(name, start, end)));

    private static async Task<SemesterDetails> CreateSemester(
        HttpClient client, long yearId, string name, string start, string end, long? copyFrom = null) =>
        await Created<SemesterDetails>(client.PostAsJsonAsync(
            $"/api/school-years/{yearId}/semesters", NewSemester(name, start, end, copyFrom)));

    private static async Task<SemesterDetails> CreateFirstSemester(HttpClient client)
    {
        var year = await CreateYear(client, "2026-2027", "2026-09-05", "2027-05-31");
        return await CreateSemester(client, year.Id, "HK1", "2026-09-05", "2027-01-17");
    }

    private static async Task<T> Created<T>(Task<HttpResponseMessage> call)
    {
        using var response = await call;
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<T>(Json))!;
    }

    private static async Task<SemesterDetails> Find(HttpClient client, long id) =>
        (await client.GetFromJsonAsync<SemesterDetails>($"/api/semesters/{id}", Json))!;

    /// <summary>Also gives classes fixed rooms and limits who sees the timetable.</summary>
    private static Task<HttpResponseMessage> Change(
        HttpClient client, SemesterDetails semester, int version, string? name = null) =>
        client.PutAsJsonAsync(
            $"/api/semesters/{semester.Id}",
            new ChangeSemesterRequest(
                name ?? semester.Name,
                semester.StartDate,
                semester.EndDate,
                true,
                TimetableVisibility.Related,
                version),
            Json);

    private static Task<HttpResponseMessage> PutWeek(
        HttpClient client, SemesterDetails semester, params SessionTimes[] sessions) =>
        client.PutAsJsonAsync(
            $"/api/semesters/{semester.Id}/time-slots", new ChangeWeekRequest(sessions, semester.Version), Json);

    /// <summary>A morning with one period of 45 minutes at each of these hours.</summary>
    private static SessionTimes Morning(int dayOfWeek, params int[] hours) => new(
        dayOfWeek,
        Session.Morning,
        [.. hours.Select(hour => new PeriodTimes(new TimeOnly(hour, 0), new TimeOnly(hour, 45)))]);

    private static async Task AssertInvalid(Task<HttpResponseMessage> call, string field, string code)
    {
        using var response = await call;
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("validation_failed", body.RootElement.GetProperty("code").GetString());
        Assert.Equal(code, body.RootElement.GetProperty("errors").GetProperty(field)[0].GetString());
    }
}
