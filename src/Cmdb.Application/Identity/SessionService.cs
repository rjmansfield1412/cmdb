using Cmdb.Domain.Audit;
using Cmdb.Domain.Identity;

namespace Cmdb.Application.Identity;

public sealed record UserDto(Guid Id, string Username, string DisplayName)
{
    internal static UserDto From(User user) => new(user.Id.Value, user.Username.Value, user.DisplayName);
}

/// <summary>What a person types to sign in. There is deliberately no password: it never leaves the browser.</summary>
public sealed record SignInInput(string? Username);

/// <summary>Signing in and out. Until SSO exists, signing in trusts the username it is given.</summary>
public sealed class SessionService(IUserRepository users, IAuditLogRepository auditLog, TimeProvider clock, IUnitOfWork unitOfWork)
{
    /// <summary>Finds the user by name (ignoring case) or creates them, and records the sign-in.</summary>
    public async Task<UserDto> SignInAsync(SignInInput input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var username = Username.Create(input.Username);

        var user = await users.GetByUsernameAsync(username, cancellationToken).ConfigureAwait(false);
        if (user is null)
        {
            user = User.Create(username);
            users.Add(user);
        }

        Record(user, AuditAction.SignedIn, "Signed in");
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return UserDto.From(user);
    }

    public async Task SignOutAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await users.GetByIdAsync(new UserId(userId), cancellationToken).ConfigureAwait(false);
        if (user is null)
        {
            return;
        }

        Record(user, AuditAction.SignedOut, "Signed out");
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <returns>The user, or null if they no longer exist (for example after the database was reset).</returns>
    public async Task<UserDto?> GetAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await users.GetByIdAsync(new UserId(userId), cancellationToken).ConfigureAwait(false);
        return user is null ? null : UserDto.From(user);
    }

    private void Record(User user, AuditAction action, string summary) =>
        auditLog.Add(AuditEntry.Record(clock.GetUtcNow(), user.Id, action, AuditItemType.User, user.Id.Value, user.Username.Value, null, summary));
}
