using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SmartTimetable.Api.Authentication;
using SmartTimetable.Domain.Identity;
using SmartTimetable.Infrastructure.Persistence;

namespace SmartTimetable.IntegrationTests;

public sealed class AuthenticationTests : IDisposable
{
    private const string Password = "correct horse battery";
    private const string NewPassword = "another long password";

    private readonly ApiFactory _factory = new();

    [Fact]
    public async Task Setup_creates_one_administrator_and_then_closes()
    {
        using var client = _factory.CreateClient();
        Assert.True((await client.GetFromJsonAsync<SetupStatus>("/api/setup"))!.Required);

        Assert.Equal(HttpStatusCode.NoContent, await SetUp(client));

        Assert.False((await client.GetFromJsonAsync<SetupStatus>("/api/setup"))!.Required);
        await AssertProblem(
            await PostSetup(client, "other", Password), HttpStatusCode.Conflict, "setup_already_completed");
        Assert.Equal(HttpStatusCode.NoContent, await LogIn(client));
        var me = await client.GetFromJsonAsync<CurrentUser>("/api/auth/me");
        Assert.Equal("admin", me!.Username);
        Assert.False(me.MustChangePassword);
        Assert.Equal([RoleCodes.SystemAdmin], me.Roles);
        Assert.Contains(PermissionCodes.UsersManage, me.Permissions);
        Assert.DoesNotContain(PermissionCodes.TimetablePublish, me.Permissions);
        Assert.Equal(["SETUP_COMPLETED", "LOGIN_SUCCEEDED"], await AuditActions());
    }

    [Fact]
    public async Task Setup_at_the_same_time_creates_only_one_administrator()
    {
        using var client = _factory.CreateClient();

        var results = await Task.WhenAll(
            Enumerable.Range(1, 5).Select(number => PostSetup(client, $"admin{number}", Password)));

        Assert.Single(results, response => response.StatusCode == HttpStatusCode.NoContent);
        Assert.Equal(1, await Query(context => context.Users.CountAsync()));
    }

    [Fact]
    public async Task Setup_is_refused_from_another_computer()
    {
        _factory.ClientAddress = IPAddress.Parse("192.168.1.20");
        using var client = _factory.CreateClient();

        await AssertProblem(
            await PostSetup(client, "admin", Password), HttpStatusCode.Forbidden, "setup_only_on_this_computer");
        Assert.Equal(0, await Query(context => context.Users.CountAsync()));
    }

    [Fact]
    public async Task Setup_reports_every_wrong_field()
    {
        using var client = _factory.CreateClient();

        using var response = await PostSetup(client, "a", "short");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var errors = body.RootElement.GetProperty("errors");
        Assert.Equal("length", errors.GetProperty("username")[0].GetString());
        Assert.Equal("length", errors.GetProperty("password")[0].GetString());
    }

    [Theory]
    [InlineData("/api/auth/login", "{ not json")]
    [InlineData("/api/setup", "{ not json")]
    public async Task Unreadable_input_is_a_bad_request(string address, string body)
    {
        using var client = _factory.CreateClient();
        using var content = new StringContent(body, Encoding.UTF8, "application/json");

        using var response = await client.PostAsync(address, content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task The_session_cookie_is_protected()
    {
        using var client = _factory.CreateClient();
        await SetUp(client);

        using var response = await client.PostAsJsonAsync(
            "/api/auth/login", new LoginRequest("ADMIN", Password));

        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie")).ToLowerInvariant();
        Assert.StartsWith("smarttimetable.session=", cookie, StringComparison.Ordinal);
        Assert.Contains("httponly", cookie, StringComparison.Ordinal);
        Assert.Contains("samesite=strict", cookie, StringComparison.Ordinal);
        Assert.NotEmpty(Directory.GetFiles(Path.Combine(_factory.DataDirectory, "keys")));
    }

    [Fact]
    public async Task Failed_logins_do_not_tell_whether_the_account_exists()
    {
        using var client = _factory.CreateClient();
        await SetUp(client);

        await AssertProblem(await PostLogin(client, "admin", "wrong"), HttpStatusCode.Unauthorized, "login_failed");
        await AssertProblem(await PostLogin(client, "nobody", "wrong"), HttpStatusCode.Unauthorized, "login_failed");
        await AssertProblem(await PostLogin(client, null, null), HttpStatusCode.Unauthorized, "login_failed");
    }

    [Fact]
    public async Task Five_wrong_passwords_lock_the_account_for_fifteen_minutes()
    {
        using var client = _factory.CreateClient();
        await SetUp(client);
        for (var attempt = 0; attempt < 5; attempt++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, await LogIn(client, "wrong"));
        }

        Assert.Equal(HttpStatusCode.Unauthorized, await LogIn(client));
        _factory.Clock.Advance(TimeSpan.FromMinutes(14));
        Assert.Equal(HttpStatusCode.Unauthorized, await LogIn(client));
        _factory.Clock.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal(HttpStatusCode.NoContent, await LogIn(client));

        var actions = await AuditActions();
        Assert.Equal(5, actions.Count(action => action == "LOGIN_FAILED"));
        Assert.Single(actions, "ACCOUNT_LOCKED");
    }

    [Fact]
    public async Task Guesses_sent_at_the_same_time_are_all_counted()
    {
        using var client = _factory.CreateClient();
        await SetUp(client);

        await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => LogIn(client, "wrong")));

        Assert.Equal(HttpStatusCode.Unauthorized, await LogIn(client));
        Assert.Equal(5, (await AuditActions()).Count(action => action == "LOGIN_FAILED"));
    }

    [Fact]
    public async Task A_correct_login_starts_the_count_again()
    {
        using var client = _factory.CreateClient();
        await SetUp(client);

        for (var round = 0; round < 2; round++)
        {
            for (var attempt = 0; attempt < 4; attempt++)
            {
                await LogIn(client, "wrong");
            }

            Assert.Equal(HttpStatusCode.NoContent, await LogIn(client));
        }
    }

    [Theory]
    [InlineData("GET", "/api/auth/me")]
    [InlineData("POST", "/api/auth/logout")]
    [InlineData("POST", "/api/auth/change-password")]
    public async Task Private_addresses_need_a_session(string method, string address)
    {
        using var client = _factory.CreateClient();
        using var request = new HttpRequestMessage(new HttpMethod(method), address)
        {
            Content = method == "POST" ? JsonContent.Create(new { }) : null,
        };

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Logging_out_ends_the_session()
    {
        using var client = await SignedInClient();

        using var response = await client.PostAsync("/api/auth/logout", null);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, await Me(client));
        Assert.Contains("LOGGED_OUT", await AuditActions());
    }

    [Fact]
    public async Task An_idle_session_ends()
    {
        using var client = await SignedInClient();

        _factory.Clock.Advance(TimeSpan.FromHours(7));
        Assert.Equal(HttpStatusCode.OK, await Me(client));
        _factory.Clock.Advance(TimeSpan.FromHours(7));
        Assert.Equal(HttpStatusCode.OK, await Me(client));
        _factory.Clock.Advance(TimeSpan.FromHours(9));
        Assert.Equal(HttpStatusCode.Unauthorized, await Me(client));
    }

    [Fact]
    public async Task Deactivating_an_account_ends_its_sessions_and_blocks_login()
    {
        using var client = await SignedInClient();

        await Query(context => context.Database.ExecuteSqlRawAsync("UPDATE users SET is_active = 0"));

        Assert.Equal(HttpStatusCode.Unauthorized, await Me(client));
        Assert.Equal(HttpStatusCode.Unauthorized, await LogIn(client));
    }

    [Fact]
    public async Task Changing_the_password_ends_only_the_other_sessions()
    {
        using var client = await SignedInClient();
        using var other = _factory.CreateClient();
        await LogIn(other);

        using var response = await PostPassword(client, Password, NewPassword);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, await Me(client));
        Assert.Equal(HttpStatusCode.Unauthorized, await Me(other));
        Assert.Equal(HttpStatusCode.Unauthorized, await LogIn(other));
        Assert.Equal(HttpStatusCode.NoContent, await LogIn(other, NewPassword));
    }

    [Fact]
    public async Task A_password_change_needs_the_current_password_and_a_good_new_one()
    {
        using var client = await SignedInClient();

        await AssertProblem(
            await PostPassword(client, "wrong", NewPassword), HttpStatusCode.BadRequest, "current_password_wrong");
        await AssertProblem(
            await PostPassword(client, Password, "short"), HttpStatusCode.BadRequest, "validation_failed");
        await AssertProblem(
            await PostPassword(client, Password, Password), HttpStatusCode.BadRequest, "validation_failed");
        Assert.Equal(HttpStatusCode.NoContent, await LogIn(client));
    }

    [Fact]
    public async Task A_person_with_a_given_password_can_sign_in_and_must_change_it()
    {
        using var client = _factory.CreateClient();
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var hash = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>().HashPassword(null!, Password);
            var context = scope.ServiceProvider.GetRequiredService<SmartTimetableDbContext>();
            context.Users.Add(new User("admin", hash, "Lan", DateTime.UtcNow));
            await context.SaveChangesAsync();
        }

        await LogIn(client);
        Assert.True((await client.GetFromJsonAsync<CurrentUser>("/api/auth/me"))!.MustChangePassword);
        await PostPassword(client, Password, NewPassword);
        Assert.False((await client.GetFromJsonAsync<CurrentUser>("/api/auth/me"))!.MustChangePassword);
    }

    [Theory]
    [InlineData(true, false, false)]
    [InlineData(true, true, true)]
    [InlineData(false, false, true)]
    public async Task Other_addresses_wait_for_a_required_password_change(
        bool mustChange, bool isMarked, bool isAllowed)
    {
        var http = new DefaultHttpContext();
        http.Features.Set(new User("lan", "hash", "Lan", DateTime.UtcNow) { MustChangePassword = mustChange });
        http.SetEndpoint(new Endpoint(
            null, new EndpointMetadataCollection(isMarked ? [new AllowBeforePasswordChange()] : []), null));
        var wasCalled = false;

        await PasswordChangeFilter.InvokeAsync(new DefaultEndpointFilterInvocationContext(http), _ =>
        {
            wasCalled = true;
            return ValueTask.FromResult<object?>(null);
        });

        Assert.Equal(isAllowed, wasCalled);
    }

    [Fact]
    public async Task Passwords_are_never_written_to_disk()
    {
        using (var client = await SignedInClient())
        {
            await LogIn(client, "wrong-password-typed");
            await PostPassword(client, Password, NewPassword);
        }

        await _factory.DisposeAsync();
        SqliteConnection.ClearAllPools();

        foreach (var file in Directory.GetFiles(_factory.DataDirectory, "*", SearchOption.AllDirectories))
        {
            var text = Encoding.UTF8.GetString(await File.ReadAllBytesAsync(file));
            Assert.DoesNotContain(Password, text, StringComparison.Ordinal);
            Assert.DoesNotContain(NewPassword, text, StringComparison.Ordinal);
            Assert.DoesNotContain("wrong-password-typed", text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Calls_under_another_host_name_are_refused()
    {
        using var client = _factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/setup");
        request.Headers.Host = "evil.example";

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    public void Dispose()
    {
        _factory.Dispose();
        _factory.DeleteDataDirectory();
    }

    private async Task<HttpClient> SignedInClient()
    {
        var client = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.NoContent, await SetUp(client));
        Assert.Equal(HttpStatusCode.NoContent, await LogIn(client));
        return client;
    }

    private static Task<HttpResponseMessage> PostSetup(HttpClient client, string username, string password) =>
        client.PostAsJsonAsync("/api/setup", new SetupRequest(username, "Quản trị", password));

    private static async Task<HttpStatusCode> SetUp(HttpClient client)
    {
        using var response = await PostSetup(client, "admin", Password);
        return response.StatusCode;
    }

    private static Task<HttpResponseMessage> PostLogin(HttpClient client, string? username, string? password) =>
        client.PostAsJsonAsync("/api/auth/login", new LoginRequest(username, password));

    private static async Task<HttpStatusCode> LogIn(HttpClient client, string password = Password)
    {
        using var response = await PostLogin(client, "admin", password);
        return response.StatusCode;
    }

    private static Task<HttpResponseMessage> PostPassword(HttpClient client, string current, string next) =>
        client.PostAsJsonAsync("/api/auth/change-password", new ChangePasswordRequest(current, next));

    private static async Task<HttpStatusCode> Me(HttpClient client)
    {
        using var response = await client.GetAsync("/api/auth/me");
        return response.StatusCode;
    }

    private static async Task AssertProblem(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        using (response)
        {
            Assert.Equal(status, response.StatusCode);
            using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.Equal(code, body.RootElement.GetProperty("code").GetString());
        }
    }

    private Task<List<string>> AuditActions() => Query(
        context => context.AuditLogs.OrderBy(log => log.Id).Select(log => log.Action).ToListAsync());

    private async Task<T> Query<T>(Func<SmartTimetableDbContext, Task<T>> query)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<SmartTimetableDbContext>());
    }
}
