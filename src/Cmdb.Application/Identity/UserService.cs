using Cmdb.Domain.Identity;

namespace Cmdb.Application.Identity;

/// <summary>Reads the people who have signed in, for example to filter the audit log by person.</summary>
public sealed class UserService(IUserRepository users)
{
    /// <summary>Every user, sorted by display name ignoring case, then by username.</summary>
    public async Task<IReadOnlyList<UserDto>> ListAsync(CancellationToken cancellationToken = default)
    {
        var all = await users.ListAsync(cancellationToken).ConfigureAwait(false);
        return
        [
            .. all
                .OrderBy(u => u.DisplayName, StringComparer.InvariantCultureIgnoreCase)
                .ThenBy(u => u.Username.Value, StringComparer.InvariantCultureIgnoreCase)
                .Select(UserDto.From),
        ];
    }
}
