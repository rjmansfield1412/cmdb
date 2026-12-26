using Cmdb.Application.Search;
using Cmdb.Domain.Catalog;
using Cmdb.Domain.Inventory;
using Cmdb.Infrastructure.Persistence;
using Cmdb.Infrastructure.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;

namespace Cmdb.Infrastructure.Search;

/// <summary>Reads every distinct searchable value, for typo-tolerant search. Small at this CMDB's scale.</summary>
internal sealed class EfSearchVocabulary(CmdbDbContext db) : ISearchVocabulary
{
    public async Task<IReadOnlyCollection<string>> GetValuesAsync(CancellationToken cancellationToken = default)
    {
        var values = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var vms = await db.VirtualMachines.AsNoTracking()
            .Select(v => new { v.Name, v.Description, v.OperatingSystemBuild })
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        foreach (var vm in vms)
        {
            Add(values, vm.Name.Value, vm.Description, vm.OperatingSystemBuild);
        }

        // Only teams that own a VM: a word found nowhere else would match no VM.
        await AddTeamsAsync(values, db.VirtualMachines.Select(v => v.OwnerId), cancellationToken).ConfigureAwait(false);

        var os = await db.OsCatalog.AsNoTracking()
            .Select(o => new { o.Vendor, o.Name, o.Edition, o.MajorVersion, o.MinorVersion })
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        foreach (var entry in os)
        {
            // The version as DisplayName shows it, which is also how the search compares it.
            var version = entry.MinorVersion is null ? entry.MajorVersion : $"{entry.MajorVersion}.{entry.MinorVersion}";
            Add(values, entry.Vendor, entry.Name, entry.Edition, version);
        }

        var products = await db.ProductCatalog.AsNoTracking()
            .Select(p => new { p.Vendor, p.Name })
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        foreach (var product in products)
        {
            Add(values, product.Vendor, product.Name);
        }

        var versions = await db.VirtualMachines.AsNoTracking()
            .SelectMany(v => v.InstalledSoftware)
            .Select(s => s.Version)
            .Distinct()
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        foreach (var version in versions)
        {
            Add(values, version.Value);
        }

        // Only applications and URLs with a VM behind them: a word found nowhere else would match no VM.
        var placed = db.Applications.AsNoTracking().Where(a => a.Components.Any(c => c.Placements.Any()));
        foreach (var name in await placed.Select(a => a.Name).Distinct().ToListAsync(cancellationToken).ConfigureAwait(false))
        {
            Add(values, name.Value);
        }

        // Joins rather than a SelectMany, which would need SQL APPLY, which SQLite lacks.
        var reachable =
            from e in db.Set<Endpoint>().AsNoTracking()
            join p in db.Set<Placement>()
                on EF.Property<ApplicationComponentId>(e, ApplicationKeys.ComponentId) equals EF.Property<ApplicationComponentId>(p, ApplicationKeys.ComponentId)
            join v in db.VirtualMachines on p.VirtualMachineId equals v.Id
            where v.Environment == e.Environment
            select e;
        await AddUrlsAsync(values, reachable, cancellationToken).ConfigureAwait(false);
        return values;
    }

    public async Task<IReadOnlyCollection<string>> GetApplicationValuesAsync(CancellationToken cancellationToken = default)
    {
        var values = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var applications = await db.Applications.AsNoTracking()
            .Select(a => new { a.Name, a.Description })
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        foreach (var application in applications)
        {
            Add(values, application.Name.Value, application.Description);
        }

        await AddTeamsAsync(values, db.Applications.Select(a => a.OwnerId), cancellationToken).ConfigureAwait(false);

        var components = db.Set<ApplicationComponent>().AsNoTracking();
        foreach (var name in await components.Select(c => c.Name).Distinct().ToListAsync(cancellationToken).ConfigureAwait(false))
        {
            Add(values, name);
        }

        // Only products a component uses: a word found nowhere else would match no application.
        var products = await db.ProductCatalog.AsNoTracking()
            .Where(p => components.Any(c => c.ProductId == p.Id))
            .Select(p => new { p.Vendor, p.Name })
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        foreach (var product in products)
        {
            Add(values, product.Vendor, product.Name);
        }

        await AddUrlsAsync(values, db.Set<Endpoint>().AsNoTracking(), cancellationToken).ConfigureAwait(false);
        return values;
    }

    private async Task AddTeamsAsync(HashSet<string> values, IQueryable<TeamId?> owners, CancellationToken cancellationToken)
    {
        var names = await db.Teams.AsNoTracking()
            .Where(t => owners.Contains(t.Id))
            .Select(t => t.Name)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        foreach (var name in names)
        {
            Add(values, name.Value);
        }
    }

    private static async Task AddUrlsAsync(HashSet<string> values, IQueryable<Endpoint> endpoints, CancellationToken cancellationToken)
    {
        foreach (var url in await endpoints.Select(e => e.Url).Distinct().ToListAsync(cancellationToken).ConfigureAwait(false))
        {
            Add(values, url.Value);
        }
    }

    private static void Add(HashSet<string> values, params string?[] candidates)
    {
        foreach (var candidate in candidates)
        {
            if (!string.IsNullOrWhiteSpace(candidate))
            {
                values.Add(candidate);
            }
        }
    }
}
