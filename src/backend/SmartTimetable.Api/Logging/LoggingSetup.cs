using Serilog;
using Serilog.Formatting.Compact;
using SmartTimetable.Infrastructure.Storage;

namespace SmartTimetable.Api.Logging;

public static class LoggingSetup
{
    private const int RetainedFiles = 31;
    private const long MaxFileBytes = 50 * 1024 * 1024;

    /// <summary>Writes structured logs to the console and to one JSON file per day.</summary>
    public static IServiceCollection AddLocalLogging(this IServiceCollection services) =>
        services.AddSerilog(
            (provider, logger) => logger
                .ReadFrom.Configuration(provider.GetRequiredService<IConfiguration>())
                .Enrich.FromLogContext()
                .WriteTo.Console()
                .WriteTo.File(
                    new CompactJsonFormatter(),
                    Path.Combine(provider.GetRequiredService<DataPaths>().Logs, "smarttimetable-.log"),
                    rollingInterval: RollingInterval.Day,
                    fileSizeLimitBytes: MaxFileBytes,
                    rollOnFileSizeLimit: true,
                    retainedFileCountLimit: RetainedFiles),
            preserveStaticLogger: true);
}
