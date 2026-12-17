using Cmdb.Domain.Common;

namespace Cmdb.Domain.Inventory;

/// <summary>
/// A piece of software installed on a virtual machine: operating system, middleware, runtime,
/// database engine or application. Part of the <see cref="VirtualMachine"/> aggregate.
/// </summary>
public sealed class SoftwareComponent : Entity<SoftwareComponentId>
{
    public const int NameMaxLength = 200;
    public const int VendorMaxLength = 200;
    public const int InstallPathMaxLength = 400;

    internal SoftwareComponent(SoftwareComponentId id, SoftwareComponentDetails details)
        : base(id) => Apply(details);

    // For the persistence layer.
    private SoftwareComponent()
        : base(default)
    {
    }

    public string Name { get; private set; } = string.Empty;

    public string? Vendor { get; private set; }

    public ComponentVersion Version { get; private set; } = null!;

    public ComponentType Type { get; private set; }

    public string? InstallPath { get; private set; }

    internal static SoftwareComponentDetails Validate(SoftwareComponentDetails details)
    {
        ArgumentNullException.ThrowIfNull(details);
        ArgumentNullException.ThrowIfNull(details.Version);

        if (!Enum.IsDefined(details.Type))
        {
            throw new DomainException($"Unknown component type '{details.Type}'.");
        }

        return details with
        {
            Name = Guard.Required(details.Name, NameMaxLength, "Component name"),
            Vendor = Guard.Optional(details.Vendor, VendorMaxLength, "Vendor"),
            InstallPath = Guard.Optional(details.InstallPath, InstallPathMaxLength, "Install path"),
        };
    }

    internal bool IsSameSoftwareAs(SoftwareComponentDetails details) =>
        string.Equals(Name, details.Name, StringComparison.OrdinalIgnoreCase) && Version.Equals(details.Version);

    internal void Apply(SoftwareComponentDetails details)
    {
        Name = details.Name;
        Vendor = details.Vendor;
        Version = details.Version;
        Type = details.Type;
        InstallPath = details.InstallPath;
    }
}
