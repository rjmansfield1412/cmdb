using System.Security.Claims;
using System.Text.Json.Serialization;
using Cmdb.Api.Identity;
using Cmdb.Application.Identity;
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

/// <summary>Signing in and out. Sign-in trusts the username until SSO exists.</summary>
[ApiController]
[Route("api/session")]
public sealed class SessionController(SessionService sessions) : ControllerBase
{
    [HttpPost]
    [AllowAnonymous]
    public async Task<UserDto> SignIn(SignInRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var user = await sessions.SignInAsync(new SignInInput(request.Username), cancellationToken).ConfigureAwait(false);

        var identity = new ClaimsIdentity(
            [new Claim(HttpCurrentUser.UserIdClaim, user.Id.ToString()), new Claim(ClaimTypes.Name, user.Username)],
            CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity)).ConfigureAwait(false);
        return user;
    }

    [HttpGet]
    public async Task<ActionResult<UserDto>> Get(CancellationToken cancellationToken)
    {
        var user = await sessions.GetAsync(CurrentUserId(), cancellationToken).ConfigureAwait(false);
        if (user is null)
        {
            // Backstop only: the cookie's OnValidatePrincipal already signs out a user who no longer exists,
            // but a user deleted between that check and this read still gets a clean 401.
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme).ConfigureAwait(false);
            return Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Not signed in", detail: "Sign in again.");
        }

        return user;
    }

    [HttpDelete]
    public async Task<NoContentResult> SignOut(CancellationToken cancellationToken)
    {
        await sessions.SignOutAsync(CurrentUserId(), cancellationToken).ConfigureAwait(false);
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme).ConfigureAwait(false);
        return NoContent();
    }

    private Guid CurrentUserId() => Guid.TryParse(User.FindFirstValue(HttpCurrentUser.UserIdClaim), out var id) ? id : Guid.Empty;
}
