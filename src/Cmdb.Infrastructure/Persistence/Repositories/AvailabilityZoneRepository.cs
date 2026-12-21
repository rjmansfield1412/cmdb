using Cmdb.Domain.Inventory;
using Microsoft.EntityFrameworkCore;

namespace Cmdb.Infrastructure.Persistence.Repositories;

internal sealed class AvailabilityZoneRepository(CmdbDbContext db) : IAvailabilityZoneRepository
{
    public Task<AvailabilityZone?> GetByIdAsync(AvailabilityZoneId id, CancellationToken cancellationToken = default) =>
        db.AvailabilityZones.SingleOrDefaultAsync(z => z.Id == id, cancellationToken);

    public Task<AvailabilityZone?> GetByNameAsync(AvailabilityZoneName name, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(name);
        var normalized = name.Normalized;
        return db.AvailabilityZones
            .SingleOrDefaultAsync(z => EF.Property<string>(z, CmdbDbContext.NormalizedName) == normalized, cancellationToken);
    }

    public Task<AvailabilityZone?> GetByExternalDomainAsync(ExternalDomain domain, CancellationToken cancellationToken = default) =>
        db.AvailabilityZones.SingleOrDefaultAsync(z => z.ExternalDomain == domain, cancellationToken);

    public async Task<IReadOnlyList<AvailabilityZone>> ListAsync(CancellationToken cancellationToken = default) =>
        await db.AvailabilityZones
            .OrderBy(z => EF.Property<string>(z, CmdbDbContext.NormalizedName))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public void Add(AvailabilityZone zone) => db.AvailabilityZones.Add(zone);

    public void Remove(AvailabilityZone zone) => db.AvailabilityZones.Remove(zone);
}
