using Cmdb.Domain.Identity;
using Microsoft.EntityFrameworkCore;

namespace Cmdb.Infrastructure.Persistence.Repositories;

internal sealed class UserRepository(CmdbDbContext db) : IUserRepository
{
    public Task<User?> GetByIdAsync(UserId id, CancellationToken cancellationToken = default) =>
        db.Users.SingleOrDefaultAsync(u => u.Id == id, cancellationToken);

    public Task<User?> GetByUsernameAsync(Username username, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(username);
        var normalized = username.Normalized;
        return db.Users.SingleOrDefaultAsync(u => EF.Property<string>(u, CmdbDbContext.NormalizedName) == normalized, cancellationToken);
    }

    public async Task<IReadOnlyList<User>> ListAsync(CancellationToken cancellationToken = default) =>
        await db.Users.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);

    public void Add(User user) => db.Users.Add(user);
}
