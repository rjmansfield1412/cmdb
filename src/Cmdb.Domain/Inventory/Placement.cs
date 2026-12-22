using Cmdb.Domain.Common;

namespace Cmdb.Domain.Inventory;

/// <summary>
/// Says that a component runs on a virtual machine, optionally as one specific piece of software installed there.
/// Part of the <see cref="BusinessApplication"/> aggregate.
/// </summary>
public sealed class Placement : Entity<PlacementId>
{
    internal Placement(PlacementId id, VirtualMachineId virtualMachineId, InstalledSoftwareId? installedSoftwareId)
        : base(id)
    {
        VirtualMachineId = virtualMachineId;
        InstalledSoftwareId = installedSoftwareId;
    }

    // For the persistence layer.
    private Placement()
        : base(default)
    {
    }

    public VirtualMachineId VirtualMachineId { get; private set; }

    public InstalledSoftwareId? InstalledSoftwareId { get; private set; }

    internal void LinkTo(InstalledSoftwareId? installedSoftwareId) => InstalledSoftwareId = installedSoftwareId;
}
