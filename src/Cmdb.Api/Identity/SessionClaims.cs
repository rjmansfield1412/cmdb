using System.Security.Claims;
using Cmdb.Application.Identity;
using Cmdb.Domain.Identity;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace Cmdb.Api.Identity;

/// <summary>What the sign-in cookie holds: who, in which sign-in mode, with what role, and whether they were verified.</summary>
internal static class SessionClaims
{
    public const string UserId = ClaimTypes.NameIdentifier;
    public const string Mode = "cmdb.mode";
    public const string Role = "cmdb.role";
    public const string Verified = "cmdb.verified";

    public static ClaimsPrincipal Create(SessionDto session, SignInMode mode) =>
        new(new ClaimsIdentity(
            [
                new Claim(UserId, session.Id.ToString()),
                new Claim(ClaimTypes.Name, session.Username),
                new Claim(Mode, mode.ToString()),
                new Claim(Role, session.Role.ToString()),
                new Claim(Verified, session.IsVerified.ToString()),
            ],
            CookieAuthenticationDefaults.AuthenticationScheme));

    public static Guid? UserIdOf(ClaimsPrincipal? user) => Guid.TryParse(user?.FindFirstValue(UserId), out var id) ? id : null;

    public static Role? RoleOf(ClaimsPrincipal? user) => Named<Role>(user, Role);

    public static SignInMode? ModeOf(ClaimsPrincipal? user) => Named<SignInMode>(user, Mode);

    public static bool? VerifiedOf(ClaimsPrincipal? user) => bool.TryParse(user?.FindFirstValue(Verified), out var verified) ? verified : null;

    private static TEnum? Named<TEnum>(ClaimsPrincipal? user, string claim)
        where TEnum : struct, Enum =>
        Enum.TryParse<TEnum>(user?.FindFirstValue(claim), out var value) && Enum.IsDefined(value) ? value : null;
}
