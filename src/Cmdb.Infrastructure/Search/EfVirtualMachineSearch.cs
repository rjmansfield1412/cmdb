using Cmdb.Application.Applications;
using Cmdb.Application.Catalog;
using Cmdb.Application.Search;
using Cmdb.Domain.Catalog;
using Cmdb.Domain.Inventory;
using Cmdb.Infrastructure.Persistence;
using Cmdb.Infrastructure.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;

namespace Cmdb.Infrastructure.Search;

// These rules target in-memory string handling. Here the calls are LINQ that EF Core turns into SQL
// (upper(), instr(), COUNT): culture overloads and StringComparison arguments can't be translated, and
// the search terms arrive already upper-cased.
#pragma warning disable CA1304, CA1311, CA1862, CA1826

/// <summary>
/// VM search with provider-neutral LINQ: every term is a case-insensitive substring match over the VM's own
/// fields, its owner, its OS entry, its installed software, and the applications and URLs it serves. Upper-case shadow columns are used where they exist;
/// other text is upper-cased in the query (on SQLite with <see cref="Persistence.Sqlite.SqliteFunctions"/>, so
/// accented letters fold too). A provider with a better text engine can replace this class.
/// </summary>
internal sealed class EfVirtualMachineSearch(CmdbDbContext db) : IVirtualMachineSearch
{
    /// <summary>The shadow foreign key from installed software to its VM (see InstalledSoftwareConfiguration).</summary>
    private const string InstalledSoftwareVmKey = "VirtualMachineId";

    public async Task<SearchPage<VirtualMachineSummaryDto>> SearchAsync(VirtualMachineSearchCriteria criteria, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(criteria);

        var vms = Filter(db.VirtualMachines.AsNoTracking(), criteria);
        foreach (var alternatives in criteria.Terms)
        {
            vms = MatchTerm(vms, alternatives.ToList());
        }

        var rows =
            from v in vms
            join z in db.AvailabilityZones on v.AvailabilityZoneId equals z.Id
            join o in db.OsCatalog on v.OperatingSystemId equals o.Id
            join t in db.Teams on v.OwnerId equals (TeamId?)t.Id into owners
            from t in owners.DefaultIfEmpty()
            select new Row
            {
                Id = v.Id,
                Name = v.Name,
                NormalizedName = EF.Property<string>(v, CmdbDbContext.NormalizedName),
                ZoneId = z.Id,
                ZoneName = z.Name,
                ZoneSortName = EF.Property<string>(z, CmdbDbContext.NormalizedName),
                Environment = v.Environment,
                EnvironmentOrder =
                    v.Environment == DeploymentEnvironment.Production ? 1 :
                    v.Environment == DeploymentEnvironment.Staging ? 2 :
                    v.Environment == DeploymentEnvironment.Test ? 3 : 4,
                Os = o,
                OsSortName = o.Name.ToUpper(),
                OsSortEdition = o.Edition == null ? null : o.Edition.ToUpper(),
                OsSortMajorLength = o.MajorVersion.Length,
                OsSortMajor = o.MajorVersion,
                OsSortMinorLength = o.MinorVersion == null ? 0 : o.MinorVersion.Length,
                OsSortMinor = o.MinorVersion,
                Build = v.OperatingSystemBuild,
                OwnerId = v.OwnerId,
                OwnerName = t == null ? null : t.Name,
                OwnerSort = t == null ? null : EF.Property<string>(t, CmdbDbContext.NormalizedName),
                SoftwareCount = v.InstalledSoftware.Count(),
            };

        var total = await rows.CountAsync(cancellationToken).ConfigureAwait(false);
        var page = await Sort(rows, criteria.Sort, criteria.Descending)
            .Skip((criteria.Page - 1) * criteria.PageSize)
            .Take(criteria.PageSize)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var versions = await LoadVersionsAsync(page.Select(r => r.Id).ToList(), criteria.VersionsOf, cancellationToken).ConfigureAwait(false);
        var applications = await LoadApplicationsAsync(page.Select(r => r.Id).ToList(), cancellationToken).ConfigureAwait(false);
        var items = page
            .Select(r => new VirtualMachineSummaryDto(
                r.Id.Value, r.Name.Value, r.ZoneId.Value, r.ZoneName.Value, r.Environment, r.Os.Id.Value, r.Os.DisplayName, r.Build, r.OwnerId is { } owner ? new TeamReferenceDto(owner.Value, r.OwnerName!.Value) : null, r.SoftwareCount,
                VersionsFor(r.Id, criteria.VersionsOf, versions),
                applications[r.Id].ToList()))
            .ToList();
        return new SearchPage<VirtualMachineSummaryDto>(items, total);
    }

    /// <summary>The applications with a component on each VM, by name, in one query.</summary>
    private async Task<ILookup<VirtualMachineId, ApplicationReferenceDto>> LoadApplicationsAsync(List<VirtualMachineId> vmIds, CancellationToken cancellationToken)
    {
        var rows = await (
                from a in db.Applications.AsNoTracking()
                from c in a.Components
                from p in c.Placements
                where vmIds.Contains(p.VirtualMachineId)
                select new { p.VirtualMachineId, a.Id, a.Name })
            .Distinct()
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return rows
            .OrderBy(r => r.Name.Value, StringComparer.OrdinalIgnoreCase)
            .ToLookup(r => r.VirtualMachineId, r => new ApplicationReferenceDto(r.Id.Value, r.Name.Value));
    }

    /// <summary>Every installed version of the requested products on the given VMs, in one query.</summary>
    private async Task<ILookup<(VirtualMachineId Vm, ProductCatalogEntryId Product), string>> LoadVersionsAsync(
        List<VirtualMachineId> vmIds, IReadOnlyList<ProductCatalogEntryId> productIds, CancellationToken cancellationToken)
    {
        if (vmIds.Count == 0 || productIds.Count == 0)
        {
            return Array.Empty<(VirtualMachineId, ProductCatalogEntryId, string)>().ToLookup(v => (v.Item1, v.Item2), v => v.Item3);
        }

        var products = productIds.ToList();
        // Straight from the owned table via its foreign key; a SelectMany from VMs would need SQL APPLY, which SQLite lacks.
        var rows = await db.Set<InstalledSoftware>().AsNoTracking()
            .Where(s => vmIds.Contains(EF.Property<VirtualMachineId>(s, InstalledSoftwareVmKey)) && products.Contains(s.ProductId))
            .Select(s => new { VmId = EF.Property<VirtualMachineId>(s, InstalledSoftwareVmKey), s.ProductId, s.Version })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return rows
            .OrderBy(r => r.Version.Value, StringComparer.OrdinalIgnoreCase)
            .ToLookup(r => (r.VmId, r.ProductId), r => r.Version.Value);
    }

    private static Dictionary<Guid, IReadOnlyList<string>> VersionsFor(
        VirtualMachineId vmId, IReadOnlyList<ProductCatalogEntryId> productIds, ILookup<(VirtualMachineId Vm, ProductCatalogEntryId Product), string> versions) =>
        productIds.ToDictionary(p => p.Value, p => (IReadOnlyList<string>)versions[(vmId, p)].ToList());

    private IQueryable<VirtualMachine> Filter(IQueryable<VirtualMachine> vms, VirtualMachineSearchCriteria criteria)
    {
        if (criteria.Zones.Count > 0)
        {
            var zones = criteria.Zones.ToList();
            vms = vms.Where(v => zones.Contains(v.AvailabilityZoneId));
        }

        if (criteria.Environments.Count > 0)
        {
            var environments = criteria.Environments.ToList();
            vms = vms.Where(v => environments.Contains(v.Environment));
        }

        if (criteria.Owners.Count > 0)
        {
            var owners = criteria.Owners.Select(id => (TeamId?)id).ToList();
            vms = vms.Where(v => owners.Contains(v.OwnerId));
        }

        if (criteria.OperatingSystems.Count > 0)
        {
            var os = criteria.OperatingSystems.ToList();
            vms = vms.Where(v => os.Contains(v.OperatingSystemId));
        }

        if (criteria.Products.Count > 0)
        {
            var products = criteria.Products.ToList();
            vms = vms.Where(v => v.InstalledSoftware.Any(s => products.Contains(s.ProductId)));
        }

        if (criteria.ProductTypes.Count > 0)
        {
            var types = criteria.ProductTypes.ToList();
            var productIds = db.ProductCatalog.Where(p => types.Contains(p.Type)).Select(p => p.Id);
            vms = vms.Where(v => v.InstalledSoftware.Any(s => productIds.Contains(s.ProductId)));
        }

        return vms;
    }

    private IQueryable<VirtualMachine> MatchTerm(IQueryable<VirtualMachine> vms, List<string> alternatives)
    {
        var matchingOs = db.OsCatalog
            .Where(o => alternatives.Any(a =>
                o.Vendor.ToUpper().Contains(a) ||
                o.Name.ToUpper().Contains(a) ||
                (o.Edition != null && o.Edition.ToUpper().Contains(a)) ||
                // The version as DisplayName shows it, so "9.4" is one word.
                (o.MinorVersion == null ? o.MajorVersion : o.MajorVersion + "." + o.MinorVersion).ToUpper().Contains(a)))
            .Select(o => o.Id);

        var matchingOwners = db.Teams
            .Where(t => alternatives.Any(a => EF.Property<string>(t, CmdbDbContext.NormalizedName).Contains(a)))
            .Select(t => (TeamId?)t.Id);

        var matchingProducts = db.ProductCatalog
            .Where(p => alternatives.Any(a =>
                p.Name.ToUpper().Contains(a) ||
                (p.Vendor != null && p.Vendor.ToUpper().Contains(a))))
            .Select(p => p.Id);

        var runningMatchingApplications =
            from a in db.Applications
            where alternatives.Any(t => EF.Property<string>(a, CmdbDbContext.NormalizedName).Contains(t))
            from c in a.Components
            from p in c.Placements
            select p.VirtualMachineId;

        // A URL reaches only the component's VMs in the endpoint's own environment.
        var behindMatchingUrls =
            from e in db.Set<Endpoint>()
            where alternatives.Any(t => EF.Property<string>(e, CmdbDbContext.NormalizedUrl).Contains(t))
            join p in db.Set<Placement>()
                on EF.Property<ApplicationComponentId>(e, ApplicationKeys.ComponentId) equals EF.Property<ApplicationComponentId>(p, ApplicationKeys.ComponentId)
            join behind in db.VirtualMachines on p.VirtualMachineId equals behind.Id
            where behind.Environment == e.Environment
            select behind.Id;

        return vms.Where(v =>
            runningMatchingApplications.Contains(v.Id) ||
            behindMatchingUrls.Contains(v.Id) ||
            alternatives.Any(a =>
                EF.Property<string>(v, CmdbDbContext.NormalizedName).Contains(a) ||
                (v.Description != null && v.Description.ToUpper().Contains(a)) ||
                (v.OperatingSystemBuild != null && v.OperatingSystemBuild.ToUpper().Contains(a))) ||
            matchingOwners.Contains(v.OwnerId) ||
            matchingOs.Contains(v.OperatingSystemId) ||
            v.InstalledSoftware.Any(s =>
                matchingProducts.Contains(s.ProductId) ||
                alternatives.Any(a => EF.Property<string>(s, CmdbDbContext.NormalizedVersion).Contains(a))));
    }

    private static IQueryable<Row> Sort(IQueryable<Row> rows, VmSortField sort, bool descending)
    {
        IOrderedQueryable<Row> ordered = (sort, descending) switch
        {
            (VmSortField.Zone, false) => rows.OrderBy(r => r.ZoneSortName),
            (VmSortField.Zone, true) => rows.OrderByDescending(r => r.ZoneSortName),
            (VmSortField.Environment, false) => rows.OrderBy(r => r.EnvironmentOrder),
            (VmSortField.Environment, true) => rows.OrderByDescending(r => r.EnvironmentOrder),
            // Versions sort by length, then text, which puts whole numbers in numeric order (9 before 10) without provider-specific SQL.
            (VmSortField.OperatingSystem, false) => rows.OrderBy(r => r.OsSortName).ThenBy(r => r.OsSortEdition)
                .ThenBy(r => r.OsSortMajorLength).ThenBy(r => r.OsSortMajor).ThenBy(r => r.OsSortMinorLength).ThenBy(r => r.OsSortMinor),
            (VmSortField.OperatingSystem, true) => rows.OrderByDescending(r => r.OsSortName).ThenByDescending(r => r.OsSortEdition)
                .ThenByDescending(r => r.OsSortMajorLength).ThenByDescending(r => r.OsSortMajor).ThenByDescending(r => r.OsSortMinorLength).ThenByDescending(r => r.OsSortMinor),
            (VmSortField.Owner, false) => rows.OrderBy(r => r.OwnerSort),
            (VmSortField.Owner, true) => rows.OrderByDescending(r => r.OwnerSort),
            (_, false) => rows.OrderBy(r => r.NormalizedName),
            (_, true) => rows.OrderByDescending(r => r.NormalizedName),
        };

        // Machine names are unique, so they make every order stable for paging.
        return sort == VmSortField.Name
            ? ordered
            : descending ? ordered.ThenByDescending(r => r.NormalizedName) : ordered.ThenBy(r => r.NormalizedName);
    }

    private sealed class Row
    {
        public VirtualMachineId Id { get; init; }

        public MachineName Name { get; init; } = null!;

        public string NormalizedName { get; init; } = string.Empty;

        public AvailabilityZoneId ZoneId { get; init; }

        public AvailabilityZoneName ZoneName { get; init; } = null!;

        public string ZoneSortName { get; init; } = string.Empty;

        public DeploymentEnvironment Environment { get; init; }

        public int EnvironmentOrder { get; init; }

        public OsCatalogEntry Os { get; init; } = null!;

        public string OsSortName { get; init; } = string.Empty;

        public string? OsSortEdition { get; init; }

        public int OsSortMajorLength { get; init; }

        public string OsSortMajor { get; init; } = string.Empty;

        public int OsSortMinorLength { get; init; }

        public string? OsSortMinor { get; init; }

        public string? Build { get; init; }

        public TeamId? OwnerId { get; init; }

        public TeamName? OwnerName { get; init; }

        public string? OwnerSort { get; init; }

        public int SoftwareCount { get; init; }
    }
}
#pragma warning restore CA1304, CA1311, CA1862, CA1826
