using Cmdb.Domain.Catalog;
using Cmdb.Domain.Common;

namespace Cmdb.Domain.Inventory;

/// <summary>
/// Domain service for rules that span aggregates: unique names and catalogue entries, references
/// from a VM that must exist, and not deleting anything a VM still uses. Unique indexes and foreign
/// keys in the database back these up, so a race between two requests still fails safely.
/// </summary>
public sealed class InventoryRulesService(
    IVirtualMachineRepository virtualMachines,
    IAvailabilityZoneRepository zones,
    IOsCatalogRepository osCatalog,
    IProductCatalogRepository productCatalog)
{
    /// <param name="name">The proposed machine name.</param>
    /// <param name="exceptId">The VM being renamed, which may keep its own name; null for a new VM.</param>
    /// <param name="cancellationToken">Cancels the lookup.</param>
    public async Task EnsureMachineNameIsAvailableAsync(MachineName name, VirtualMachineId? exceptId, CancellationToken cancellationToken = default)
    {
        var existing = await virtualMachines.GetByNameAsync(name, cancellationToken).ConfigureAwait(false);
        if (existing is not null && existing.Id != exceptId)
        {
            throw new DomainException($"A virtual machine named '{existing.Name}' already exists.");
        }
    }

    public async Task EnsureZoneNameIsAvailableAsync(AvailabilityZoneName name, AvailabilityZoneId? exceptId, CancellationToken cancellationToken = default)
    {
        var existing = await zones.GetByNameAsync(name, cancellationToken).ConfigureAwait(false);
        if (existing is not null && existing.Id != exceptId)
        {
            throw new DomainException($"An availability zone named '{existing.Name}' already exists.");
        }
    }

    public async Task EnsureOsEntryIsUniqueAsync(OsReleaseDetails details, OsCatalogEntryId? exceptId, CancellationToken cancellationToken = default)
    {
        var existing = await osCatalog.GetByKeyAsync(details, cancellationToken).ConfigureAwait(false);
        if (existing is not null && existing.Id != exceptId)
        {
            throw new DomainException($"The OS catalogue already has '{existing.DisplayName}' from {existing.Vendor}.");
        }
    }

    public async Task EnsureProductIsUniqueAsync(ProductDetails details, ProductCatalogEntryId? exceptId, CancellationToken cancellationToken = default)
    {
        var existing = await productCatalog.GetByKeyAsync(details, cancellationToken).ConfigureAwait(false);
        if (existing is not null && existing.Id != exceptId)
        {
            throw new DomainException($"The product catalogue already has '{existing.Name}'{(existing.Vendor is null ? string.Empty : $" from {existing.Vendor}")}.");
        }
    }

    /// <summary>Checks that the zone, OS entry and every product the VM refers to exist.</summary>
    public async Task EnsureReferencesExistAsync(VirtualMachine virtualMachine, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(virtualMachine);

        if (await zones.GetByIdAsync(virtualMachine.AvailabilityZoneId, cancellationToken).ConfigureAwait(false) is null)
        {
            throw new DomainException($"Availability zone {virtualMachine.AvailabilityZoneId} does not exist.");
        }

        if (await osCatalog.GetByIdAsync(virtualMachine.OperatingSystemId, cancellationToken).ConfigureAwait(false) is null)
        {
            throw new DomainException($"OS catalogue entry {virtualMachine.OperatingSystemId} does not exist.");
        }

        var missing = await productCatalog.FindMissingAsync(virtualMachine.ReferencedProducts.ToList(), cancellationToken).ConfigureAwait(false);
        if (missing.Count > 0)
        {
            throw new DomainException($"These products are not in the product catalogue: {string.Join(", ", missing)}.");
        }
    }

    public async Task EnsureZoneCanBeDeletedAsync(AvailabilityZoneId zoneId, CancellationToken cancellationToken = default) =>
        EnsureUnused(await virtualMachines.CountInAvailabilityZoneAsync(zoneId, cancellationToken).ConfigureAwait(false), "The availability zone still has");

    public async Task EnsureOsEntryCanBeDeletedAsync(OsCatalogEntryId osId, CancellationToken cancellationToken = default) =>
        EnsureUnused(await virtualMachines.CountRunningOsAsync(osId, cancellationToken).ConfigureAwait(false), "This operating system is still used by");

    public async Task EnsureProductCanBeDeletedAsync(ProductCatalogEntryId productId, CancellationToken cancellationToken = default) =>
        EnsureUnused(await virtualMachines.CountWithProductAsync(productId, cancellationToken).ConfigureAwait(false), "This product is still installed on");

    private static void EnsureUnused(int count, string prefix)
    {
        if (count > 0)
        {
            throw new DomainException($"{prefix} {count} virtual machine{(count == 1 ? string.Empty : "s")}. Change or delete them first.");
        }
    }
}
