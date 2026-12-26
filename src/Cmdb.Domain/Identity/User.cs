using Cmdb.Domain.Common;

namespace Cmdb.Domain.Identity;

/// <summary>Identity of a <see cref="User"/>.</summary>
public readonly record struct UserId(Guid Value)
{
    public static UserId New() => new(Guid.CreateVersion7());

    public override string ToString() => Value.ToString();
}

/// <summary>
/// A person who signs in to the CMDB. Aggregate root of the Identity context. Created on first sign-in, either
/// with only a username or by the identity provider. The two kinds are never joined, even if the names match,
/// because anyone could have typed the username. Other contexts refer to a user only by <see cref="UserId"/>.
/// </summary>
public sealed class User : AggregateRoot<UserId>
{
    public const int DisplayNameMaxLength = 200;

    private User(UserId id, ExternalIdentity? externalIdentity, Username username, string displayName)
        : base(id)
    {
        ExternalIdentity = externalIdentity;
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

    /// <summary>Who the identity provider says this is, or null for someone who signed in with only a username.</summary>
    public ExternalIdentity? ExternalIdentity { get; private set; }

    /// <summary>True when the identity provider confirmed who this is.</summary>
    public bool IsVerified => ExternalIdentity is not null;

    /// <summary>Unique among username-only users. The provider's usernames can be reused, so theirs may repeat.</summary>
    public Username Username { get; private set; }

    /// <summary>The name shown in the UI and the audit log. The username unless the provider supplies a real one.</summary>
    public string DisplayName { get; private set; }

    /// <summary>A user who signed in with only a username.</summary>
    public static User Create(Username username)
    {
        ArgumentNullException.ThrowIfNull(username);
        return new User(UserId.New(), null, username, Guard.Required(username.Value, DisplayNameMaxLength, "Display name"));
    }

    /// <summary>A user the identity provider confirmed. Names over our limits are shortened, never refused.</summary>
    public static User CreateFromProvider(ExternalIdentity identity, string? username, string? displayName)
    {
        ArgumentNullException.ThrowIfNull(identity);
        var names = Names(identity, username, displayName);
        return new User(UserId.New(), identity, names.Username, names.DisplayName);
    }

    /// <summary>Takes over the names the provider has now. Who the user is doesn't change.</summary>
    public void UpdateFromProvider(string? username, string? displayName)
    {
        if (ExternalIdentity is null)
        {
            throw new InvalidOperationException("A username-only user has no identity provider to take names from.");
        }

        (Username, DisplayName) = Names(ExternalIdentity, username, displayName);
    }

    /// <summary>A provider may leave out either name, so each falls back to the other, and then to the permanent ID.</summary>
    private static (Username Username, string DisplayName) Names(ExternalIdentity identity, string? username, string? displayName)
    {
        var name = Guard.Shortened(username, Username.MaxLength)
            ?? Guard.Shortened(displayName, Username.MaxLength)
            ?? Guard.Shortened(identity.Subject, Username.MaxLength);
        return (Username.Create(name), Guard.Shortened(displayName, DisplayNameMaxLength) ?? name!);
    }
}
