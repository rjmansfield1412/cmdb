using System.Security.Claims;
using Cmdb.Application.Identity;
using Cmdb.Domain.Common;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace Cmdb.Api.Identity;

/// <summary>
/// Signing in through the company's identity provider: OpenID Connect's authorization code flow with PKCE. It ends
/// with the same session cookie as every other sign-in, and the provider's tokens aren't kept.
/// </summary>
internal static partial class SingleSignOn
{
    /// <summary>The address the identity team registers with the provider.</summary>
    public const string CallbackPath = "/api/session/sso/callback";

    /// <summary>The claim Entra ID puts groups in.</summary>
    private const string GroupsClaim = "groups";

    /// <summary>Claims that may hold a person's username, best first. Which ones exist depends on the provider.</summary>
    private static readonly string[] UsernameClaims = ["preferred_username", "upn", "email"];

    public static void Configure(OpenIdConnectOptions options, SingleSignOnOptions settings, bool isDevelopment)
    {
        options.Authority = settings.Authority.AbsoluteUri;
        options.ClientId = settings.ClientId;
        options.ClientSecret = settings.ClientSecret;
        options.RequireHttpsMetadata = !isDevelopment;
        options.BackchannelTimeout = TimeSpan.FromSeconds(10);
        options.SignInScheme = CookieAuthenticationDefaults.AuthenticationScheme;

        // The answer comes back in the address rather than in a form another site posts, so the two short-lived
        // cookies that tie it to this browser can be Lax instead of None.
        options.ResponseType = OpenIdConnectResponseType.Code;
        options.ResponseMode = OpenIdConnectResponseMode.Query;
        options.UsePkce = true;
        options.CallbackPath = CallbackPath;
        foreach (var cookie in new[] { options.CorrelationCookie, options.NonceCookie })
        {
            cookie.HttpOnly = true;
            cookie.SameSite = SameSiteMode.Lax;
            cookie.SecurePolicy = SessionCookie.SecurePolicy(isDevelopment);
        }

        // We don't sign people out of their company account, and these addresses would let any page sign someone out.
        options.RemoteSignOutPath = default;
        options.SignedOutCallbackPath = default;

        options.SaveTokens = false;
        options.DisableTelemetry = true;
        options.MapInboundClaims = false;
        options.ClaimActions.Clear(); // The defaults remove "iss", which is half of who someone is.

        options.Events.OnTicketReceived = context => FinishAsync(context, settings);
        options.Events.OnAccessDenied = context =>
        {
            GoToSignInPage(context.Response, "refused", context.ReturnUrl);
            context.HandleResponse();
            return Task.CompletedTask;
        };
        options.Events.OnRemoteFailure = context =>
        {
            Fail(context.HttpContext, context.Failure, context.Properties?.RedirectUri);
            context.HandleResponse();
            return Task.CompletedTask;
        };
    }

    /// <summary>Sends the browser to the provider, or back to the sign-in page if the provider can't be reached.</summary>
    public static async Task StartAsync(HttpContext context, string? returnTo)
    {
        var address = ReturnAddress.Safe(returnTo);
        try
        {
            var options = context.RequestServices.GetRequiredService<IOptionsMonitor<OpenIdConnectOptions>>().Get(OpenIdConnectDefaults.AuthenticationScheme);
            await context.RequestServices.GetRequiredService<ProviderCheck>().EnsureAvailableAsync(options).WaitAsync(context.RequestAborted).ConfigureAwait(false);
            await context.ChallengeAsync(OpenIdConnectDefaults.AuthenticationScheme, new AuthenticationProperties { RedirectUri = address }).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is InvalidOperationException or HttpRequestException or IOException or OperationCanceledException or OpenIdConnectProtocolException
            && !context.RequestAborted.IsCancellationRequested)
        {
            Fail(context, ex, address);
        }
    }

    /// <summary>
    /// Runs once the provider's answer has passed every check, the nonce included. An earlier event would record
    /// sign-ins that are then refused.
    /// </summary>
    private static async Task FinishAsync(TicketReceivedContext context, SingleSignOnOptions settings)
    {
        var services = context.HttpContext.RequestServices;
        var sessions = services.GetRequiredService<SessionService>();
        var claims = context.Principal!;
        var person = new ProviderSignIn(
            claims.FindFirstValue("iss"),
            claims.FindFirstValue("sub"),
            UsernameClaims.Select(claims.FindFirstValue).FirstOrDefault(v => !string.IsNullOrWhiteSpace(v)),
            claims.FindFirstValue("name"),
            claims.FindAll(settings.RoleClaim).Select(c => c.Value).ToList());
        try
        {
            var session = await sessions.SignInWithProviderAsync(person, context.HttpContext.RequestAborted).ConfigureAwait(false);
            if (settings.RoleClaim == GroupsClaim && LeftOutGroups(claims))
            {
                LogGroupsLeftOut(Logger(context.HttpContext), session.Id, session.Role);
            }

            // Only our own claims go into the cookie.
            context.Principal = SessionClaims.Create(session, sessions.Mode);
            context.Properties = new AuthenticationProperties();
            context.ReturnUri = ReturnAddress.Safe(context.ReturnUri);
        }
        catch (DomainException ex)
        {
            Fail(context.HttpContext, ex, context.ReturnUri);
            context.HandleResponse();
        }
    }

    /// <summary>Entra ID leaves the groups out of its answer for someone in more than 200, and says so with one of these.</summary>
    private static bool LeftOutGroups(ClaimsPrincipal claims) =>
        claims.HasClaim(c => c.Type == "hasgroups")
        || claims.HasClaim(c => c.Type == "_claim_names" && c.Value.Contains($"\"{GroupsClaim}\"", StringComparison.Ordinal));

    private static void Fail(HttpContext context, Exception? failure, string? returnTo)
    {
        var unavailable = false;
        for (var ex = failure; ex is not null; ex = ex.InnerException)
        {
            unavailable |= ex is HttpRequestException or OperationCanceledException;
        }

        LogFailed(Logger(context), OneLine(failure?.Message));
        GoToSignInPage(context.Response, unavailable ? "unavailable" : "failed", returnTo);
    }

    private static void GoToSignInPage(HttpResponse response, string error, string? returnTo)
    {
        var address = ReturnAddress.Safe(returnTo);
        response.Redirect($"/sign-in?error={error}" + (address == ReturnAddress.Home ? "" : $"&returnTo={Uri.EscapeDataString(address)}"));
    }

    /// <summary>The message can hold text from the address, so it can't be allowed to fake log lines or fill the log.</summary>
    private static string OneLine(string? message)
    {
        var text = string.Concat((message ?? "No reason given.").Select(c => char.IsControl(c) ? ' ' : c));
        return text.Length > 500 ? text[..500] : text;
    }

    private static ILogger Logger(HttpContext context) => context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(SingleSignOn).FullName!);

    [LoggerMessage(Level = LogLevel.Warning, Message = "A single sign-on failed: {Reason}")]
    private static partial void LogFailed(ILogger logger, string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "User {UserId} is in too many groups for the identity provider to list, so they were signed in as {Role}. Use app roles instead: see README.md.")]
    private static partial void LogGroupsLeftOut(ILogger logger, Guid userId, Cmdb.Domain.Identity.Role role);
}
