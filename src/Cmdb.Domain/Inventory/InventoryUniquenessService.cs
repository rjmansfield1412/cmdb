using Cmdb.Domain.Common;

namespace Cmdb.Domain.Inventory;

/// <summary>
/// Domain service for rules that span more than one aggregate: unique machine names,
/// unique zone names, and not deleting a zone that still has virtual machines.
/// The database also enforces uniqueness, so a race between two requests still fails safely.
/// </summary>
public sealed class InventoryUniquenessService(
    IVirtualMachineRepository virtualMachines,
    IAvailabilityZoneRepository zones)
{
    /// <param name="name">The proposed machine name.</param>
    /// <param name="exceptId">The VM being renamed, which may keep its own name; null for a new VM.</param>
    /// <param name="cancellationToken">Cancels the lookup.</param>
    public async Task EnsureMachineNameIsAvailableAsync(
        MachineName name,
        VirtualMachineId? exceptId,
        CancellationToken cancellationToken = default)
    {
        var existing = await virtualMachines.GetByNameAsync(name, cancellationToken).ConfigureAwait(false);
        if (existing is not null && existing.Id != exceptId)
        {
            throw new DomainException($"A virtual machine named '{existing.Name}' already exists.");
        }
    }

    /// <param name="name">The proposed zone name.</param>
    /// <param name="exceptId">The zone being renamed, which may keep its own name; null for a new zone.</param>
    /// <param name="cancellationToken">Cancels the lookup.</param>
    public async Task EnsureZoneNameIsAvailableAsync(
        AvailabilityZoneName name,
        AvailabilityZoneId? exceptId,
        CancellationToken cancellationToken = default)
    {
        var existing = await zones.GetByNameAsync(name, cancellationToken).ConfigureAwait(false);
        if (existing is not null && existing.Id != exceptId)
        {
            throw new DomainException($"An availability zone named '{existing.Name}' already exists.");
        }
    }

    public async Task EnsureZoneCanBeDeletedAsync(AvailabilityZoneId zoneId, CancellationToken cancellationToken = default)
    {
        var count = await virtualMachines.CountInAvailabilityZoneAsync(zoneId, cancellationToken).ConfigureAwait(false);
        if (count > 0)
        {
            throw new DomainException(
                $"The availability zone still has {count} virtual machine{(count == 1 ? string.Empty : "s")}. Move or delete them first.");
        }
    }
}
