using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace SmartTimetable.IntegrationTests;

public class ApiStartupTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task Api_starts_and_answers_http_calls()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/unknown");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
