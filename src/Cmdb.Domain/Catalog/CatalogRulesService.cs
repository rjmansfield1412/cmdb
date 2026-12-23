using Cmdb.Domain.Common;

namespace Cmdb.Domain.Catalog;

/// <summary>
/// Domain service for rules that span catalogue entries: no two OS entries, products or teams with the same
/// case-insensitive key. Unique indexes in the database back these up. Whether an entry is still in use
/// by a VM or application is an Inventory question, answered by <see cref="Inventory.InventoryRulesService"/>.
/// </summary>
public sealed class CatalogRulesService(IOsCatalogRepository osCatalog, IProductCatalogRepository productCatalog, ITeamRepository teams)
{
    /// <param name="details">The proposed OS release.</param>
    /// <param name="exceptId">The entry being revised, which may keep its own key; null for a new entry.</param>
    /// <param name="cancellationToken">Cancels the lookup.</param>
    public async Task EnsureOsEntryIsUniqueAsync(OsReleaseDetails details, OsCatalogEntryId? exceptId, CancellationToken cancellationToken = default)
    {
        var existing = await osCatalog.GetByKeyAsync(details, cancellationToken).ConfigureAwait(false);
        if (existing is not null && existing.Id != exceptId)
        {
            throw new DomainConflictException($"The OS catalogue already has '{existing.DisplayName}' from {existing.Vendor}.");
        }
    }

    public async Task EnsureProductIsUniqueAsync(ProductDetails details, ProductCatalogEntryId? exceptId, CancellationToken cancellationToken = default)
    {
        var existing = await productCatalog.GetByKeyAsync(details, cancellationToken).ConfigureAwait(false);
        if (existing is not null && existing.Id != exceptId)
        {
            throw new DomainConflictException($"The product catalogue already has '{existing.Name}'{(existing.Vendor is null ? string.Empty : $" from {existing.Vendor}")}.");
        }
    }

    public async Task EnsureTeamNameIsAvailableAsync(TeamName name, TeamId? exceptId, CancellationToken cancellationToken = default)
    {
        var existing = await teams.GetByNameAsync(name, cancellationToken).ConfigureAwait(false);
        if (existing is not null && existing.Id != exceptId)
        {
            throw new DomainConflictException($"The team catalogue already has '{existing.Name}'.");
        }
    }
}
