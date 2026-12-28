using SmartTimetable.Domain.Identity;

namespace SmartTimetable.Api.Authorization;

/// <summary>The permission an endpoint needs.</summary>
public sealed record RequiredPermission(string Code);

public static class PermissionPolicy
{
    /// <summary>Lets only accounts with this permission call the endpoint. Roles are never checked directly.</summary>
    public static TBuilder RequirePermission<TBuilder>(this TBuilder endpoint, string permission)
        where TBuilder : IEndpointConventionBuilder => endpoint
            .WithMetadata(new RequiredPermission(permission))
            .RequireAuthorization(policy => policy
                .RequireAuthenticatedUser()
                .RequireAssertion(call => call.Resource is HttpContext http
                    && http.Features.Get<User>() is { } user
                    && user.Roles.SelectMany(role => role.Permissions).Any(item => item.Code == permission)));
}
