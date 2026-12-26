using Cmdb.Application.Identity;
using Cmdb.Domain.Identity;

namespace Cmdb.Api.Identity;

/// <summary>Reads who is acting, and with what role, from the sign-in cookie.</summary>
internal sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public UserId? UserId => SessionClaims.UserIdOf(accessor.HttpContext?.User) is { } id ? new UserId(id) : null;

    public Role Role => SessionClaims.RoleOf(accessor.HttpContext?.User) ?? Role.Reader;

    public bool IsVerified => SessionClaims.VerifiedOf(accessor.HttpContext?.User) ?? false;
}
