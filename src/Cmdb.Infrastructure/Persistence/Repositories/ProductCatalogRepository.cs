using Cmdb.Domain.Catalog;
using Microsoft.EntityFrameworkCore;

namespace Cmdb.Infrastructure.Persistence.Repositories;

internal sealed class ProductCatalogRepository(CmdbDbContext db) : IProductCatalogRepository
{
    public Task<ProductCatalogEntry?> GetByIdAsync(ProductCatalogEntryId id, CancellationToken cancellationToken = default) =>
        db.ProductCatalog.SingleOrDefaultAsync(p => p.Id == id, cancellationToken);

    public Task<ProductCatalogEntry?> GetByKeyAsync(ProductDetails details, CancellationToken cancellationToken = default)
    {
        var key = ProductCatalogEntry.KeyFor(details);
        return db.ProductCatalog.SingleOrDefaultAsync(p => EF.Property<string>(p, CmdbDbContext.NormalizedKey) == key, cancellationToken);
    }

    public async Task<IReadOnlyList<ProductCatalogEntryId>> FindMissingAsync(IReadOnlyCollection<ProductCatalogEntryId> ids, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ids);
        if (ids.Count == 0)
        {
            return [];
        }

        var found = await db.ProductCatalog
            .Where(p => ids.Contains(p.Id))
            .Select(p => p.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return ids.Except(found).ToList();
    }

    public async Task<IReadOnlyList<ProductCatalogEntry>> ListAsync(CancellationToken cancellationToken = default) =>
        await db.ProductCatalog
            .OrderBy(p => EF.Property<string>(p, CmdbDbContext.NormalizedKey))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public void Add(ProductCatalogEntry entry) => db.ProductCatalog.Add(entry);

    public void Remove(ProductCatalogEntry entry) => db.ProductCatalog.Remove(entry);
}
