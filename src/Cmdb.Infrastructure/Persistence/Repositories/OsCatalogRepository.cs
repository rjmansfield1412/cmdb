using Cmdb.Domain.Catalog;
using Microsoft.EntityFrameworkCore;

namespace Cmdb.Infrastructure.Persistence.Repositories;

internal sealed class OsCatalogRepository(CmdbDbContext db) : IOsCatalogRepository
{
    public Task<OsCatalogEntry?> GetByIdAsync(OsCatalogEntryId id, CancellationToken cancellationToken = default) =>
        db.OsCatalog.SingleOrDefaultAsync(o => o.Id == id, cancellationToken);

    public Task<OsCatalogEntry?> GetByKeyAsync(OsReleaseDetails details, CancellationToken cancellationToken = default)
    {
        var key = OsCatalogEntry.KeyFor(details);
        return db.OsCatalog.SingleOrDefaultAsync(o => EF.Property<string>(o, CmdbDbContext.NormalizedKey) == key, cancellationToken);
    }

    public async Task<IReadOnlyList<OsCatalogEntry>> ListAsync(CancellationToken cancellationToken = default) =>
        await db.OsCatalog
            .OrderBy(o => EF.Property<string>(o, CmdbDbContext.NormalizedKey))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public void Add(OsCatalogEntry entry) => db.OsCatalog.Add(entry);

    public void Remove(OsCatalogEntry entry) => db.OsCatalog.Remove(entry);
}
