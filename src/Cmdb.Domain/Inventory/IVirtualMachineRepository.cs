namespace Cmdb.Domain.Inventory;

/// <summary>Loads and stores <see cref="VirtualMachine"/> aggregates. Changes are saved by the unit of work.</summary>
public interface IVirtualMachineRepository
{
    Task<VirtualMachine?> GetByIdAsync(VirtualMachineId id, CancellationToken cancellationToken = default);

    /// <summary>Finds a VM by machine name, ignoring case.</summary>
    Task<VirtualMachine?> GetByNameAsync(MachineName name, CancellationToken cancellationToken = default);

    Task<int> CountInAvailabilityZoneAsync(AvailabilityZoneId zoneId, CancellationToken cancellationToken = default);

    void Add(VirtualMachine virtualMachine);

    void Remove(VirtualMachine virtualMachine);
}
