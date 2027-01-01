using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using SmartTimetable.Api.Authentication;
using SmartTimetable.Api.Paging;
using SmartTimetable.Api.Users;
using SmartTimetable.Domain.Identity;
using SmartTimetable.Infrastructure.Audit;
using SmartTimetable.Infrastructure.Authentication;

namespace SmartTimetable.IntegrationTests;

public sealed class UserManagementTests : IDisposable
{
    private readonly ApiFactory _factory = new();

    [Fact]
    public async Task A_new_account_can_sign_in_with_the_given_password()
    {
        using var admin = await _factory.SignInAsync("admin", RoleCodes.SystemAdmin);

        using var response = await Create(admin, "Đức", RoleCodes.Teacher, RoleCodes.AcademicManager);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = (await response.Content.ReadFromJsonAsync<UserDetails>())!;
        Assert.Equal($"/api/users/{created.Id}", response.Headers.Location!.ToString());
        Assert.Equal([RoleCodes.AcademicManager, RoleCodes.Teacher], created.Roles);
        Assert.True(created.MustChangePassword);
        Assert.DoesNotContain("hash", await response.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
        using var client = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.NoContent, await client.LogInAsync("đức"));
    }

    [Fact]
    public async Task Wrong_input_and_taken_usernames_are_refused()
    {
        using var admin = await _factory.SignInAsync("admin", RoleCodes.SystemAdmin);

        await Create(admin, "ADMIN", RoleCodes.Teacher).AssertProblemAsync(HttpStatusCode.Conflict, "username_taken");
        await Create(admin, "lan").AssertProblemAsync(HttpStatusCode.BadRequest, "validation_failed");
        await Create(admin, "lan", "OWNER").AssertProblemAsync(HttpStatusCode.BadRequest, "validation_failed");
        await admin.PostAsJsonAsync("/api/users", new { }).AssertProblemAsync(
            HttpStatusCode.BadRequest, "validation_failed");
    }

    [Fact]
    public async Task Accounts_are_listed_in_pages()
    {
        using var admin = await _factory.SignInAsync("admin", RoleCodes.SystemAdmin);
        await _factory.CreateAccountAsync("mai", false, RoleCodes.Teacher);
        await _factory.CreateAccountAsync("Lan", false, RoleCodes.Teacher);

        var page = await admin.GetFromJsonAsync<Page<UserDetails>>("/api/users?page=2&pageSize=2");

        Assert.Equal(3, page!.Total);
        Assert.Equal("mai", Assert.Single(page.Items).Username);
        await admin.GetAsync("/api/users?page=2147483647&pageSize=-1").AssertStatusAsync(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData("nguyen duc", "gv01")]
    [InlineData(" GV0", "gv01", "gv02")]
    [InlineData("Lê", "gv02")]
    [InlineData("nobody")]
    public async Task Accounts_are_found_by_a_part_of_their_names(string search, params string[] expected)
    {
        using var admin = await _factory.SignInAsync("admin", RoleCodes.SystemAdmin);
        (await Create(admin, "gv01", RoleCodes.Teacher)).Dispose();
        (await Create(admin, "gv02", RoleCodes.Teacher)).Dispose();
        await PutDetails(admin, await Find(admin, "gv01"), "Nguyễn Đức Ánh", RoleCodes.Teacher)
            .AssertStatusAsync(HttpStatusCode.NoContent);
        await PutDetails(admin, await Find(admin, "gv02"), "Lê Bình", RoleCodes.Teacher)
            .AssertStatusAsync(HttpStatusCode.NoContent);

        var page = await admin.GetFromJsonAsync<Page<UserDetails>>(
            $"/api/users?pageSize=1&search={Uri.EscapeDataString(search)}");

        Assert.Equal(expected.Length, page!.Total);
        Assert.Equal(expected.Take(1), page.Items.Select(user => user.Username));
    }

    [Fact]
    public async Task A_new_name_ends_no_session_and_is_audited_without_the_names()
    {
        using var admin = await _factory.SignInAsync("admin", RoleCodes.SystemAdmin);
        using var manager = await _factory.SignInAsync("manager", RoleCodes.AcademicManager);
        var user = await Find(admin, "manager");

        await PutDetails(admin, user, " ", RoleCodes.AcademicManager)
            .AssertProblemAsync(HttpStatusCode.BadRequest, "validation_failed");
        await PutDetails(admin, user, " Trần Hoa ", RoleCodes.AcademicManager)
            .AssertStatusAsync(HttpStatusCode.NoContent);

        Assert.Equal("Trần Hoa", (await manager.GetFromJsonAsync<CurrentUser>("/api/auth/me"))!.DisplayName);
        var log = Assert.Single((await Logs(manager, "?action=USER_NAME_CHANGED")).Items);
        Assert.Null(log.OldValue);
        Assert.Null(log.NewValue);
        Assert.Equal(0, (await Logs(manager, "?action=USER_ROLES_CHANGED")).Total);
    }

    [Fact]
    public async Task New_roles_apply_after_signing_in_again()
    {
        using var admin = await _factory.SignInAsync("admin", RoleCodes.SystemAdmin);
        using var teacher = await _factory.SignInAsync("lan", RoleCodes.Teacher);
        var user = await Find(admin, "lan");

        await PutRoles(admin, user, RoleCodes.AcademicManager).AssertStatusAsync(HttpStatusCode.NoContent);

        await teacher.GetAsync("/api/auth/me").AssertStatusAsync(HttpStatusCode.Unauthorized);
        await teacher.LogInAsync("lan");
        var me = await teacher.GetFromJsonAsync<CurrentUser>("/api/auth/me");
        Assert.Equal([RoleCodes.AcademicManager], me!.Roles);
    }

    [Fact]
    public async Task Nobody_can_manage_their_own_account()
    {
        using var admin = await _factory.SignInAsync("admin", RoleCodes.SystemAdmin);
        await _factory.CreateAccountAsync("other", false, RoleCodes.SystemAdmin);
        var me = await Find(admin, "admin");

        await PutRoles(admin, me, RoleCodes.SystemAdmin, RoleCodes.AcademicManager)
            .AssertProblemAsync(HttpStatusCode.Forbidden, "own_account");
        await Post(admin, me, "deactivate").AssertProblemAsync(HttpStatusCode.Forbidden, "own_account");
        await Reset(admin, me, "some other password").AssertProblemAsync(HttpStatusCode.Forbidden, "own_account");
        Assert.Equal([RoleCodes.SystemAdmin], (await Find(admin, "admin")).Roles);

        // Otherwise nobody could correct the name of the only administrator
        await PutDetails(admin, me, "Lê An", RoleCodes.SystemAdmin).AssertStatusAsync(HttpStatusCode.NoContent);
        Assert.Equal("Lê An", (await Find(admin, "admin")).DisplayName);
    }

    /// <summary>The first administrator was deactivated just after sending this change.</summary>
    [Fact]
    public async Task The_last_active_administrator_stays()
    {
        using var admin = await _factory.SignInAsync("admin", RoleCodes.SystemAdmin);
        var last = await Find(admin, "admin");
        var formerId = await _factory.CreateAccountAsync("former", false, RoleCodes.SystemAdmin);
        await Post(admin, await Find(admin, "former"), "deactivate").AssertStatusAsync(HttpStatusCode.NoContent);

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserService>();
            Assert.Equal(
                UserChangeResult.LastAdministrator,
                await users.SetActiveAsync(formerId, last.Id, last.Version, false, CancellationToken.None));
        }

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserService>();
            Assert.Equal(
                UserChangeResult.LastAdministrator,
                await users.ChangeDetailsAsync(
                    formerId, last.Id, last.Version, "An", [RoleCodes.Teacher], CancellationToken.None));
        }

        await admin.GetAsync("/api/users").AssertStatusAsync(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Deactivated_accounts_can_be_activated_again()
    {
        using var admin = await _factory.SignInAsync("admin", RoleCodes.SystemAdmin);
        using var teacher = await _factory.SignInAsync("lan", RoleCodes.Teacher);

        await Post(admin, await Find(admin, "lan"), "deactivate").AssertStatusAsync(HttpStatusCode.NoContent);
        await teacher.GetAsync("/api/auth/me").AssertStatusAsync(HttpStatusCode.Unauthorized);
        Assert.Equal(HttpStatusCode.Unauthorized, await teacher.LogInAsync("lan"));

        await Post(admin, await Find(admin, "lan"), "activate").AssertStatusAsync(HttpStatusCode.NoContent);
        Assert.Equal(HttpStatusCode.NoContent, await teacher.LogInAsync("lan"));
    }

    [Fact]
    public async Task A_password_reset_unlocks_the_account_and_must_be_replaced()
    {
        using var admin = await _factory.SignInAsync("admin", RoleCodes.SystemAdmin);
        using var teacher = await _factory.SignInAsync("lan", RoleCodes.Teacher);
        for (var attempt = 0; attempt < User.MaxFailedLogins; attempt++)
        {
            await teacher.LogInAsync("lan", "wrong");
        }

        var locked = await Find(admin, "lan");
        Assert.NotNull(locked.LockoutUntil);
        await Reset(admin, locked, "short").AssertProblemAsync(HttpStatusCode.BadRequest, "validation_failed");
        await Reset(admin, locked, "a fresh password").AssertStatusAsync(HttpStatusCode.NoContent);

        await teacher.GetAsync("/api/auth/me").AssertStatusAsync(HttpStatusCode.Unauthorized);
        Assert.Equal(HttpStatusCode.Unauthorized, await teacher.LogInAsync("lan"));
        Assert.Equal(HttpStatusCode.NoContent, await teacher.LogInAsync("lan", "a fresh password"));
        Assert.True((await Find(admin, "lan")).MustChangePassword);
    }

    [Fact]
    public async Task Outdated_changes_and_unknown_accounts_are_refused()
    {
        using var admin = await _factory.SignInAsync("admin", RoleCodes.SystemAdmin);
        await _factory.CreateAccountAsync("lan", false, RoleCodes.Teacher);
        var seen = await Find(admin, "lan");
        await PutRoles(admin, seen, RoleCodes.Principal).AssertStatusAsync(HttpStatusCode.NoContent);

        await PutRoles(admin, seen, RoleCodes.AcademicManager)
            .AssertProblemAsync(HttpStatusCode.Conflict, "changed_by_someone_else");
        await Post(admin, seen with { Id = 999 }, "deactivate")
            .AssertProblemAsync(HttpStatusCode.NotFound, "user_not_found");
        await admin.GetAsync("/api/users/999").AssertProblemAsync(HttpStatusCode.NotFound, "user_not_found");
    }

    [Fact]
    public async Task The_academic_manager_sees_what_the_administrator_did()
    {
        using var admin = await _factory.SignInAsync("admin", RoleCodes.SystemAdmin);
        using var manager = await _factory.SignInAsync("manager", RoleCodes.AcademicManager);
        (await Create(admin, "đức", RoleCodes.Teacher)).Dispose();
        await PutRoles(admin, await Find(admin, "đức"), RoleCodes.AcademicManager)
            .AssertStatusAsync(HttpStatusCode.NoContent);
        await Reset(admin, await Find(admin, "đức"), "a secret password").AssertStatusAsync(HttpStatusCode.NoContent);

        var id = (await Find(admin, "đức")).Id;
        var logs = await Logs(manager, $"?entityType=User&entityId={id}");

        Assert.Equal(["PASSWORD_RESET", "USER_ROLES_CHANGED", "USER_CREATED"], logs.Items.Select(log => log.Action));
        Assert.All(logs.Items, log =>
        {
            Assert.Equal("admin", log.ActorUsername);
            Assert.Equal("đức", log.EntityName);
            Assert.Matches("^[0-9a-f]{32}$", log.CorrelationId);
        });
        Assert.Equal("""["TEACHER"]""", logs.Items[1].OldValue);
        Assert.Equal("""["ACADEMIC_MANAGER"]""", logs.Items[1].NewValue);
        Assert.Equal("""{"username":"đức","roles":["TEACHER"]}""", logs.Items[2].NewValue);
        Assert.Null(logs.Items[0].NewValue);
    }

    [Fact]
    public async Task Audit_records_are_filtered_and_paged()
    {
        using var manager = await _factory.SignInAsync("manager", RoleCodes.AcademicManager);
        _factory.Clock.Advance(TimeSpan.FromHours(2));
        var later = Uri.EscapeDataString(_factory.Clock.GetUtcNow().AddHours(-1).ToString("O"));
        await manager.LogInAsync("manager", "wrong");
        await manager.LogInAsync("manager");

        Assert.Equal(3, (await Logs(manager, "")).Total);
        Assert.Equal(2, (await Logs(manager, $"?from={later}")).Total);
        Assert.Equal(1, (await Logs(manager, $"?until={later}")).Total);
        Assert.Null(Assert.Single((await Logs(manager, "?action=LOGIN_FAILED")).Items).ActorUserId);
        var second = await Logs(manager, "?page=2&pageSize=1");
        Assert.Equal(3, second.Total);
        Assert.Equal("LOGIN_FAILED", Assert.Single(second.Items).Action);
    }

    public void Dispose()
    {
        _factory.Dispose();
        _factory.DeleteDataDirectory();
    }

    private static Task<HttpResponseMessage> Create(HttpClient admin, string username, params string[] roles) =>
        admin.PostAsJsonAsync(
            "/api/users", new CreateUserRequest(username, "Nguyễn Văn A", TestAccounts.Password, roles));

    private static async Task<UserDetails> Find(HttpClient admin, string username) =>
        (await admin.GetFromJsonAsync<Page<UserDetails>>("/api/users"))!
            .Items.Single(user => user.Username == username);

    private static Task<HttpResponseMessage> PutRoles(HttpClient admin, UserDetails user, params string[] roles) =>
        PutDetails(admin, user, user.DisplayName, roles);

    private static Task<HttpResponseMessage> PutDetails(
        HttpClient admin, UserDetails user, string displayName, params string[] roles) =>
        admin.PutAsJsonAsync($"/api/users/{user.Id}", new ChangeUserRequest(displayName, roles, user.Version));

    private static Task<HttpResponseMessage> Post(HttpClient admin, UserDetails user, string action) =>
        admin.PostAsJsonAsync($"/api/users/{user.Id}/{action}", new VersionRequest(user.Version));

    private static Task<HttpResponseMessage> Reset(HttpClient admin, UserDetails user, string password) =>
        admin.PostAsJsonAsync(
            $"/api/users/{user.Id}/reset-password", new ResetPasswordRequest(password, user.Version));

    private static async Task<Page<AuditLogEntry>> Logs(HttpClient manager, string query) =>
        (await manager.GetFromJsonAsync<Page<AuditLogEntry>>("/api/audit-logs" + query))!;
}
