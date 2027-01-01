using SmartTimetable.Api.Authentication;
using SmartTimetable.Api.Authorization;
using SmartTimetable.Api.Errors;
using SmartTimetable.Api.Paging;
using SmartTimetable.Domain.Identity;
using SmartTimetable.Infrastructure.Authentication;

namespace SmartTimetable.Api.Users;

/// <param name="Version">Send it back with a change, so that nobody overwrites a newer change.</param>
public sealed record UserDetails(
    long Id,
    string Username,
    string DisplayName,
    bool IsActive,
    bool MustChangePassword,
    DateTime? LockoutUntil,
    IReadOnlyList<string> Roles,
    int Version);

public sealed record CreateUserRequest(
    string? Username, string? DisplayName, string? Password, IReadOnlyList<string>? Roles);

public sealed record VersionRequest(int Version);

public sealed record ChangeUserRequest(string? DisplayName, IReadOnlyList<string>? Roles, int Version);

public sealed record ResetPasswordRequest(string? Password, int Version);

public static class UserEndpoints
{
    public static void MapUsers(this IEndpointRouteBuilder api)
    {
        var users = api.MapGroup("/users");
        users.MapGet("", ListAsync).RequirePermission(PermissionCodes.UsersRead);
        users.MapGet("/{id:long}", FindAsync).RequirePermission(PermissionCodes.UsersRead);
        users.MapPost("", CreateAsync).RequirePermission(PermissionCodes.UsersManage);
        users.MapPut("/{id:long}", ChangeAsync).RequirePermission(PermissionCodes.UsersManage);
        users.MapPost("/{id:long}/activate", ActivateAsync).RequirePermission(PermissionCodes.UsersManage);
        users.MapPost("/{id:long}/deactivate", DeactivateAsync).RequirePermission(PermissionCodes.UsersManage);
        users.MapPost("/{id:long}/reset-password", ResetPasswordAsync)
            .RequirePermission(PermissionCodes.UsersManage);
    }

    private static async Task<Page<UserDetails>> ListAsync(
        string? search, [AsParameters] PageRequest page, UserService users, CancellationToken cancellationToken)
    {
        var (items, total) = await users.ListAsync(search, page.Skip, page.Take, cancellationToken);
        return new Page<UserDetails>([.. items.Select(Describe)], total);
    }

    private static async Task<IResult> FindAsync(
        long id, UserService users, CancellationToken cancellationToken) =>
        await users.FindAsync(id, cancellationToken) is { } user
            ? Results.Ok(Describe(user))
            : ApiErrors.Problem(StatusCodes.Status404NotFound, "user_not_found");

    private static async Task<IResult> CreateAsync(
        CreateUserRequest request, HttpContext http, UserService users, CancellationToken cancellationToken)
    {
        if (ApiErrors.Validate(
            ("username", AccountRules.CheckUsername(request.Username)),
            ("displayName", AccountRules.CheckDisplayName(request.DisplayName)),
            ("password", AccountRules.CheckNewPassword(request.Password, request.Username)),
            ("roles", AccountRules.CheckRoles(request.Roles))) is { } invalid)
        {
            return invalid;
        }

        var user = await users.CreateAsync(
            http.SessionUser().Id,
            request.Username!,
            request.DisplayName!,
            request.Password!,
            request.Roles!,
            cancellationToken);
        return user is null
            ? ApiErrors.Problem(StatusCodes.Status409Conflict, "username_taken")
            : Results.Created($"/api/users/{user.Id}", Describe(user));
    }

    private static async Task<IResult> ActivateAsync(
        long id, VersionRequest request, HttpContext http, UserService users, CancellationToken cancellationToken) =>
        Answer(await users.SetActiveAsync(http.SessionUser().Id, id, request.Version, true, cancellationToken));

    private static async Task<IResult> DeactivateAsync(
        long id, VersionRequest request, HttpContext http, UserService users, CancellationToken cancellationToken) =>
        Answer(await users.SetActiveAsync(http.SessionUser().Id, id, request.Version, false, cancellationToken));

    private static async Task<IResult> ChangeAsync(
        long id,
        ChangeUserRequest request,
        HttpContext http,
        UserService users,
        CancellationToken cancellationToken) =>
        ApiErrors.Validate(
            ("displayName", AccountRules.CheckDisplayName(request.DisplayName)),
            ("roles", AccountRules.CheckRoles(request.Roles)))
            ?? Answer(await users.ChangeDetailsAsync(
                http.SessionUser().Id,
                id,
                request.Version,
                request.DisplayName!,
                request.Roles!,
                cancellationToken));

    private static async Task<IResult> ResetPasswordAsync(
        long id,
        ResetPasswordRequest request,
        HttpContext http,
        UserService users,
        CancellationToken cancellationToken)
    {
        var user = await users.FindAsync(id, cancellationToken);
        return ApiErrors.Validate(("password", AccountRules.CheckNewPassword(request.Password, user?.Username)))
            ?? Answer(await users.ResetPasswordAsync(
                http.SessionUser().Id, id, request.Version, request.Password!, cancellationToken));
    }

    private static IResult Answer(UserChangeResult result) => result switch
    {
        UserChangeResult.Done => Results.NoContent(),
        UserChangeResult.NotFound => ApiErrors.Problem(StatusCodes.Status404NotFound, "user_not_found"),
        UserChangeResult.Conflict => ApiErrors.Problem(StatusCodes.Status409Conflict, "changed_by_someone_else"),
        UserChangeResult.OwnAccount => ApiErrors.Problem(StatusCodes.Status403Forbidden, "own_account"),
        UserChangeResult.LastAdministrator =>
            ApiErrors.Problem(StatusCodes.Status409Conflict, "last_administrator"),
        _ => throw new ArgumentOutOfRangeException(nameof(result)),
    };

    private static UserDetails Describe(User user) => new(
        user.Id,
        user.Username,
        user.DisplayName,
        user.IsActive,
        user.MustChangePassword,
        user.LockoutUntil,
        [.. user.Roles.Select(role => role.Code).Order()],
        user.RowVersion);
}
