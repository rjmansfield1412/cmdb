using Cmdb.Domain.Identity;

namespace Cmdb.Application.Identity;

/// <summary>Who is acting in the current request. Implemented by the host (from the sign-in cookie).</summary>
public interface ICurrentUser
{
    /// <summary>The signed-in user, or null when nobody is signed in.</summary>
    UserId? UserId { get; }
}
