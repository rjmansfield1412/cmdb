namespace Cmdb.Domain.Identity;

/// <summary>Loads and stores <see cref="User"/> aggregates. Changes are saved by the unit of work.</summary>
public interface IUserRepository
{
    Task<User?> GetByIdAsync(UserId id, CancellationToken cancellationToken = default);

    /// <summary>Finds a user by username, ignoring case.</summary>
    Task<User?> GetByUsernameAsync(Username username, CancellationToken cancellationToken = default);

    /// <summary>All users, in no particular order.</summary>
    Task<IReadOnlyList<User>> ListAsync(CancellationToken cancellationToken = default);

    void Add(User user);
}
