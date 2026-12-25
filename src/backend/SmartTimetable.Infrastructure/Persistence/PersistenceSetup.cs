using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SmartTimetable.Infrastructure.Storage;

namespace SmartTimetable.Infrastructure.Persistence;

public static class PersistenceSetup
{
    private const int BusyTimeoutSeconds = 15;

    public static IServiceCollection AddPersistence(this IServiceCollection services) =>
        services.AddDbContext<SmartTimetableDbContext>((provider, options) =>
            options.UseSqlite(ConnectionString(provider.GetRequiredService<DataPaths>().Database)));

    /// <summary>Creates the database or upgrades it to the current version.</summary>
    public static async Task MigrateDatabaseAsync(this IServiceProvider services)
    {
        Directory.CreateDirectory(services.GetRequiredService<DataPaths>().Root);

        await using var scope = services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<SmartTimetableDbContext>();
        await context.Database.MigrateAsync();
    }

    internal static string ConnectionString(string file) =>
        new SqliteConnectionStringBuilder
        {
            DataSource = file,
            ForeignKeys = true,
            DefaultTimeout = BusyTimeoutSeconds,
        }.ToString();
}
