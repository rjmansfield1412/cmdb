using Cmdb.Domain.Catalog;
using Cmdb.Domain.Common;

namespace Cmdb.Domain.Inventory;

/// <summary>
/// Domain service for Inventory rules that span aggregates: unique machine and zone names, references
/// from a VM that must exist, an owner that must be a known team, and not deleting a zone, catalogue entry or team that a VM or application still uses.
/// Rules for applications themselves are in <see cref="ApplicationRulesService"/>.
/// Catalogue uniqueness is in <see cref="CatalogRulesService"/>. Unique indexes and foreign
/// keys in the database back these up, so a race between two requests still fails safely.
/// </summary>
public sealed class InventoryRulesService(
    IVirtualMachineRepository virtualMachines,
    IAvailabilityZoneRepository zones,
    IOsCatalogRepository osCatalog,
    IProductCatalogRepository productCatalog,
    IApplicationRepository applications,
    ITeamRepository teams)
{
    /// <param name="name">The proposed machine name.</param>
    /// <param name="exceptId">The VM being renamed, which may keep its own name; null for a new VM.</param>
    /// <param name="cancellationToken">Cancels the lookup.</param>
    public async Task EnsureMachineNameIsAvailableAsync(MachineName name, VirtualMachineId? exceptId, CancellationToken cancellationToken = default)
    {
        var existing = await virtualMachines.GetByNameAsync(name, cancellationToken).ConfigureAwait(false);
        if (existing is not null && existing.Id != exceptId)
        {
            throw new DomainConflictException($"A virtual machine named '{existing.Name}' already exists.");
        }
    }

    public async Task EnsureZoneNameIsAvailableAsync(AvailabilityZoneName name, AvailabilityZoneId? exceptId, CancellationToken cancellationToken = default)
    {
        var existing = await zones.GetByNameAsync(name, cancellationToken).ConfigureAwait(false);
        if (existing is not null && existing.Id != exceptId)
        {
            throw new DomainConflictException($"An availability zone named '{existing.Name}' already exists.");
        }
    }

    public async Task EnsureExternalDomainIsAvailableAsync(ExternalDomain domain, AvailabilityZoneId exceptId, CancellationToken cancellationToken = default)
    {
        var existing = await zones.GetByExternalDomainAsync(domain, cancellationToken).ConfigureAwait(false);
        if (existing is not null && existing.Id != exceptId)
        {
            throw new DomainConflictException($"{domain} is already the external domain of '{existing.Name}'.");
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

    /// <summary>The owner of a VM or application, if it has one, must be in the team catalogue.</summary>
    public async Task EnsureOwnerExistsAsync(TeamId? ownerId, CancellationToken cancellationToken = default)
    {
        if (ownerId is { } id && await teams.GetByIdAsync(id, cancellationToken).ConfigureAwait(false) is null)
        {
            throw new DomainException($"Team {id} is not in the team catalogue. Add the team first.");
        }
    }

    public async Task EnsureTeamCanBeDeletedAsync(TeamId teamId, CancellationToken cancellationToken = default)
    {
        var vms = await virtualMachines.CountOwnedByAsync(teamId, cancellationToken).ConfigureAwait(false);
        var apps = await applications.CountOwnedByAsync(teamId, cancellationToken).ConfigureAwait(false);
        var owned = new[] { (Count: vms, Text: Counted(vms, "virtual machine")), (Count: apps, Text: Counted(apps, "application")) }
            .Where(o => o.Count > 0)
            .Select(o => o.Text)
            .ToList();
        if (owned.Count > 0)
        {
            throw new DomainConflictException($"This team still owns {string.Join(" and ", owned)}. Give them another owner first.");
        }
    }

    public async Task EnsureZoneCanBeDeletedAsync(AvailabilityZoneId zoneId, CancellationToken cancellationToken = default)
    {
        EnsureUnused(await virtualMachines.CountInAvailabilityZoneAsync(zoneId, cancellationToken).ConfigureAwait(false), "The availability zone still has");
        EnsureUnused(await applications.CountInAvailabilityZoneAsync(zoneId, cancellationToken).ConfigureAwait(false), "The availability zone still has", "application");
    }

    public async Task EnsureOsEntryCanBeDeletedAsync(OsCatalogEntryId osId, CancellationToken cancellationToken = default) =>
        EnsureUnused(await virtualMachines.CountRunningOsAsync(osId, cancellationToken).ConfigureAwait(false), "This operating system is still used by");

    public async Task EnsureProductCanBeDeletedAsync(ProductCatalogEntryId productId, CancellationToken cancellationToken = default)
    {
        EnsureUnused(await virtualMachines.CountWithProductAsync(productId, cancellationToken).ConfigureAwait(false), "This product is still installed on");
        EnsureUnused(await applications.CountWithProductAsync(productId, cancellationToken).ConfigureAwait(false), "This product is still used by", "application");
    }

    private static void EnsureUnused(int count, string prefix, string user = "virtual machine")
    {
        if (count > 0)
        {
            throw new DomainConflictException($"{prefix} {Counted(count, user)}. Change or delete them first.");
        }
    }

    private static string Counted(int count, string what) => $"{count} {what}{(count == 1 ? string.Empty : "s")}";
}
