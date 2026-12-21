using System.Security.Claims;
using Cmdb.Application.Identity;
using Cmdb.Domain.Identity;

namespace Cmdb.Api.Identity;

/// <summary>Reads who is acting from the sign-in cookie's user id claim.</summary>
internal sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public const string UserIdClaim = ClaimTypes.NameIdentifier;

    public UserId? UserId =>
        Guid.TryParse(accessor.HttpContext?.User.FindFirstValue(UserIdClaim), out var id) ? new UserId(id) : null;
}
