using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SmartTimetable.Api.Authentication;
using SmartTimetable.Domain.Identity;
using SmartTimetable.Infrastructure.Persistence;

namespace SmartTimetable.IntegrationTests;

internal static class TestAccounts
{
    public const string Password = "a long test password";

    public static async Task<long> CreateAccountAsync(
        this ApiFactory factory, string username, bool mustChangePassword, params string[] roles)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<SmartTimetableDbContext>();
        var hash = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>().HashPassword(null!, Password);
        var user = new User(username, hash, username, DateTime.UtcNow) { MustChangePassword = mustChangePassword };
        foreach (var role in await context.Roles.Where(role => roles.Contains(role.Code)).ToListAsync())
        {
            user.Roles.Add(role);
        }

        context.Users.Add(user);
        await context.SaveChangesAsync();
        return user.Id;
    }

    /// <summary>Creates an account with these roles and signs it in.</summary>
    public static async Task<HttpClient> SignInAsync(this ApiFactory factory, string username, params string[] roles)
    {
        await factory.CreateAccountAsync(username, mustChangePassword: false, roles);
        var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.NoContent, await client.LogInAsync(username));
        return client;
    }

    public static async Task<HttpStatusCode> LogInAsync(
        this HttpClient client, string username, string password = Password)
    {
        using var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(username, password));
        return response.StatusCode;
    }

    public static async Task AssertProblemAsync(
        this Task<HttpResponseMessage> call, HttpStatusCode status, string code)
    {
        using var response = await call;
        Assert.Equal(status, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(code, body.RootElement.GetProperty("code").GetString());
    }

    public static async Task AssertStatusAsync(this Task<HttpResponseMessage> call, HttpStatusCode status)
    {
        using var response = await call;
        Assert.Equal(status, response.StatusCode);
    }
}
