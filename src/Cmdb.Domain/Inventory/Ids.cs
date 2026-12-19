namespace Cmdb.Domain.Inventory;

/// <summary>Identity of a <see cref="VirtualMachine"/>.</summary>
public readonly record struct VirtualMachineId(Guid Value)
{
    public static VirtualMachineId New() => new(Guid.CreateVersion7());

    public override string ToString() => Value.ToString();
}

/// <summary>Identity of an <see cref="InstalledSoftware"/> entry within its virtual machine.</summary>
public readonly record struct InstalledSoftwareId(Guid Value)
{
    public static InstalledSoftwareId New() => new(Guid.CreateVersion7());

    public override string ToString() => Value.ToString();
}

/// <summary>Identity of an <see cref="AvailabilityZone"/>.</summary>
public readonly record struct AvailabilityZoneId(Guid Value)
{
    public static AvailabilityZoneId New() => new(Guid.CreateVersion7());

    public override string ToString() => Value.ToString();
}
