using System.Net;

namespace SmartTimetable.IntegrationTests;

public sealed class HealthEndpointTests : IDisposable
{
    private readonly ApiFactory _factory = new();

    [Fact]
    public async Task Health_reports_healthy_without_details()
    {
        using var client = _factory.CreateClient();

        using var response = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Unknown_address_returns_not_found()
    {
        using var client = _factory.CreateClient();

        using var response = await client.GetAsync("/unknown");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    public void Dispose()
    {
        _factory.Dispose();
        _factory.DeleteDataDirectory();
    }
}
