using Cmdb.Domain.Catalog;
using Cmdb.Domain.Inventory;
using Microsoft.EntityFrameworkCore;

namespace Cmdb.Infrastructure.Persistence.Repositories;

internal sealed class ApplicationRepository(CmdbDbContext db) : IApplicationRepository
{
    /// <summary>Whole aggregates, one query per collection so rows don't multiply.</summary>
    private IQueryable<BusinessApplication> Aggregates => db.Applications
        .Include(a => a.Components).ThenInclude(c => c.Placements)
        .Include(a => a.Components).ThenInclude(c => c.Endpoints)
        .Include(a => a.Dependencies)
        .Include(a => a.ReviewReasons)
        .AsSplitQuery();

    public Task<BusinessApplication?> GetByIdAsync(BusinessApplicationId id, CancellationToken cancellationToken = default) =>
        Aggregates.SingleOrDefaultAsync(a => a.Id == id, cancellationToken);

    public Task<BusinessApplication?> GetByNameAsync(AvailabilityZoneId zoneId, ApplicationName name, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(name);
        var normalized = name.Normalized;
        return Aggregates.SingleOrDefaultAsync(
            a => a.AvailabilityZoneId == zoneId && EF.Property<string>(a, CmdbDbContext.NormalizedName) == normalized, cancellationToken);
    }

    public async Task<IReadOnlyList<BusinessApplication>> ListPlacedOnAsync(VirtualMachineId virtualMachineId, CancellationToken cancellationToken = default) =>
        await Aggregates
            .Where(a => a.Components.Any(c => c.Placements.Any(p => p.VirtualMachineId == virtualMachineId)))
            .OrderBy(a => EF.Property<string>(a, CmdbDbContext.NormalizedName))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public async Task<IReadOnlyList<BusinessApplication>> ListDependingOnAsync(BusinessApplicationId id, CancellationToken cancellationToken = default) =>
        await Aggregates
            .Where(a => a.Dependencies.Any(d => d.DependsOnId == id))
            .OrderBy(a => EF.Property<string>(a, CmdbDbContext.NormalizedName))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public async Task<IReadOnlyList<UrlUse>> ListUsesOfUrlAsync(EndpointUrl url, CancellationToken cancellationToken = default)
    {
        var uses = await (
                from a in db.Applications.AsNoTracking()
                from c in a.Components
                from e in c.Endpoints
                where e.Url == url
                select new { e.Id, a.Name, a.AvailabilityZoneId, e.Exposure })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return uses.Select(u => new UrlUse(u.Id, u.Name, u.AvailabilityZoneId, u.Exposure)).ToList();
    }

    public Task<int> CountInAvailabilityZoneAsync(AvailabilityZoneId zoneId, CancellationToken cancellationToken = default) =>
        db.Applications.CountAsync(a => a.AvailabilityZoneId == zoneId, cancellationToken);

    public Task<int> CountWithProductAsync(ProductCatalogEntryId productId, CancellationToken cancellationToken = default) =>
        db.Applications.CountAsync(a => a.Components.Any(c => c.ProductId == productId), cancellationToken);

    public Task<int> CountOwnedByAsync(TeamId teamId, CancellationToken cancellationToken = default) =>
        db.Applications.CountAsync(a => a.OwnerId == teamId, cancellationToken);

    public void Add(BusinessApplication application) => db.Applications.Add(application);

    public void Remove(BusinessApplication application) => db.Applications.Remove(application);
}
