using Cmdb.Domain.Identity;

namespace Cmdb.Application.Identity;

/// <summary>Who is acting in the current request. Implemented by the host (from the sign-in cookie).</summary>
public interface ICurrentUser
{
    /// <summary>The signed-in user, or null when nobody is signed in.</summary>
    UserId? UserId { get; }

    /// <summary>What they may do, decided when they signed in. Reader, the lowest, when nobody is signed in.</summary>
    Role Role { get; }

    /// <summary>True when the identity provider confirmed who they are.</summary>
    bool IsVerified { get; }
}
