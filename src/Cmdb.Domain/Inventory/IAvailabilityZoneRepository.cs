namespace Cmdb.Domain.Inventory;

/// <summary>Loads and stores <see cref="AvailabilityZone"/> aggregates. Changes are saved by the unit of work.</summary>
public interface IAvailabilityZoneRepository
{
    Task<AvailabilityZone?> GetByIdAsync(AvailabilityZoneId id, CancellationToken cancellationToken = default);

    /// <summary>Finds a zone by name, ignoring case.</summary>
    Task<AvailabilityZone?> GetByNameAsync(AvailabilityZoneName name, CancellationToken cancellationToken = default);

    Task<AvailabilityZone?> GetByExternalDomainAsync(ExternalDomain domain, CancellationToken cancellationToken = default);

    /// <summary>All zones, ordered by name.</summary>
    Task<IReadOnlyList<AvailabilityZone>> ListAsync(CancellationToken cancellationToken = default);

    void Add(AvailabilityZone zone);

    void Remove(AvailabilityZone zone);
}
