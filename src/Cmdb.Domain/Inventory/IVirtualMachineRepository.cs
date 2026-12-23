using Cmdb.Domain.Catalog;

namespace Cmdb.Domain.Inventory;

/// <summary>Loads and stores <see cref="VirtualMachine"/> aggregates. Changes are saved by the unit of work.</summary>
public interface IVirtualMachineRepository
{
    Task<VirtualMachine?> GetByIdAsync(VirtualMachineId id, CancellationToken cancellationToken = default);

    /// <summary>Finds a VM by machine name, ignoring case.</summary>
    Task<VirtualMachine?> GetByNameAsync(MachineName name, CancellationToken cancellationToken = default);

    /// <summary>The VMs with these ids; ids that don't exist are left out.</summary>
    Task<IReadOnlyList<VirtualMachine>> ListByIdsAsync(IReadOnlyCollection<VirtualMachineId> ids, CancellationToken cancellationToken = default);

    Task<int> CountInAvailabilityZoneAsync(AvailabilityZoneId zoneId, CancellationToken cancellationToken = default);

    Task<int> CountRunningOsAsync(OsCatalogEntryId osId, CancellationToken cancellationToken = default);

    /// <summary>Number of VMs with at least one version of the product installed.</summary>
    Task<int> CountWithProductAsync(ProductCatalogEntryId productId, CancellationToken cancellationToken = default);

    Task<int> CountOwnedByAsync(TeamId teamId, CancellationToken cancellationToken = default);

    void Add(VirtualMachine virtualMachine);

    void Remove(VirtualMachine virtualMachine);
}
