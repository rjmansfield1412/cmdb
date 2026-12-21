using Cmdb.Domain.Common;

namespace Cmdb.Domain.Identity;

/// <summary>Identity of a <see cref="User"/>.</summary>
public readonly record struct UserId(Guid Value)
{
    public static UserId New() => new(Guid.CreateVersion7());

    public override string ToString() => Value.ToString();
}

/// <summary>
/// A person who signs in to the CMDB. Aggregate root of the Identity context. Created on first sign-in;
/// linked to an SSO account later. Other contexts refer to it only by <see cref="UserId"/>.
/// </summary>
public sealed class User : AggregateRoot<UserId>
{
    public const int DisplayNameMaxLength = 200;

    private User(UserId id, Username username, string displayName)
        : base(id)
    {
        Username = username;
        DisplayName = displayName;
    }

    // For the persistence layer.
    private User()
        : base(default)
    {
        Username = null!;
        DisplayName = string.Empty;
    }

    public Username Username { get; private set; }

    /// <summary>The name shown in the UI and the audit log. The username until SSO supplies a real one.</summary>
    public string DisplayName { get; private set; }

    public static User Create(Username username)
    {
        ArgumentNullException.ThrowIfNull(username);
        return new User(UserId.New(), username, Guard.Required(username.Value, DisplayNameMaxLength, "Display name"));
    }
}
