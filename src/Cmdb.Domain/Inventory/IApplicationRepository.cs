using Cmdb.Domain.Catalog;

namespace Cmdb.Domain.Inventory;

/// <summary>An endpoint that already uses a URL, and where.</summary>
public sealed record UrlUse(EndpointId EndpointId, ApplicationName ApplicationName, AvailabilityZoneId AvailabilityZoneId, Exposure Exposure);

/// <summary>Loads and stores <see cref="BusinessApplication"/> aggregates. Changes are saved by the unit of work.</summary>
public interface IApplicationRepository
{
    Task<BusinessApplication?> GetByIdAsync(BusinessApplicationId id, CancellationToken cancellationToken = default);

    /// <summary>Finds an application by name within a zone, ignoring case.</summary>
    Task<BusinessApplication?> GetByNameAsync(AvailabilityZoneId zoneId, ApplicationName name, CancellationToken cancellationToken = default);

    /// <summary>Applications with a component placed on the VM.</summary>
    Task<IReadOnlyList<BusinessApplication>> ListPlacedOnAsync(VirtualMachineId virtualMachineId, CancellationToken cancellationToken = default);

    /// <summary>Applications that depend directly on this one.</summary>
    Task<IReadOnlyList<BusinessApplication>> ListDependingOnAsync(BusinessApplicationId id, CancellationToken cancellationToken = default);

    /// <summary>Every endpoint, in any zone, that uses the URL.</summary>
    Task<IReadOnlyList<UrlUse>> ListUsesOfUrlAsync(EndpointUrl url, CancellationToken cancellationToken = default);

    Task<int> CountInAvailabilityZoneAsync(AvailabilityZoneId zoneId, CancellationToken cancellationToken = default);

    /// <summary>Number of applications with a component that uses the product.</summary>
    Task<int> CountWithProductAsync(ProductCatalogEntryId productId, CancellationToken cancellationToken = default);

    Task<int> CountOwnedByAsync(TeamId teamId, CancellationToken cancellationToken = default);

    void Add(BusinessApplication application);

    void Remove(BusinessApplication application);
}
