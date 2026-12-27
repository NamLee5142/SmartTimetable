using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;

namespace SmartTimetable.IntegrationTests;

/// <summary>Runs the API with its files in a temporary directory.</summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    public string DataDirectory { get; } =
        Path.Combine(Path.GetTempPath(), "SmartTimetable.Tests", Guid.NewGuid().ToString("N"));

    public TestClock Clock { get; } = new();

    /// <summary>The computer that calls the API.</summary>
    public IPAddress ClientAddress { get; set; } = IPAddress.Loopback;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Storage:DataDirectory", DataDirectory);
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<TimeProvider>(Clock);
            services.AddSingleton<IStartupFilter>(new ClientAddressFilter(this));
        });
    }

    public void DeleteDataDirectory()
    {
        // Pooled connections keep the database file open
        SqliteConnection.ClearAllPools();

        if (Directory.Exists(DataDirectory))
        {
            Directory.Delete(DataDirectory, recursive: true);
        }
    }

    public sealed class TestClock : TimeProvider
    {
        private TimeSpan _passed;

        public void Advance(TimeSpan time) => _passed += time;

        public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + _passed;
    }

    /// <summary>The test server has no network, so the address of the caller is set here.</summary>
    private sealed class ClientAddressFilter(ApiFactory factory) : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((http, following) =>
            {
                http.Connection.RemoteIpAddress = factory.ClientAddress;
                return following(http);
            });
            next(app);
        };
    }
}
