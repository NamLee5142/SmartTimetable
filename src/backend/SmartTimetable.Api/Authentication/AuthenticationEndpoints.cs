using Microsoft.AspNetCore.Authentication;
using SmartTimetable.Api.Errors;
using SmartTimetable.Domain.Identity;
using SmartTimetable.Infrastructure.Authentication;

namespace SmartTimetable.Api.Authentication;

public sealed record LoginRequest(string? Username, string? Password);

public sealed record ChangePasswordRequest(string? CurrentPassword, string? NewPassword);

public sealed record CurrentUser(
    long Id,
    string Username,
    string DisplayName,
    bool MustChangePassword,
    IReadOnlyList<string> Roles,
    IReadOnlyList<string> Permissions);

public static class AuthenticationEndpoints
{
    public static void MapAuthentication(this IEndpointRouteBuilder api)
    {
        var auth = api.MapGroup("/auth").WithMetadata(new AllowBeforePasswordChange());
        auth.MapPost("/login", LoginAsync).AllowAnonymous();
        auth.MapPost("/logout", LogoutAsync);
        auth.MapPost("/change-password", ChangePasswordAsync);
        auth.MapGet("/me", (HttpContext http) => Describe(http.SessionUser()));
    }

    private static async Task<IResult> LoginAsync(
        LoginRequest request, HttpContext http, AccountService accounts, CancellationToken cancellationToken)
    {
        // The answer is the same for a wrong name, a wrong password and a locked or inactive account
        if (string.IsNullOrWhiteSpace(request.Username)
            || string.IsNullOrEmpty(request.Password)
            || request.Password.Length > AccountRules.MaxPasswordLength
            || await accounts.LoginAsync(request.Username, request.Password, cancellationToken) is not { } user)
        {
            return ApiErrors.Problem(StatusCodes.Status401Unauthorized, "login_failed");
        }

        await http.SignInAsync(user);
        return Results.NoContent();
    }

    private static async Task<IResult> LogoutAsync(
        HttpContext http, AccountService accounts, CancellationToken cancellationToken)
    {
        await accounts.RecordLogoutAsync(http.SessionUser().Id, cancellationToken);
        await http.SignOutAsync();
        return Results.NoContent();
    }

    private static async Task<IResult> ChangePasswordAsync(
        ChangePasswordRequest request,
        HttpContext http,
        AccountService accounts,
        CancellationToken cancellationToken)
    {
        var current = request.CurrentPassword ?? "";
        var user = http.SessionUser();
        if (ApiErrors.Validate((
            "newPassword",
            request.NewPassword == current
                ? "same_as_current"
                : AccountRules.CheckNewPassword(request.NewPassword, user.Username))) is { } invalid)
        {
            return invalid;
        }

        if (current.Length > AccountRules.MaxPasswordLength
            || await accounts.ChangePasswordAsync(
                user.Id, current, request.NewPassword!, cancellationToken) is not { } changed)
        {
            return ApiErrors.Problem(StatusCodes.Status400BadRequest, "current_password_wrong");
        }

        // The change ended all sessions, so this one starts again
        await http.SignInAsync(changed);
        return Results.NoContent();
    }

    private static CurrentUser Describe(User user) => new(
        user.Id,
        user.Username,
        user.DisplayName,
        user.MustChangePassword,
        [.. user.Roles.Select(role => role.Code).Order()],
        [.. user.Roles.SelectMany(role => role.Permissions).Select(item => item.Code).Distinct().Order()]);
}
