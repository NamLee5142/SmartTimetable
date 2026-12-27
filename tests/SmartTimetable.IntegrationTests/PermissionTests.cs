using System.Net;
using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using SmartTimetable.Api.Authorization;
using SmartTimetable.Domain.Identity;

namespace SmartTimetable.IntegrationTests;

public sealed class PermissionTests : IDisposable
{
    /// <summary>Addresses that every signed-in person, or everybody, may call.</summary>
    private static readonly string[] WithoutPermission =
    [
        "/api/auth/change-password", "/api/auth/login", "/api/auth/logout", "/api/auth/me", "/api/setup",
    ];

    private readonly ApiFactory _factory = new();

    /// <summary>Fails when somebody adds an endpoint and forgets to protect it.</summary>
    [Fact]
    public void Every_address_declares_an_existing_permission()
    {
        var known = typeof(PermissionCodes).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Select(field => (string)field.GetRawConstantValue()!)
            .ToHashSet();
        var endpoints = _factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Select(endpoint => (
                Address: "/" + endpoint.RoutePattern.RawText!.Trim('/'),
                Permission: endpoint.Metadata.GetMetadata<RequiredPermission>()?.Code,
                IsAnonymous: endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null))
            .Where(endpoint => endpoint.Address != "/health")
            .ToList();

        Assert.Equal(
            WithoutPermission,
            endpoints.Where(item => item.Permission is null).Select(item => item.Address).Distinct().Order());
        Assert.All(
            endpoints.Where(item => item.Permission is not null),
            item =>
            {
                Assert.Contains(item.Permission!, known);
                Assert.False(item.IsAnonymous);
            });
    }

    [Theory]
    [InlineData(RoleCodes.SystemAdmin, "/api/users", HttpStatusCode.OK)]
    [InlineData(RoleCodes.AcademicManager, "/api/users", HttpStatusCode.Forbidden)]
    [InlineData(RoleCodes.Principal, "/api/users", HttpStatusCode.Forbidden)]
    [InlineData(RoleCodes.Teacher, "/api/users", HttpStatusCode.Forbidden)]
    [InlineData(RoleCodes.SystemAdmin, "/api/audit-logs", HttpStatusCode.Forbidden)]
    [InlineData(RoleCodes.AcademicManager, "/api/audit-logs", HttpStatusCode.OK)]
    [InlineData(RoleCodes.Principal, "/api/audit-logs", HttpStatusCode.Forbidden)]
    [InlineData(RoleCodes.Teacher, "/api/audit-logs", HttpStatusCode.Forbidden)]
    public async Task Access_follows_the_permissions_of_the_role(string role, string address, HttpStatusCode expected)
    {
        using var client = await _factory.SignInAsync("lan", role);

        await client.GetAsync(address).AssertStatusAsync(expected);
    }

    [Fact]
    public async Task Several_roles_add_up()
    {
        using var client = await _factory.SignInAsync("lan", RoleCodes.AcademicManager, RoleCodes.SystemAdmin);

        await client.GetAsync("/api/users").AssertStatusAsync(HttpStatusCode.OK);
        await client.GetAsync("/api/audit-logs").AssertStatusAsync(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Without_a_session_nothing_is_shown()
    {
        using var client = _factory.CreateClient();

        await client.GetAsync("/api/users").AssertStatusAsync(HttpStatusCode.Unauthorized);
        await client.GetAsync("/api/audit-logs").AssertStatusAsync(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task A_required_password_change_comes_first()
    {
        await _factory.CreateAccountAsync("lan", mustChangePassword: true, RoleCodes.SystemAdmin);
        using var client = _factory.CreateClient();
        await client.LogInAsync("lan");

        await client.GetAsync("/api/users")
            .AssertProblemAsync(HttpStatusCode.Forbidden, "password_change_required");
        await client.GetAsync("/api/auth/me").AssertStatusAsync(HttpStatusCode.OK);
    }

    public void Dispose()
    {
        _factory.Dispose();
        _factory.DeleteDataDirectory();
    }
}
