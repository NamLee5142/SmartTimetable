using System.Reflection;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using SmartTimetable.Domain.Auditing;
using SmartTimetable.Domain.Identity;
using SmartTimetable.Infrastructure.Persistence;

namespace SmartTimetable.IntegrationTests;

public sealed class IdentityPersistenceTests : IDisposable
{
    private static readonly DateTime Now = new(2026, 12, 27, 8, 0, 0, DateTimeKind.Utc);

    private readonly ApiFactory _factory = new();

    /// <summary>Written by hand from the specification, so that a wrong seed is noticed.</summary>
    [Theory]
    [InlineData(
        "TEACHER",
        "teacher_requests.submit teacher_requests.read_own timetable.read_published timetable.read_preview")]
    [InlineData(
        "ACADEMIC_MANAGER",
        "academic.read academic.manage teacher_requests.read_all teacher_requests.review "
        + "constraints.read constraints.manage scheduling.read scheduling.run scheduling.cancel "
        + "timetable.read_published timetable.read_preview timetable.read_all timetable.edit_draft "
        + "timetable.approve timetable.publish reports.read audit.read")]
    [InlineData("PRINCIPAL", "timetable.read_published reports.read")]
    [InlineData("SYSTEM_ADMIN", "users.read users.manage system.configure backup.create backup.restore")]
    public async Task Each_role_has_exactly_its_permissions(string role, string expected)
    {
        await using var scope = _factory.Services.CreateAsyncScope();

        var stored = await Context(scope).Roles
            .Where(item => item.Code == role)
            .SelectMany(item => item.Permissions)
            .Select(permission => permission.Code)
            .ToListAsync();

        Assert.Equal(expected.Split(' ').Order(), stored.Order());
    }

    [Fact]
    public async Task Every_known_role_and_permission_is_stored()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var context = Context(scope);

        Assert.Equal(
            Constants(typeof(RoleCodes)), (await context.Roles.Select(role => role.Code).ToListAsync()).Order());
        Assert.Equal(
            Constants(typeof(PermissionCodes)),
            (await context.Permissions.Select(permission => permission.Code).ToListAsync()).Order());
    }

    [Fact]
    public async Task An_account_keeps_its_data_and_may_have_several_roles()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var context = Context(scope);
        var user = new User("lan", "hash", "Lan", Now);
        for (var failure = 0; failure < User.MaxFailedLogins; failure++)
        {
            user.RegisterFailedLogin(Now);
        }

        foreach (var role in await context.Roles
            .Where(role => role.Code == RoleCodes.Teacher || role.Code == RoleCodes.AcademicManager)
            .ToListAsync())
        {
            user.Roles.Add(role);
        }

        context.Users.Add(user);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var stored = await context.Users.Include(item => item.Roles).SingleAsync();
        Assert.Equal("LAN", stored.UsernameNormalized);
        Assert.Equal(user.SecurityStamp, stored.SecurityStamp);
        Assert.Equal(Now + User.LockoutDuration, stored.LockoutUntil);
        Assert.Equal(2, stored.Roles.Count);
    }

    [Fact]
    public async Task Usernames_are_unique_regardless_of_case()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var context = Context(scope);
        context.Users.AddRange(new User("lan", "hash", "Lan", Now), new User("LAN", "hash", "Lan", Now));

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    [Fact]
    public async Task An_account_in_the_audit_log_cannot_be_deleted()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var context = Context(scope);
        var user = new User("lan", "hash", "Lan", Now);
        context.Users.Add(user);
        await context.SaveChangesAsync();
        context.AuditLogs.Add(new AuditLog { OccurredAt = Now, Action = "LOGIN", ActorUserId = user.Id });
        await context.SaveChangesAsync();

        await Assert.ThrowsAsync<SqliteException>(
            () => context.Database.ExecuteSqlRawAsync("DELETE FROM users"));
    }

    [Theory]
    [InlineData("INSERT INTO audit_logs (occurred_at, action, actor_user_id) VALUES ('x', 'x', 99)")]
    [InlineData("INSERT INTO application_settings VALUES ('k', 'v', 99, 'x', 1)")]
    [InlineData("INSERT INTO user_roles (user_id, role_id) VALUES (99, 1)")]
    public async Task Unknown_accounts_are_rejected(string statement)
    {
        await using var scope = _factory.Services.CreateAsyncScope();

        var error = await Assert.ThrowsAsync<SqliteException>(
            () => Context(scope).Database.ExecuteSqlRawAsync(statement));

        Assert.Contains("FOREIGN KEY", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Upgrading_an_older_database_keeps_its_data_and_protects_the_audit_log()
    {
        Directory.CreateDirectory(_factory.DataDirectory);
        var file = Path.Combine(_factory.DataDirectory, "old.db");
        await using var context = new SmartTimetableDbContext(
            new DbContextOptionsBuilder<SmartTimetableDbContext>()
                .UseSqlite($"Data Source={file};Foreign Keys=True")
                .Options);
        await context.GetService<IMigrator>().MigrateAsync("InitialSchema");
        await context.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO audit_logs (occurred_at, action) VALUES ('2026-12-25T08:30:00.000Z', 'BACKUP');
            INSERT INTO application_settings (key, value, updated_at, row_version)
            VALUES ('k', 'v', '2026-12-25T08:30:00.000Z', 3);
            """);

        await context.Database.MigrateAsync();

        Assert.Equal("BACKUP", (await context.AuditLogs.SingleAsync()).Action);
        Assert.Equal(3, (await context.ApplicationSettings.SingleAsync()).RowVersion);
        await Assert.ThrowsAsync<SqliteException>(
            () => context.Database.ExecuteSqlRawAsync("DELETE FROM audit_logs"));
        await Assert.ThrowsAsync<SqliteException>(
            () => context.Database.ExecuteSqlRawAsync("UPDATE audit_logs SET action = 'X'"));
    }

    public void Dispose()
    {
        _factory.Dispose();
        _factory.DeleteDataDirectory();
    }

    private static SmartTimetableDbContext Context(AsyncServiceScope scope) =>
        scope.ServiceProvider.GetRequiredService<SmartTimetableDbContext>();

    private static IEnumerable<string> Constants(Type type) =>
        type.GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(field => field.IsLiteral)
            .Select(field => (string)field.GetRawConstantValue()!)
            .Order();
}
