using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using SmartTimetable.Domain.Identity;
using SmartTimetable.Infrastructure.Audit;
using SmartTimetable.Infrastructure.Storage;

namespace SmartTimetable.Infrastructure.Authentication;

public static class AccountSetup
{
    /// <summary>Follows the OWASP advice for PBKDF2 with HMAC-SHA512.</summary>
    private const int HashIterations = 210_000;

    public static IServiceCollection AddAccounts(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.Configure<PasswordHasherOptions>(options => options.IterationCount = HashIterations);
        services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();
        services.AddScoped<AuditTrail>();
        services.AddScoped<AuditLogReader>();
        services.AddScoped<AccountService>();
        services.AddScoped<UserService>();

        // The keys are kept with the data, so a restart of the service does not sign everybody out
        var protection = services.AddDataProtection().SetApplicationName("SmartTimetable");
        if (OperatingSystem.IsWindows())
        {
            protection.ProtectKeysWithDpapi();
        }

        services.AddOptions<KeyManagementOptions>().Configure<DataPaths, ILoggerFactory>(
            (options, paths, logs) => options.XmlRepository =
                new FileSystemXmlRepository(new DirectoryInfo(paths.Keys), logs));
        return services;
    }
}
