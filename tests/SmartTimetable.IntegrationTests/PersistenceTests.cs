using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SmartTimetable.Domain.Auditing;
using SmartTimetable.Domain.Settings;
using SmartTimetable.Infrastructure.Persistence;

namespace SmartTimetable.IntegrationTests;

public sealed class PersistenceTests : IDisposable
{
    private static readonly DateTime Now = new(2026, 12, 25, 8, 30, 0, DateTimeKind.Utc);

    private readonly ApiFactory _factory = new();

    [Fact]
    public async Task Migrations_match_the_model()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var context = Context(scope);

        Assert.Empty(await context.Database.GetPendingMigrationsAsync());
        Assert.False(context.Database.HasPendingModelChanges());
    }

    [Fact]
    public async Task Connections_enforce_foreign_keys()
    {
        await using var scope = _factory.Services.CreateAsyncScope();

        Assert.Equal(1, await Scalar<int>(Context(scope), "PRAGMA foreign_keys"));
    }

    [Fact]
    public async Task Audit_log_accepts_system_events_and_stores_utc_text()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var context = Context(scope);

        context.AuditLogs.Add(new AuditLog { OccurredAt = Now, Action = "BACKUP" });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var stored = await context.AuditLogs.SingleAsync();
        Assert.Equal(Now, stored.OccurredAt);
        Assert.Equal(DateTimeKind.Utc, stored.OccurredAt.Kind);
        Assert.Equal("2026-12-25T08:30:00.000Z", await Scalar<string>(context, "SELECT occurred_at FROM audit_logs"));
    }

    [Theory]
    [InlineData("UPDATE audit_logs SET action = 'X'")]
    [InlineData("DELETE FROM audit_logs")]
    public async Task Audit_log_cannot_be_changed(string statement)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var context = Context(scope);
        context.AuditLogs.Add(new AuditLog { OccurredAt = Now, Action = "BACKUP" });
        await context.SaveChangesAsync();

        var error = await Assert.ThrowsAsync<SqliteException>(
            () => context.Database.ExecuteSqlRawAsync(statement));

        Assert.Contains("append-only", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Conflicting_edits_are_detected()
    {
        await using var firstScope = _factory.Services.CreateAsyncScope();
        await using var secondScope = _factory.Services.CreateAsyncScope();
        var first = Context(firstScope);
        var second = Context(secondScope);
        first.ApplicationSettings.Add(new ApplicationSetting { Key = "k", Value = "1", UpdatedAt = Now });
        await first.SaveChangesAsync();

        var mine = await first.ApplicationSettings.SingleAsync();
        var theirs = await second.ApplicationSettings.SingleAsync();
        theirs.Value = "2";
        await second.SaveChangesAsync();
        mine.Value = "3";

        Assert.Equal(2, theirs.RowVersion);
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => first.SaveChangesAsync());
    }

    [Fact]
    public async Task Local_times_are_rejected()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var context = Context(scope);
        context.AuditLogs.Add(new AuditLog
        {
            OccurredAt = DateTime.SpecifyKind(Now, DateTimeKind.Local),
            Action = "BACKUP",
        });

        await Assert.ThrowsAnyAsync<Exception>(() => context.SaveChangesAsync());
        Assert.Equal(0, await Scalar<int>(context, "SELECT count(*) FROM audit_logs"));
    }

    public void Dispose()
    {
        _factory.Dispose();
        _factory.DeleteDataDirectory();
    }

    private static SmartTimetableDbContext Context(AsyncServiceScope scope) =>
        scope.ServiceProvider.GetRequiredService<SmartTimetableDbContext>();

    private static async Task<T> Scalar<T>(SmartTimetableDbContext context, string sql)
    {
        await context.Database.OpenConnectionAsync();
        await using var command = context.Database.GetDbConnection().CreateCommand();
        command.CommandText = sql;
        return (T)Convert.ChangeType((await command.ExecuteScalarAsync())!, typeof(T), null);
    }
}
