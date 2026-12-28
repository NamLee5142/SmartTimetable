using SmartTimetable.Api.Errors;
using SmartTimetable.Domain.Identity;

namespace SmartTimetable.Api.Authentication;

/// <summary>Marks an endpoint that works before a required password change.</summary>
public sealed class AllowBeforePasswordChange;

/// <summary>Blocks everything else until a person has replaced the password somebody gave them.</summary>
public static class PasswordChangeFilter
{
    public static async ValueTask<object?> InvokeAsync(
        EndpointFilterInvocationContext call, EndpointFilterDelegate next)
    {
        var http = call.HttpContext;
        return http.Features.Get<User>() is { MustChangePassword: true }
            && http.GetEndpoint()?.Metadata.GetMetadata<AllowBeforePasswordChange>() is null
                ? ApiErrors.Problem(StatusCodes.Status403Forbidden, "password_change_required")
                : await next(call);
    }
}
