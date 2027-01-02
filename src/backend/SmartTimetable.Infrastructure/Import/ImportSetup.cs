using Microsoft.Extensions.DependencyInjection;

namespace SmartTimetable.Infrastructure.Import;

public static class ImportSetup
{
    public static IServiceCollection AddImport(this IServiceCollection services) =>
        services.AddSingleton<ImportFileReader>().AddScoped<ImportService>();
}
