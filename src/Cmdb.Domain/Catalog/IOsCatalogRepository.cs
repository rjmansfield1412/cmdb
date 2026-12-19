namespace Cmdb.Domain.Catalog;

/// <summary>Loads and stores <see cref="OsCatalogEntry"/> aggregates. Changes are saved by the unit of work.</summary>
public interface IOsCatalogRepository
{
    Task<OsCatalogEntry?> GetByIdAsync(OsCatalogEntryId id, CancellationToken cancellationToken = default);

    /// <summary>Finds the entry that has the same unique key as these details, if any.</summary>
    Task<OsCatalogEntry?> GetByKeyAsync(OsReleaseDetails details, CancellationToken cancellationToken = default);

    /// <summary>All entries, ordered by vendor, name, edition and version (compared as text, ignoring case).</summary>
    Task<IReadOnlyList<OsCatalogEntry>> ListAsync(CancellationToken cancellationToken = default);

    void Add(OsCatalogEntry entry);

    void Remove(OsCatalogEntry entry);
}
