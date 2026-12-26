using System.Text.Json.Serialization;
using Cmdb.Api.Identity;
using Cmdb.Application.Identity;
using Cmdb.Domain.Identity;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Cmdb.Api.Controllers;

/// <summary>
/// The sign-in request body. Unknown properties are rejected, so a password sent by mistake is refused
/// (400) instead of reaching the server's logs or storage.
/// </summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SignInRequest(string? Username);

/// <summary>What the web app needs to know before anyone has signed in.</summary>
public sealed record SessionOptionsDto(SignInMode Mode);

/// <summary>Signing in and out, in the way the sign-in mode allows.</summary>
[ApiController]
[Route("api/session")]
public sealed class SessionController(SessionService sessions) : ControllerBase
{
    [HttpGet("options")]
    [AllowAnonymous]
    public SessionOptionsDto Options() => new(sessions.Mode);

    /// <summary>Signs in with only a username. Not found in single sign-on mode.</summary>
    [HttpPost]
    [AllowAnonymous]
    public async Task<SessionDto> SignIn(SignInRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var session = await sessions.SignInAsync(new SignInInput(request.Username), cancellationToken).ConfigureAwait(false);
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, SessionClaims.Create(session, sessions.Mode)).ConfigureAwait(false);
        return session;
    }

    /// <summary>Sends the browser to the identity provider. It comes back to <c>/api/session/sso/callback</c>.</summary>
    /// <param name="returnTo">The page to open afterwards. An address outside the CMDB is ignored.</param>
    [HttpGet("sso")]
    [AllowAnonymous]
    public async Task<IActionResult> SignInWithProvider([FromQuery] string? returnTo)
    {
        if (sessions.Mode != SignInMode.SingleSignOn)
        {
            return Problem(statusCode: StatusCodes.Status404NotFound, title: "Not found", detail: "Single sign-on is switched off.");
        }

        await SingleSignOn.StartAsync(HttpContext, returnTo).ConfigureAwait(false);
        return new EmptyResult();
    }

    [HttpGet]
    public async Task<ActionResult<SessionDto>> Get(CancellationToken cancellationToken)
    {
        var session = await sessions.GetCurrentAsync(cancellationToken).ConfigureAwait(false);
        if (session is null)
        {
            // Backstop only: the cookie's OnValidatePrincipal already signs out a user who no longer exists,
            // but a user deleted between that check and this read still gets a clean 401.
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme).ConfigureAwait(false);
            return Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Not signed in", detail: "Sign in again.");
        }

        return session;
    }

    /// <summary>Signs out of the CMDB only, not out of the person's company account.</summary>
    [HttpDelete]
    [RequireRole(Role.Reader)]
    public async Task<NoContentResult> SignOut(CancellationToken cancellationToken)
    {
        await sessions.SignOutAsync(cancellationToken).ConfigureAwait(false);
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme).ConfigureAwait(false);
        return NoContent();
    }
}
