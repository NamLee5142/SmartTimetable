using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using SmartTimetable.Api.Academic;
using SmartTimetable.Domain.Identity;

namespace SmartTimetable.IntegrationTests;

/// <summary>Short ways to create school data through the API.</summary>
public abstract class SchoolDataTestBase : IAsyncLifetime
{
    protected static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseUpper, allowIntegerValues: false) },
    };

    protected ApiFactory Factory { get; } = new();
    /// <summary>A signed-in Academic Manager.</summary>
    protected HttpClient Manager { get; private set; } = null!;

    public async Task InitializeAsync() =>
        Manager = await Factory.SignInAsync("manager", RoleCodes.AcademicManager);

    public Task DisposeAsync()
    {
        Manager.Dispose();
        Factory.Dispose();
        Factory.DeleteDataDirectory();
        return Task.CompletedTask;
    }

    /// <summary>A year with one semester that teaches on Monday and Tuesday morning.</summary>
    protected async Task<(long Year, long Semester, long[] Sessions)> CreateCalendar()
    {
        var year = await Create("/api/school-years", new { name = "Y1", startDate = "2026-09-05", endDate = "2027-05-31" });
        var semester = await CreateSemester(year, "HK1", "2026-09-05", "2027-01-17", null);
        await Put(
            $"/api/semesters/{semester.Id}/time-slots", new { version = 1, sessions = new[] { Morning(1), Morning(2) } });
        var details = await Manager.GetFromJsonAsync<SemesterDetails>($"/api/semesters/{semester.Id}", Json);
        return (year, semester.Id, [.. details!.Sessions.Select(session => session.Id)]);
    }

    protected async Task<SemesterDetails> CreateSemester(
        long year, string name, string startDate, string endDate, long? copyFromSemesterId)
    {
        var id = await Create(
            $"/api/school-years/{year}/semesters", new { name, startDate, endDate, copyFromSemesterId });
        return (await Manager.GetFromJsonAsync<SemesterDetails>($"/api/semesters/{id}", Json))!;
    }

    protected Task<long> CreateSubject(string code, bool isActive = true) => Create(
        "/api/subjects", new { code, name = code, kind = "ACADEMIC", roomNeed = "STANDARD", isActive });

    protected Task<long> CreateTeacher(string code, long subject) => Create("/api/teachers", Teacher(code, subject));

    protected Task<long> CreateClass(long year, string name, int grade = 10) =>
        Create($"/api/school-years/{year}/classes", new { name, grade });

    protected static object Teacher(string code, long subjectId, string? username = null, int version = 0) =>
        new { code, fullName = "Nguyễn Văn A", subjectId, username, version };

    protected static object Settings(long? teacher, long? room, int version, params long[] sessions) =>
        new { homeroomTeacherId = teacher, homeRoomId = room, allowedSessionIds = sessions, version };

    protected static object Morning(int dayOfWeek) =>
        new { dayOfWeek, session = "MORNING", periods = new[] { new { start = "07:00:00", end = "07:45:00" } } };

    protected async Task<long> Create(string address, object body)
    {
        using var response = await Send("POST", address, body);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<CreatedRecord>())!.Id;
    }

    protected Task Put(string address, object body) =>
        Send("PUT", address, body).AssertStatusAsync(HttpStatusCode.NoContent);

    protected async Task<HttpResponseMessage> Send(string method, string address, object body)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), address);
        request.Content = JsonContent.Create(body);
        return await Manager.SendAsync(request);
    }

    protected async Task<List<T>> List<T>(string address) =>
        (await Manager.GetFromJsonAsync<List<T>>(address, Json))!;

    protected async Task AssertInvalid(string method, string address, object body, string field, string code)
    {
        using var response = await Send(method, address, body);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var answer = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(code, answer.RootElement.GetProperty("errors").GetProperty(field)[0].GetString());
    }
}
