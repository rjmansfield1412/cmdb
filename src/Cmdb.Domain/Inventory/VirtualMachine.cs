using Cmdb.Domain.Catalog;
using Cmdb.Domain.Common;

namespace Cmdb.Domain.Inventory;

/// <summary>
/// A virtual machine: where it runs, which environment it serves, its operating system and the software
/// installed on it. Aggregate root of the Inventory context. Rules that span aggregates (unique names,
/// references that must exist) are checked by <see cref="InventoryRulesService"/>.
/// </summary>
public sealed class VirtualMachine : AggregateRoot<VirtualMachineId>
{
    public const int OwnerMaxLength = 200;
    public const int DescriptionMaxLength = 1000;
    public const int BuildMaxLength = 100;

    private readonly List<InstalledSoftware> _installedSoftware = [];

    private VirtualMachine(VirtualMachineId id, MachineName name)
        : base(id) => Name = name;

    // For the persistence layer.
    private VirtualMachine()
        : base(default) => Name = null!;

    public MachineName Name { get; private set; }

    /// <summary>The zone the VM runs in. Required.</summary>
    public AvailabilityZoneId AvailabilityZoneId { get; private set; }

    public DeploymentEnvironment Environment { get; private set; }

    /// <summary>The OS catalogue entry this VM runs. Required.</summary>
    public OsCatalogEntryId OperatingSystemId { get; private set; }

    /// <summary>This VM's own OS build number or kernel version, for example "20348.2849" or "5.14.0-427.el9".</summary>
    public string? OperatingSystemBuild { get; private set; }

    public string? Owner { get; private set; }

    public string? Description { get; private set; }

    /// <summary>The software installed on this VM, other than its operating system.</summary>
    public IReadOnlyList<InstalledSoftware> InstalledSoftware => _installedSoftware.AsReadOnly();

    /// <summary>The distinct catalogue products this VM uses.</summary>
    public IReadOnlySet<ProductCatalogEntryId> ReferencedProducts => _installedSoftware.Select(s => s.ProductId).ToHashSet();

    public static VirtualMachine Register(
        MachineName name,
        AvailabilityZoneId availabilityZoneId,
        DeploymentEnvironment environment,
        OsCatalogEntryId operatingSystemId,
        string? operatingSystemBuild,
        string? owner,
        string? description)
    {
        ArgumentNullException.ThrowIfNull(name);

        var vm = new VirtualMachine(VirtualMachineId.New(), name);
        vm.MoveToAvailabilityZone(availabilityZoneId);
        vm.ChangeEnvironment(environment);
        vm.ChangeOperatingSystem(operatingSystemId, operatingSystemBuild);
        vm.UpdateDetails(owner, description);
        return vm;
    }

    public void Rename(MachineName name) => Name = name ?? throw new ArgumentNullException(nameof(name));

    public void MoveToAvailabilityZone(AvailabilityZoneId availabilityZoneId) =>
        AvailabilityZoneId = Guard.Reference(availabilityZoneId, "Availability zone");

    public void ChangeEnvironment(DeploymentEnvironment environment) =>
        Environment = Guard.Defined(environment, "Environment");

    /// <summary>Points the VM at an OS catalogue entry and records its own build, e.g. after an upgrade or patch.</summary>
    public void ChangeOperatingSystem(OsCatalogEntryId operatingSystemId, string? build)
    {
        var id = Guard.Reference(operatingSystemId, "Operating system");
        var validBuild = Guard.Optional(build, BuildMaxLength, "OS build");
        OperatingSystemId = id;
        OperatingSystemBuild = validBuild;
    }

    public void UpdateDetails(string? owner, string? description)
    {
        var validOwner = Guard.Optional(owner, OwnerMaxLength, "Owner");
        var validDescription = Guard.Optional(description, DescriptionMaxLength, "Description");
        Owner = validOwner;
        Description = validDescription;
    }

    public InstalledSoftwareId InstallSoftware(SoftwareInstallation installation)
    {
        var valid = Inventory.InstalledSoftware.Validate(installation);
        EnsureNotAlreadyInstalled(valid, replacing: null);

        var installed = new InstalledSoftware(InstalledSoftwareId.New(), valid);
        _installedSoftware.Add(installed);
        return installed.Id;
    }

    /// <summary>Changes the version or install path of installed software. To swap products, uninstall and install.</summary>
    public void UpdateSoftware(InstalledSoftwareId installedSoftwareId, ComponentVersion version, string? installPath)
    {
        var installed = Find(installedSoftwareId);
        var valid = Inventory.InstalledSoftware.Validate(new SoftwareInstallation(installed.ProductId, version, installPath));
        EnsureNotAlreadyInstalled(valid, replacing: installed);

        installed.Apply(valid);
    }

    public void UninstallSoftware(InstalledSoftwareId installedSoftwareId) => _installedSoftware.Remove(Find(installedSoftwareId));

    private InstalledSoftware Find(InstalledSoftwareId id) =>
        _installedSoftware.SingleOrDefault(s => s.Id == id)
        ?? throw new DomainException($"Virtual machine '{Name}' has no installed software with id {id}.");

    private void EnsureNotAlreadyInstalled(SoftwareInstallation installation, InstalledSoftware? replacing)
    {
        if (_installedSoftware.Any(s => !ReferenceEquals(s, replacing) && s.IsSameAs(installation)))
        {
            throw new DomainException(
                $"Version {installation.Version} of this product is already installed on virtual machine '{Name}'.");
        }
    }
}
