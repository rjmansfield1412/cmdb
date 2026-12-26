using Cmdb.Domain.Catalog;
using Microsoft.EntityFrameworkCore;

namespace Cmdb.Infrastructure.Persistence.Repositories;

internal sealed class TeamRepository(CmdbDbContext db) : ITeamRepository
{
    public Task<Team?> GetByIdAsync(TeamId id, CancellationToken cancellationToken = default) =>
        db.Teams.SingleOrDefaultAsync(t => t.Id == id, cancellationToken);

    public Task<Team?> GetByNameAsync(TeamName name, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(name);
        var normalized = name.Normalized;
        return db.Teams.SingleOrDefaultAsync(t => EF.Property<string>(t, CmdbDbContext.NormalizedName) == normalized, cancellationToken);
    }

    public async Task<IReadOnlyList<Team>> ListAsync(CancellationToken cancellationToken = default) =>
        await db.Teams
            .OrderBy(t => EF.Property<string>(t, CmdbDbContext.NormalizedName))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public void Add(Team team) => db.Teams.Add(team);

    public void Remove(Team team) => db.Teams.Remove(team);
}
