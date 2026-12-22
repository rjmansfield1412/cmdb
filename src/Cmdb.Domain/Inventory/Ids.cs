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

/// <summary>Identity of a <see cref="BusinessApplication"/>.</summary>
public readonly record struct BusinessApplicationId(Guid Value)
{
    public static BusinessApplicationId New() => new(Guid.CreateVersion7());

    public override string ToString() => Value.ToString();
}

/// <summary>Identity of an <see cref="ApplicationComponent"/> within its application.</summary>
public readonly record struct ApplicationComponentId(Guid Value)
{
    public static ApplicationComponentId New() => new(Guid.CreateVersion7());

    public override string ToString() => Value.ToString();
}

/// <summary>Identity of a <see cref="Placement"/> within its component.</summary>
public readonly record struct PlacementId(Guid Value)
{
    public static PlacementId New() => new(Guid.CreateVersion7());

    public override string ToString() => Value.ToString();
}

/// <summary>Identity of an <see cref="Endpoint"/> within its component.</summary>
public readonly record struct EndpointId(Guid Value)
{
    public static EndpointId New() => new(Guid.CreateVersion7());

    public override string ToString() => Value.ToString();
}

/// <summary>Identity of a <see cref="ReviewReason"/> within its application.</summary>
public readonly record struct ReviewReasonId(Guid Value)
{
    public static ReviewReasonId New() => new(Guid.CreateVersion7());

    public override string ToString() => Value.ToString();
}
