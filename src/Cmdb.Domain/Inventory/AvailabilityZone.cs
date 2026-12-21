using Cmdb.Domain.Common;

namespace Cmdb.Domain.Inventory;

/// <summary>
/// A defined region that virtual machines run in, managed by users. Aggregate root.
/// Virtual machines refer to it by <see cref="AvailabilityZoneId"/>.
/// </summary>
public sealed class AvailabilityZone : AggregateRoot<AvailabilityZoneId>
{
    public const int DescriptionMaxLength = 500;

    private AvailabilityZone(AvailabilityZoneId id, AvailabilityZoneName name)
        : base(id) => Name = name;

    // For the persistence layer.
    private AvailabilityZone()
        : base(default) => Name = null!;

    public AvailabilityZoneName Name { get; private set; }

    public string? Description { get; private set; }

    /// <summary>The domain this zone's External URLs live under, unique across zones. Null until someone records it.</summary>
    public ExternalDomain? ExternalDomain { get; private set; }

    public static AvailabilityZone Create(AvailabilityZoneName name, string? description)
    {
        ArgumentNullException.ThrowIfNull(name);

        var zone = new AvailabilityZone(AvailabilityZoneId.New(), name);
        zone.Describe(description);
        return zone;
    }

    public void Rename(AvailabilityZoneName name) => Name = name ?? throw new ArgumentNullException(nameof(name));

    public void Describe(string? description) =>
        Description = Guard.Optional(description, DescriptionMaxLength, "Description");

    /// <summary>Sets or clears the external domain. URLs already recorded are left as they are.</summary>
    public void SetExternalDomain(ExternalDomain? domain) => ExternalDomain = domain;
}
