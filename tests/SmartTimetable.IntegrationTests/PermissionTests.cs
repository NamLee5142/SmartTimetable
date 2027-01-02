using System.Net;
using System.Net.Http.Json;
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

    /// <summary>
    /// Who may call what. This is written out instead of read from the application,
    /// so a changed permission or role shows up here as a failure.
    /// </summary>
    private static readonly Dictionary<string, string[]> AllowedRoles = new()
    {
        ["DELETE /api/pinned-lessons/{id:long}"] = [RoleCodes.AcademicManager],
        ["DELETE /api/semesters/{id:long}/pinned-lessons/by-subject"] = [RoleCodes.AcademicManager],
        ["GET /api/semesters/{id:long}/pinned-lessons"] = [RoleCodes.AcademicManager],
        ["POST /api/semesters/{id:long}/pinned-lessons"] = [RoleCodes.AcademicManager],
        ["POST /api/semesters/{id:long}/pinned-lessons/by-subject"] = [RoleCodes.AcademicManager],
        ["GET /api/semesters/{id:long}/school-rules"] = [RoleCodes.AcademicManager],
        ["PUT /api/semesters/{id:long}/school-rules/{code}"] = [RoleCodes.AcademicManager],
        ["POST /api/imports/preview"] = [RoleCodes.AcademicManager],
        ["GET /api/imports/template"] = [RoleCodes.AcademicManager],
        ["GET /api/audit-logs"] = [RoleCodes.AcademicManager],
        ["GET /api/school-years"] = [RoleCodes.AcademicManager],
        ["GET /api/school-years/{id:long}"] = [RoleCodes.AcademicManager],
        ["GET /api/semesters/{id:long}"] = [RoleCodes.AcademicManager],
        ["POST /api/school-years"] = [RoleCodes.AcademicManager],
        ["POST /api/school-years/{id:long}/semesters"] = [RoleCodes.AcademicManager],
        ["PUT /api/school-years/{id:long}"] = [RoleCodes.AcademicManager],
        ["PUT /api/semesters/{id:long}"] = [RoleCodes.AcademicManager],
        ["PUT /api/semesters/{id:long}/time-slots"] = [RoleCodes.AcademicManager],
        ["GET /api/room-types"] = [RoleCodes.AcademicManager],
        ["GET /api/rooms"] = [RoleCodes.AcademicManager],
        ["GET /api/school-years/{id:long}/classes"] = [RoleCodes.AcademicManager],
        ["GET /api/semesters/{id:long}/classes"] = [RoleCodes.AcademicManager],
        ["GET /api/semesters/{id:long}/teaching-assignments"] = [RoleCodes.AcademicManager],
        ["GET /api/subjects"] = [RoleCodes.AcademicManager],
        ["GET /api/teachers"] = [RoleCodes.AcademicManager],
        ["GET /api/teachers/{id:long}"] = [RoleCodes.AcademicManager],
        ["POST /api/room-types"] = [RoleCodes.AcademicManager],
        ["POST /api/rooms"] = [RoleCodes.AcademicManager],
        ["POST /api/school-years/{id:long}/classes"] = [RoleCodes.AcademicManager],
        ["POST /api/semesters/{id:long}/teaching-assignments"] = [RoleCodes.AcademicManager],
        ["POST /api/subjects"] = [RoleCodes.AcademicManager],
        ["POST /api/teachers"] = [RoleCodes.AcademicManager],
        ["PUT /api/classes/{id:long}"] = [RoleCodes.AcademicManager],
        ["PUT /api/room-types/{id:long}"] = [RoleCodes.AcademicManager],
        ["PUT /api/rooms/{id:long}"] = [RoleCodes.AcademicManager],
        ["PUT /api/semesters/{id:long}/classes/{classId:long}"] = [RoleCodes.AcademicManager],
        ["PUT /api/subjects/{id:long}"] = [RoleCodes.AcademicManager],
        ["PUT /api/teaching-assignments/{id:long}"] = [RoleCodes.AcademicManager],
        ["PUT /api/teachers/{id:long}"] = [RoleCodes.AcademicManager],
        ["GET /api/users"] = [RoleCodes.SystemAdmin],
        ["GET /api/users/{id:long}"] = [RoleCodes.SystemAdmin],
        ["POST /api/users"] = [RoleCodes.SystemAdmin],
        ["POST /api/users/{id:long}/activate"] = [RoleCodes.SystemAdmin],
        ["POST /api/users/{id:long}/deactivate"] = [RoleCodes.SystemAdmin],
        ["POST /api/users/{id:long}/reset-password"] = [RoleCodes.SystemAdmin],
        ["PUT /api/users/{id:long}"] = [RoleCodes.SystemAdmin],
    };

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

    [Fact]
    public void The_matrix_covers_every_protected_endpoint()
    {
        var actual = _factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.Metadata.GetMetadata<RequiredPermission>() is not null)
            .SelectMany(endpoint => endpoint.Metadata.GetRequiredMetadata<HttpMethodMetadata>().HttpMethods
                .Select(method => $"{method} /{endpoint.RoutePattern.RawText!.Trim('/')}"));

        Assert.Equal(AllowedRoles.Keys.Order(), actual.Order());
    }

    [Theory]
    [InlineData(RoleCodes.Teacher)]
    [InlineData(RoleCodes.AcademicManager)]
    [InlineData(RoleCodes.Principal)]
    [InlineData(RoleCodes.SystemAdmin)]
    public async Task Each_role_can_call_exactly_its_endpoints(string role)
    {
        using var client = await _factory.SignInAsync("lan", role);

        var refused = await RefusedAsync(client, HttpStatusCode.Forbidden);

        Assert.Equal(AllowedRoles.Where(row => !row.Value.Contains(role)).Select(row => row.Key), refused);
    }

    [Fact]
    public async Task An_account_without_a_role_can_call_nothing()
    {
        using var client = await _factory.SignInAsync("lan");

        Assert.Equal(AllowedRoles.Keys, await RefusedAsync(client, HttpStatusCode.Forbidden));
    }

    [Fact]
    public async Task Several_roles_add_up()
    {
        using var client = await _factory.SignInAsync("lan", RoleCodes.AcademicManager, RoleCodes.SystemAdmin);

        await client.GetAsync("/api/users").AssertStatusAsync(HttpStatusCode.OK);
        await client.GetAsync("/api/audit-logs").AssertStatusAsync(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Without_a_session_nothing_can_be_called()
    {
        using var client = _factory.CreateClient();

        Assert.Equal(AllowedRoles.Keys, await RefusedAsync(client, HttpStatusCode.Unauthorized));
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

    /// <summary>
    /// Calls every endpoint of the matrix with an unknown account and an empty body.
    /// Allowed calls therefore change nothing: they answer OK, "not found" or "wrong input".
    /// </summary>
    private static async Task<List<string>> RefusedAsync(HttpClient client, HttpStatusCode refusal)
    {
        var refused = new List<string>();
        foreach (var endpoint in AllowedRoles.Keys)
        {
            var parts = endpoint.Split(' ');
            var address = parts[1]
                .Replace("{id:long}", "999", StringComparison.Ordinal)
                .Replace("{classId:long}", "999", StringComparison.Ordinal)
                .Replace("{code}", "S01", StringComparison.Ordinal);
            using var request = new HttpRequestMessage(new HttpMethod(parts[0]), address);
            if (request.Method != HttpMethod.Get)
            {
                request.Content = JsonContent.Create(new { });
            }

            using var response = await client.SendAsync(request);
            if (response.StatusCode == refusal)
            {
                refused.Add(endpoint);
                continue;
            }

            Assert.Contains(
                response.StatusCode,
                new[] { HttpStatusCode.OK, HttpStatusCode.NotFound, HttpStatusCode.BadRequest });
        }

        return refused;
    }

    public void Dispose()
    {
        _factory.Dispose();
        _factory.DeleteDataDirectory();
    }
}
