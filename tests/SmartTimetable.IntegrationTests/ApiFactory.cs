using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;

namespace SmartTimetable.IntegrationTests;

/// <summary>Runs the API with its files in a temporary directory.</summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    public string DataDirectory { get; } =
        Path.Combine(Path.GetTempPath(), "SmartTimetable.Tests", Guid.NewGuid().ToString("N"));

    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder.UseSetting("Storage:DataDirectory", DataDirectory);

    public void DeleteDataDirectory()
    {
        // Pooled connections keep the database file open
        SqliteConnection.ClearAllPools();

        if (Directory.Exists(DataDirectory))
        {
            Directory.Delete(DataDirectory, recursive: true);
        }
    }
}
