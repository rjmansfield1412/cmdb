using Cmdb.Domain.Audit;
using Cmdb.Domain.Identity;

namespace Cmdb.Application.Identity;

/// <param name="IsVerified">True for someone the identity provider confirmed, which tells two people with the same name apart.</param>
public sealed record UserDto(Guid Id, string Username, string DisplayName, bool IsVerified)
{
    internal static UserDto From(User user) => new(user.Id.Value, user.Username.Value, user.DisplayName, user.IsVerified);
}

/// <summary>The signed-in person, and what this sign-in lets them do.</summary>
public sealed record SessionDto(Guid Id, string Username, string DisplayName, Role Role, bool IsVerified);

/// <summary>What a person types to sign in. There is deliberately no password: it never leaves the browser.</summary>
public sealed record SignInInput(string? Username);

/// <summary>What the identity provider says about a person, once its answer has passed every check.</summary>
public sealed record ProviderSignIn(string? Issuer, string? Subject, string? Username, string? DisplayName, IReadOnlyCollection<string> Groups);

/// <summary>Signing in and out. The sign-in mode decides who is believed, and with what role.</summary>
public sealed class SessionService(
    IUserRepository users, IAuditLogRepository auditLog, TimeProvider clock, IUnitOfWork unitOfWork, ICurrentUser currentUser, SignInSettings settings)
{
    public SignInMode Mode => settings.Mode;

    /// <summary>
    /// Signs in with only a username: finds the user by name (ignoring case) or creates them, and records the
    /// sign-in. Not available in single sign-on mode.
    /// </summary>
    public async Task<SessionDto> SignInAsync(SignInInput input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var role = settings.Mode switch
        {
            SignInMode.UsernameOnly => Role.Administrator,
            SignInMode.ReadOnlyFallback => Role.Reader,
            _ => throw new NotFoundException("Signing in with only a username is switched off. Sign in with your company account."),
        };
        var username = Username.Create(input.Username);

        var user = await users.GetByUsernameAsync(username, cancellationToken).ConfigureAwait(false);
        if (user is null)
        {
            user = User.Create(username);
            users.Add(user);
        }

        return await FinishSignInAsync(user, role, isVerified: false, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Signs in someone the identity provider confirmed, recognised only by the provider's permanent ID. Takes over
    /// the names the provider has now. Only available in single sign-on mode.
    /// </summary>
    public async Task<SessionDto> SignInWithProviderAsync(ProviderSignIn person, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(person);
        if (settings.Mode != SignInMode.SingleSignOn)
        {
            throw new NotFoundException("Single sign-on is switched off.");
        }

        var identity = ExternalIdentity.Create(person.Issuer, person.Subject);
        var user = await users.GetByExternalIdentityAsync(identity, cancellationToken).ConfigureAwait(false);
        if (user is null)
        {
            user = User.CreateFromProvider(identity, person.Username, person.DisplayName);
            users.Add(user);
        }
        else
        {
            user.UpdateFromProvider(person.Username, person.DisplayName);
        }

        return await FinishSignInAsync(user, settings.Groups.RoleFor(person.Groups), isVerified: true, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Records that the signed-in user is leaving.</summary>
    public async Task SignOutAsync(CancellationToken cancellationToken = default)
    {
        if (await GetCurrentUserAsync(cancellationToken).ConfigureAwait(false) is { } user)
        {
            Record(user, currentUser.IsVerified, AuditAction.SignedOut, "Signed out");
            await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    /// <returns>The signed-in user, or null if nobody is signed in or the user no longer exists.</returns>
    public async Task<SessionDto?> GetCurrentAsync(CancellationToken cancellationToken = default) =>
        await GetCurrentUserAsync(cancellationToken).ConfigureAwait(false) is { } user ? Session(user, currentUser.Role, currentUser.IsVerified) : null;

    /// <summary>False when, for example, the database was reset after the person signed in.</summary>
    public async Task<bool> UserExistsAsync(Guid userId, CancellationToken cancellationToken = default) =>
        await users.GetByIdAsync(new UserId(userId), cancellationToken).ConfigureAwait(false) is not null;

    private async Task<User?> GetCurrentUserAsync(CancellationToken cancellationToken) =>
        currentUser.UserId is { } id ? await users.GetByIdAsync(id, cancellationToken).ConfigureAwait(false) : null;

    private async Task<SessionDto> FinishSignInAsync(User user, Role role, bool isVerified, CancellationToken cancellationToken)
    {
        Record(user, isVerified, AuditAction.SignedIn, "Signed in");
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Session(user, role, isVerified);
    }

    private static SessionDto Session(User user, Role role, bool isVerified) =>
        new(user.Id.Value, user.Username.Value, user.DisplayName, role, isVerified);

    private void Record(User user, bool isVerified, AuditAction action, string summary) =>
        auditLog.Add(AuditEntry.Record(clock.GetUtcNow(), user.Id, isVerified, action, AuditItemType.User, user.Id.Value, user.Username.Value, null, summary));
}
