using Cmdb.Domain.Identity;

namespace Cmdb.Application.Identity;

/// <summary>How people sign in. Set at startup; changing it signs everyone out.</summary>
public enum SignInMode
{
    /// <summary>The identity provider confirms who people are, and its groups decide their role.</summary>
    SingleSignOn = 1,

    /// <summary>For when single sign-on is down: a username is enough, and everyone is a Reader.</summary>
    ReadOnlyFallback = 2,

    /// <summary>Without single sign-on: a username is enough, and everyone is an Administrator.</summary>
    UsernameOnly = 3,
}

/// <summary>The sign-in mode, and which of the provider's groups give which role.</summary>
public sealed record SignInSettings(SignInMode Mode, RoleGroups Groups);
