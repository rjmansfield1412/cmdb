using Cmdb.Application.Identity;
using Cmdb.Domain.Identity;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Cmdb.Api.Identity;

/// <summary>
/// The sign-in cookie that tells the API who is acting and with what role. Every sign-in mode issues the same cookie.
/// Every endpoint needs it unless marked [AllowAnonymous], and a changing endpoint also needs [RequireRole].
/// </summary>
internal static class SessionCookie
{
    public const string Name = "cmdb.session";

    /// <summary>Outside Development a cookie is only ever sent over HTTPS, even behind a proxy that ends TLS.</summary>
    public static CookieSecurePolicy SecurePolicy(bool isDevelopment) => isDevelopment ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;

    public static IServiceCollection AddCmdbSessions(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(environment);
        var isDevelopment = environment.IsDevelopment();
        var signIn = SignInOptions.Read(configuration, isDevelopment);
        services.AddSingleton(new SignInSettings(signIn.Mode, signIn.SingleSignOn?.Groups ?? RoleGroups.None));
        services.AddHttpContextAccessor();

        var authentication = services
            .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
            .AddCookie(options =>
            {
                options.Cookie.Name = Name;
                options.Cookie.HttpOnly = true;
                options.Cookie.SameSite = SameSiteMode.Strict;
                options.Cookie.SecurePolicy = SecurePolicy(isDevelopment);

                // Counted from signing in: using the CMDB doesn't extend it, so a leaver or a lost role can't last.
                options.SlidingExpiration = false;
                options.ExpireTimeSpan = signIn.Duration;

                // An API answers 401 and 403 rather than redirecting to a login page.
                options.Events.OnRedirectToLogin = context => WriteProblemAsync(context.HttpContext, StatusCodes.Status401Unauthorized, "Sign in first.");
                options.Events.OnRedirectToAccessDenied = context => WriteProblemAsync(context.HttpContext, StatusCodes.Status403Forbidden, WhyNot(context.HttpContext));

                options.Events.OnValidatePrincipal = RejectOutdatedCookieAsync;
            });
        if (signIn.SingleSignOn is { } singleSignOn)
        {
            services.AddSingleton<ProviderCheck>();
            authentication.AddOpenIdConnect(options => SingleSignOn.Configure(options, singleSignOn, isDevelopment));
        }

        var authorization = services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
        foreach (var role in Enum.GetValues<Role>())
        {
            authorization.AddPolicy(RequireRoleAttribute.PolicyFor(role), policy => policy
                .RequireAuthenticatedUser()
                .RequireAssertion(context => SessionClaims.RoleOf(context.User) >= role));
        }

        return services;
    }

    /// <summary>
    /// A cookie counts as signed out when it was issued in another sign-in mode, which could have given more rights or
    /// asked for less proof, or when its user no longer exists (for example after the database was reset).
    /// </summary>
    private static async Task RejectOutdatedCookieAsync(CookieValidatePrincipalContext context)
    {
        var sessions = context.HttpContext.RequestServices.GetRequiredService<SessionService>();
        var valid = SessionClaims.ModeOf(context.Principal) == sessions.Mode
            && SessionClaims.RoleOf(context.Principal) is not null
            && SessionClaims.VerifiedOf(context.Principal) is not null
            && SessionClaims.UserIdOf(context.Principal) is { } id
            && await sessions.UserExistsAsync(id, context.HttpContext.RequestAborted).ConfigureAwait(false);
        if (!valid)
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme).ConfigureAwait(false);
        }
    }

    private static string WhyNot(HttpContext context)
    {
        var required = context.GetEndpoint()?.Metadata.GetOrderedMetadata<RequireRoleAttribute>() ?? [];
        return required.Count == 0
            ? "You are not allowed to do this."
            : $"You need the {required.Max(r => r.Role)} role to do this. You are signed in as {SessionClaims.RoleOf(context.User)}.";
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
