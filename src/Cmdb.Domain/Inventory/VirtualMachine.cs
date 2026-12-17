using Cmdb.Domain.Common;

namespace Cmdb.Domain.Inventory;

/// <summary>
/// A virtual machine and its software inventory. Aggregate root of the Inventory context.
/// Uniqueness of the machine name across all VMs is checked by <see cref="InventoryUniquenessService"/>.
/// </summary>
public sealed class VirtualMachine : AggregateRoot<VirtualMachineId>
{
    public const int EnvironmentMaxLength = 100;
    public const int OwnerMaxLength = 200;
    public const int DescriptionMaxLength = 1000;

    private readonly List<SoftwareComponent> _components = [];

    private VirtualMachine(VirtualMachineId id, MachineName name)
        : base(id) => Name = name;

    // For the persistence layer.
    private VirtualMachine()
        : base(default) => Name = null!;

    public MachineName Name { get; private set; }

    /// <summary>The zone the VM runs in. Every VM must be in a zone.</summary>
    public AvailabilityZoneId AvailabilityZoneId { get; private set; }

    public string? Environment { get; private set; }

    public string? Owner { get; private set; }

    public string? Description { get; private set; }

    /// <summary>The VM's software inventory.</summary>
    public IReadOnlyList<SoftwareComponent> Components => _components.AsReadOnly();

    public static VirtualMachine Register(
        MachineName name,
        AvailabilityZoneId availabilityZoneId,
        string? environment,
        string? owner,
        string? description)
    {
        ArgumentNullException.ThrowIfNull(name);

        var vm = new VirtualMachine(VirtualMachineId.New(), name);
        vm.MoveToAvailabilityZone(availabilityZoneId);
        vm.UpdateDetails(environment, owner, description);
        return vm;
    }

    public void Rename(MachineName name) => Name = name ?? throw new ArgumentNullException(nameof(name));

    public void MoveToAvailabilityZone(AvailabilityZoneId availabilityZoneId) =>
        AvailabilityZoneId = availabilityZoneId == default
            ? throw new DomainException("A virtual machine must be in an availability zone.")
            : availabilityZoneId;

    public void UpdateDetails(string? environment, string? owner, string? description)
    {
        Environment = Guard.Optional(environment, EnvironmentMaxLength, "Environment");
        Owner = Guard.Optional(owner, OwnerMaxLength, "Owner");
        Description = Guard.Optional(description, DescriptionMaxLength, "Description");
    }

    public SoftwareComponentId InstallComponent(SoftwareComponentDetails details)
    {
        var valid = SoftwareComponent.Validate(details);
        EnsureCanHold(valid, replacing: null);

        var component = new SoftwareComponent(SoftwareComponentId.New(), valid);
        _components.Add(component);
        return component.Id;
    }

    public void UpdateComponent(SoftwareComponentId componentId, SoftwareComponentDetails details)
    {
        var component = FindComponent(componentId);
        var valid = SoftwareComponent.Validate(details);
        EnsureCanHold(valid, replacing: component);

        component.Apply(valid);
    }

    public void UninstallComponent(SoftwareComponentId componentId) => _components.Remove(FindComponent(componentId));

    private SoftwareComponent FindComponent(SoftwareComponentId componentId) =>
        _components.SingleOrDefault(c => c.Id == componentId)
        ?? throw new DomainException($"Virtual machine '{Name}' has no component with id {componentId}.");

    private void EnsureCanHold(SoftwareComponentDetails details, SoftwareComponent? replacing)
    {
        var others = _components.Where(c => !ReferenceEquals(c, replacing)).ToList();

        if (others.Any(c => c.IsSameSoftwareAs(details)))
        {
            throw new DomainException(
                $"{details.Name} {details.Version} is already installed on virtual machine '{Name}'.");
        }

        if (details.Type == ComponentType.OperatingSystem && others.Any(c => c.Type == ComponentType.OperatingSystem))
        {
            throw new DomainException($"Virtual machine '{Name}' already has an operating system.");
        }
    }
}
