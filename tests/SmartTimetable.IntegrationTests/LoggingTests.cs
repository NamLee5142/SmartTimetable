using System.Text.Json;

namespace SmartTimetable.IntegrationTests;

public sealed class LoggingTests : IDisposable
{
    private readonly ApiFactory _factory = new();

    [Fact]
    public async Task Calls_are_logged_as_json_without_the_query_string()
    {
        using (var client = _factory.CreateClient())
        {
            using var response = await client.GetAsync("/health?token=do-not-log-me");
        }

        // Disposing the application flushes and closes the log file
        await _factory.DisposeAsync();

        var file = Assert.Single(Directory.GetFiles(Path.Combine(_factory.DataDirectory, "logs")));
        var lines = await File.ReadAllLinesAsync(file);

        Assert.Contains(lines, line => IsHealthCall(line));
        Assert.DoesNotContain(lines, line => line.Contains("do-not-log-me", StringComparison.Ordinal));
    }

    private static bool IsHealthCall(string line)
    {
        using var entry = JsonDocument.Parse(line);
        return entry.RootElement.TryGetProperty("RequestPath", out var path)
            && path.GetString() == "/health"
            && entry.RootElement.GetProperty("StatusCode").GetInt32() == 200;
    }

    public void Dispose()
    {
        _factory.Dispose();
        _factory.DeleteDataDirectory();
    }
}
