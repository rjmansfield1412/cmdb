using System.Security.Claims;
using Cmdb.Application.Identity;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Cmdb.Api.Identity;

/// <summary>
/// The sign-in cookie that tells the API who is acting. Until SSO exists it is issued on a username alone; later,
/// OpenID Connect issues the same cookie. Every endpoint needs it unless marked [AllowAnonymous].
/// </summary>
internal static class SessionCookie
{
    public const string Name = "cmdb.session";

    public static IServiceCollection AddCmdbSessions(this IServiceCollection services, IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(environment);
        services.AddHttpContextAccessor();
        services
            .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
            .AddCookie(options =>
            {
                options.Cookie.Name = Name;
                options.Cookie.HttpOnly = true;
                options.Cookie.SameSite = SameSiteMode.Strict;
                // Outside Development the cookie is only ever sent over HTTPS, even behind a proxy that ends TLS.
                options.Cookie.SecurePolicy = environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
                options.SlidingExpiration = true;
                options.ExpireTimeSpan = TimeSpan.FromHours(12);

                // An API answers 401 and 403 rather than redirecting to a login page.
                options.Events.OnRedirectToLogin = context => WriteProblemAsync(context.HttpContext, StatusCodes.Status401Unauthorized, "Sign in first.");
                options.Events.OnRedirectToAccessDenied = context => WriteProblemAsync(context.HttpContext, StatusCodes.Status403Forbidden, "You are not allowed to do this.");

                // A cookie for a user who no longer exists (for example after the database was reset) counts as signed out.
                options.Events.OnValidatePrincipal = RejectUnknownUserAsync;
            });

        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
        return services;
    }

    private static async Task RejectUnknownUserAsync(CookieValidatePrincipalContext context)
    {
        var sessions = context.HttpContext.RequestServices.GetRequiredService<SessionService>();
        var known = Guid.TryParse(context.Principal?.FindFirstValue(HttpCurrentUser.UserIdClaim), out var id)
            && await sessions.GetAsync(id, context.HttpContext.RequestAborted).ConfigureAwait(false) is not null;
        if (!known)
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme).ConfigureAwait(false);
        }
    }

    private static async Task WriteProblemAsync(HttpContext context, int status, string detail)
    {
        context.Response.StatusCode = status;
        var problems = context.RequestServices.GetRequiredService<IProblemDetailsService>();
        await problems.WriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = new ProblemDetails { Status = status, Title = status == 401 ? "Not signed in" : "Forbidden", Detail = detail },
        }).ConfigureAwait(false);
    }
}
