using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http.Features;
using SmartTimetable.Domain.Identity;
using SmartTimetable.Infrastructure.Authentication;

namespace SmartTimetable.Api.Authentication;

/// <summary>Sessions are kept in an encrypted cookie that scripts and other sites cannot use.</summary>
public static class SessionCookie
{
    public const string Name = "SmartTimetable.Session";

    /// <summary>A session ends after this time without any activity.</summary>
    public static readonly TimeSpan IdleTime = TimeSpan.FromHours(8);

    private const string StampClaim = "security_stamp";

    public static IServiceCollection AddSessionCookie(this IServiceCollection services)
    {
        services.AddAuthorization();
        services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options =>
        {
            options.Cookie.Name = Name;
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Strict;
            options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
            options.ExpireTimeSpan = IdleTime;
            options.SlidingExpiration = true;
            options.Events.OnValidatePrincipal = CheckAccountAsync;

            // An API answers with a status code instead of sending the browser to a login page
            options.Events.OnRedirectToLogin = call => SetStatus(call, StatusCodes.Status401Unauthorized);
            options.Events.OnRedirectToAccessDenied = call => SetStatus(call, StatusCodes.Status403Forbidden);
        });
        return services;
    }

    public static Task SignInAsync(this HttpContext http, User user) => http.SignInAsync(
        new ClaimsPrincipal(new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString(CultureInfo.InvariantCulture)),
                new Claim(StampClaim, user.SecurityStamp),
            ],
            CookieAuthenticationDefaults.AuthenticationScheme)));

    /// <summary>The account of the current session, loaded once for each call.</summary>
    public static User SessionUser(this HttpContext http) => http.Features.GetRequiredFeature<User>();

    /// <summary>Ends sessions of deactivated accounts and sessions from before a password change.</summary>
    private static async Task CheckAccountAsync(CookieValidatePrincipalContext call)
    {
        var http = call.HttpContext;
        var id = call.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
        var stamp = call.Principal?.FindFirstValue(StampClaim);
        var user = long.TryParse(id, CultureInfo.InvariantCulture, out var userId) && stamp is not null
            ? await http.RequestServices.GetRequiredService<AccountService>()
                .FindSessionUserAsync(userId, stamp, http.RequestAborted)
            : null;
        if (user is null)
        {
            call.RejectPrincipal();
            await http.SignOutAsync();
            return;
        }

        http.Features.Set(user);
    }

    private static Task SetStatus(RedirectContext<CookieAuthenticationOptions> call, int statusCode)
    {
        call.Response.StatusCode = statusCode;
        return Task.CompletedTask;
    }
}
