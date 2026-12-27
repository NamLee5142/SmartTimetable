using System.Net;
using SmartTimetable.Api.Errors;
using SmartTimetable.Domain.Identity;
using SmartTimetable.Infrastructure.Authentication;

namespace SmartTimetable.Api.Authentication;

public sealed record SetupStatus(bool Required);

public sealed record SetupRequest(string? Username, string? DisplayName, string? Password);

/// <summary>Creates the first administrator. There is no default account or password.</summary>
public static class SetupEndpoints
{
    public static void MapSetup(this IEndpointRouteBuilder api)
    {
        var setup = api.MapGroup("/setup").AllowAnonymous().WithMetadata(new AllowBeforePasswordChange());
        setup.MapGet("", async (AccountService accounts, CancellationToken cancellationToken) =>
            new SetupStatus(await accounts.IsSetupRequiredAsync(cancellationToken)));
        setup.MapPost("", SetUpAsync);
    }

    private static async Task<IResult> SetUpAsync(
        SetupRequest request, HttpContext http, AccountService accounts, CancellationToken cancellationToken)
    {
        // Otherwise anybody in the school network could take over a new installation
        if (http.Connection.RemoteIpAddress is not { } address || !IPAddress.IsLoopback(address))
        {
            return ApiErrors.Problem(StatusCodes.Status403Forbidden, "setup_only_on_this_computer");
        }

        if (ApiErrors.Validate(
            ("username", AccountRules.CheckUsername(request.Username)),
            ("displayName", AccountRules.CheckDisplayName(request.DisplayName)),
            ("password", AccountRules.CheckNewPassword(request.Password, request.Username))) is { } invalid)
        {
            return invalid;
        }

        return await accounts.SetUpAsync(
            request.Username!, request.DisplayName!, request.Password!, cancellationToken)
            ? Results.NoContent()
            : ApiErrors.Problem(StatusCodes.Status409Conflict, "setup_already_completed");
    }
}
