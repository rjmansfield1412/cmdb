namespace Cmdb.Domain.Catalog;

/// <summary>Loads and stores <see cref="ProductCatalogEntry"/> aggregates. Changes are saved by the unit of work.</summary>
public interface IProductCatalogRepository
{
    Task<ProductCatalogEntry?> GetByIdAsync(ProductCatalogEntryId id, CancellationToken cancellationToken = default);

    /// <summary>Finds the entry that has the same unique key as these details, if any.</summary>
    Task<ProductCatalogEntry?> GetByKeyAsync(ProductDetails details, CancellationToken cancellationToken = default);

    /// <summary>Returns the ids from <paramref name="ids"/> that are not in the catalogue.</summary>
    Task<IReadOnlyList<ProductCatalogEntryId>> FindMissingAsync(IReadOnlyCollection<ProductCatalogEntryId> ids, CancellationToken cancellationToken = default);

    /// <summary>All entries, ordered by vendor and name, ignoring case.</summary>
    Task<IReadOnlyList<ProductCatalogEntry>> ListAsync(CancellationToken cancellationToken = default);

    void Add(ProductCatalogEntry entry);

    void Remove(ProductCatalogEntry entry);
}
