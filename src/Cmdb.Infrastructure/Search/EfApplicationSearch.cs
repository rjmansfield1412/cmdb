using Cmdb.Application.Catalog;
using Cmdb.Application.Search;
using Cmdb.Domain.Catalog;
using Cmdb.Domain.Inventory;
using Cmdb.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Cmdb.Infrastructure.Search;

// As in EfVirtualMachineSearch: these calls become SQL, and the terms arrive already upper-cased.
#pragma warning disable CA1304, CA1311, CA1862, CA1826

/// <summary>
/// Application search with provider-neutral LINQ: every term is a case-insensitive substring match over the
/// application's own fields, its owner, its component names, the products they use and its URLs.
/// </summary>
internal sealed class EfApplicationSearch(CmdbDbContext db) : IApplicationSearch
{
    public async Task<SearchPage<ApplicationSummaryDto>> SearchAsync(ApplicationSearchCriteria criteria, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(criteria);
        var applications = Filter(db.Applications.AsNoTracking(), criteria);
        foreach (var alternatives in criteria.Terms)
        {
            applications = MatchTerm(applications, alternatives.ToList());
        }

        var rows =
            from a in applications
            join z in db.AvailabilityZones on a.AvailabilityZoneId equals z.Id
            join t in db.Teams on a.OwnerId equals (TeamId?)t.Id into owners
            from t in owners.DefaultIfEmpty()
            select new Row
            {
                Id = a.Id,
                Name = a.Name,
                SortName = EF.Property<string>(a, CmdbDbContext.NormalizedName),
                ZoneId = z.Id,
                ZoneName = z.Name,
                ZoneSortName = EF.Property<string>(z, CmdbDbContext.NormalizedName),
                OwnerId = a.OwnerId,
                OwnerName = t == null ? null : t.Name,
                OwnerSort = t == null ? null : EF.Property<string>(t, CmdbDbContext.NormalizedName),
                Description = a.Description,
                ComponentCount = a.Components.Count(),
                NeedsReview = a.ReviewReasons.Any(),
            };

        var total = await rows.CountAsync(cancellationToken).ConfigureAwait(false);
        var page = await Sort(rows, criteria.Sort, criteria.Descending)
            .Skip((criteria.Page - 1) * criteria.PageSize)
            .Take(criteria.PageSize)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return new SearchPage<ApplicationSummaryDto>(
            page.Select(r => new ApplicationSummaryDto(
                r.Id.Value, r.Name.Value, r.ZoneId.Value, r.ZoneName.Value, r.OwnerId is { } owner ? new TeamReferenceDto(owner.Value, r.OwnerName!.Value) : null, r.Description, r.ComponentCount, r.NeedsReview)).ToList(),
            total);
    }

    private IQueryable<BusinessApplication> Filter(IQueryable<BusinessApplication> applications, ApplicationSearchCriteria criteria)
    {
        if (criteria.Zones.Count > 0)
        {
            var zones = criteria.Zones.ToList();
            applications = applications.Where(a => zones.Contains(a.AvailabilityZoneId));
        }

        if (criteria.Environments.Count > 0)
        {
            var environments = criteria.Environments.ToList();
            applications = applications.Where(a => a.Components.Any(c =>
                c.Endpoints.Any(e => environments.Contains(e.Environment)) ||
                c.Placements.Any(p => db.VirtualMachines.Any(v => v.Id == p.VirtualMachineId && environments.Contains(v.Environment)))));
        }

        if (criteria.Owners.Count > 0)
        {
            var owners = criteria.Owners.Select(id => (TeamId?)id).ToList();
            applications = applications.Where(a => owners.Contains(a.OwnerId));
        }

        return criteria.NeedsReview is { } needsReview
            ? applications.Where(a => a.ReviewReasons.Any() == needsReview)
            : applications;
    }

    private IQueryable<BusinessApplication> MatchTerm(IQueryable<BusinessApplication> applications, List<string> alternatives)
    {
        var products = db.ProductCatalog
            .Where(p => alternatives.Any(t => p.Name.ToUpper().Contains(t) || (p.Vendor != null && p.Vendor.ToUpper().Contains(t))))
            .Select(p => (ProductCatalogEntryId?)p.Id);

        var owners = db.Teams
            .Where(o => alternatives.Any(t => EF.Property<string>(o, CmdbDbContext.NormalizedName).Contains(t)))
            .Select(o => (TeamId?)o.Id);

        return applications.Where(a =>
            alternatives.Any(t =>
                EF.Property<string>(a, CmdbDbContext.NormalizedName).Contains(t) ||
                (a.Description != null && a.Description.ToUpper().Contains(t))) ||
            owners.Contains(a.OwnerId) ||
            a.Components.Any(c =>
                products.Contains(c.ProductId) ||
                alternatives.Any(t => EF.Property<string>(c, CmdbDbContext.NormalizedComponentName).Contains(t)) ||
                c.Endpoints.Any(e => alternatives.Any(t => EF.Property<string>(e, CmdbDbContext.NormalizedUrl).Contains(t)))));
    }

    private static IQueryable<Row> Sort(IQueryable<Row> rows, ApplicationSortField sort, bool descending) => (sort, descending) switch
    {
        // Name and zone together are unique, so they make every order stable for paging.
        (ApplicationSortField.Zone, false) => rows.OrderBy(r => r.ZoneSortName).ThenBy(r => r.SortName),
        (ApplicationSortField.Zone, true) => rows.OrderByDescending(r => r.ZoneSortName).ThenByDescending(r => r.SortName),
        (ApplicationSortField.Owner, false) => rows.OrderBy(r => r.OwnerSort).ThenBy(r => r.SortName).ThenBy(r => r.ZoneSortName),
        (ApplicationSortField.Owner, true) => rows.OrderByDescending(r => r.OwnerSort).ThenByDescending(r => r.SortName).ThenByDescending(r => r.ZoneSortName),
        (_, false) => rows.OrderBy(r => r.SortName).ThenBy(r => r.ZoneSortName),
        (_, true) => rows.OrderByDescending(r => r.SortName).ThenByDescending(r => r.ZoneSortName),
    };

    private sealed class Row
    {
        public BusinessApplicationId Id { get; init; }

        public ApplicationName Name { get; init; } = null!;

        public string SortName { get; init; } = string.Empty;

        public AvailabilityZoneId ZoneId { get; init; }

        public AvailabilityZoneName ZoneName { get; init; } = null!;

        public string ZoneSortName { get; init; } = string.Empty;

        public TeamId? OwnerId { get; init; }

        public TeamName? OwnerName { get; init; }

        public string? OwnerSort { get; init; }

        public string? Description { get; init; }

        public int ComponentCount { get; init; }

        public bool NeedsReview { get; init; }
    }
}
#pragma warning restore CA1304, CA1311, CA1862, CA1826
