using Cmdb.Application.Applications;
using Cmdb.Domain.Inventory;
using Cmdb.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Cmdb.Infrastructure.Search;

/// <summary>Reads a zone's application names and dependencies in two small queries.</summary>
internal sealed class EfApplicationGraphQuery(CmdbDbContext db) : IApplicationGraphQuery
{
    public async Task<ApplicationGraph> GetZoneGraphAsync(AvailabilityZoneId zoneId, CancellationToken cancellationToken = default)
    {
        var inZone = db.Applications.AsNoTracking().Where(a => a.AvailabilityZoneId == zoneId);
        var names = await inZone.Select(a => new { a.Id, a.Name }).ToListAsync(cancellationToken).ConfigureAwait(false);
        var edges = await (from a in inZone from d in a.Dependencies select new { a.Id, d.DependsOnId })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return new ApplicationGraph(
            names.ToDictionary(n => n.Id, n => n.Name.Value),
            edges.Select(e => new DependencyEdge(e.Id, e.DependsOnId)).ToList());
    }
}
