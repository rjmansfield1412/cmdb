using Cmdb.Domain.Audit;
using Cmdb.Domain.Catalog;
using Cmdb.Domain.Identity;
using Cmdb.Domain.Inventory;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Cmdb.Infrastructure.Persistence.Configurations;

/// <summary>Maps the domain's ids and value objects to plain columns.</summary>
internal static class Converters
{
    public static readonly ValueConverter<VirtualMachineId, Guid> VirtualMachineId = new(id => id.Value, value => new VirtualMachineId(value));

    public static readonly ValueConverter<InstalledSoftwareId, Guid> InstalledSoftwareId = new(id => id.Value, value => new InstalledSoftwareId(value));

    public static readonly ValueConverter<AvailabilityZoneId, Guid> AvailabilityZoneId = new(id => id.Value, value => new AvailabilityZoneId(value));

    public static readonly ValueConverter<OsCatalogEntryId, Guid> OsCatalogEntryId = new(id => id.Value, value => new OsCatalogEntryId(value));

    public static readonly ValueConverter<ProductCatalogEntryId, Guid> ProductCatalogEntryId = new(id => id.Value, value => new ProductCatalogEntryId(value));

    public static readonly ValueConverter<TeamId, Guid> TeamId = new(id => id.Value, value => new TeamId(value));

    public static readonly ValueConverter<UserId, Guid> UserId = new(id => id.Value, value => new UserId(value));

    public static readonly ValueConverter<AuditEntryId, Guid> AuditEntryId = new(id => id.Value, value => new AuditEntryId(value));

    public static readonly ValueConverter<BusinessApplicationId, Guid> BusinessApplicationId = new(id => id.Value, value => new BusinessApplicationId(value));

    public static readonly ValueConverter<ApplicationComponentId, Guid> ApplicationComponentId = new(id => id.Value, value => new ApplicationComponentId(value));

    public static readonly ValueConverter<PlacementId, Guid> PlacementId = new(id => id.Value, value => new PlacementId(value));

    public static readonly ValueConverter<EndpointId, Guid> EndpointId = new(id => id.Value, value => new EndpointId(value));

    public static readonly ValueConverter<ReviewReasonId, Guid> ReviewReasonId = new(id => id.Value, value => new ReviewReasonId(value));

    public static readonly ValueConverter<ApplicationName, string> ApplicationName = new(v => v.Value, value => Domain.Inventory.ApplicationName.Create(value));

    public static readonly ValueConverter<EndpointUrl, string> EndpointUrl = new(v => v.Value, value => Domain.Inventory.EndpointUrl.Create(value));

    public static readonly ValueConverter<ExternalDomain, string> ExternalDomain = new(v => v.Value, value => Domain.Inventory.ExternalDomain.Create(value));

    public static readonly ValueConverter<TeamName, string> TeamName = new(name => name.Value, value => Domain.Catalog.TeamName.Create(value));

    public static readonly ValueConverter<Username, string> Username = new(name => name.Value, value => Domain.Identity.Username.Create(value));

    public static readonly ValueConverter<MachineName, string> MachineName = new(name => name.Value, value => Domain.Inventory.MachineName.Create(value));

    public static readonly ValueConverter<AvailabilityZoneName, string> AvailabilityZoneName = new(name => name.Value, value => Domain.Inventory.AvailabilityZoneName.Create(value));

    public static readonly ValueConverter<SoftwareVersion, string> SoftwareVersion = new(version => version.Value, value => Domain.Inventory.SoftwareVersion.Create(value));

    // The value objects compare case-insensitively (the domain's notion of equality), but a change
    // of case must still be saved. These comparers make EF Core's change tracking case-sensitive.
    public static readonly ValueComparer<MachineName> MachineNameComparer = OrdinalComparer<MachineName>(name => name.Value);

    public static readonly ValueComparer<AvailabilityZoneName> AvailabilityZoneNameComparer = OrdinalComparer<AvailabilityZoneName>(name => name.Value);

    public static readonly ValueComparer<TeamName> TeamNameComparer = OrdinalComparer<TeamName>(name => name.Value);

    public static readonly ValueComparer<Username> UsernameComparer = OrdinalComparer<Username>(name => name.Value);

    public static readonly ValueComparer<ApplicationName> ApplicationNameComparer = OrdinalComparer<ApplicationName>(name => name.Value);

    public static readonly ValueComparer<SoftwareVersion> SoftwareVersionComparer = OrdinalComparer<SoftwareVersion>(version => version.Value);

    private static ValueComparer<T> OrdinalComparer<T>(Func<T, string> value)
        where T : class =>
        new(
            (a, b) => a == null ? b == null : b != null && string.Equals(value(a), value(b), StringComparison.Ordinal),
            v => v == null ? 0 : value(v).GetHashCode(StringComparison.Ordinal),
            v => v);
}
