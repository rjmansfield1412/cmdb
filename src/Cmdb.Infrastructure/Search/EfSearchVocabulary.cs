using Cmdb.Application.Search;
using Cmdb.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Cmdb.Infrastructure.Search;

/// <summary>Reads every distinct searchable value, for typo-tolerant search. Small at this CMDB's scale.</summary>
internal sealed class EfSearchVocabulary(CmdbDbContext db) : ISearchVocabulary
{
    public async Task<IReadOnlyCollection<string>> GetValuesAsync(CancellationToken cancellationToken = default)
    {
        var values = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var vms = await db.VirtualMachines.AsNoTracking()
            .Select(v => new { v.Name, v.Owner, v.Description, v.OperatingSystemBuild })
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        foreach (var vm in vms)
        {
            Add(values, vm.Name.Value, vm.Owner, vm.Description, vm.OperatingSystemBuild);
        }

        var os = await db.OsCatalog.AsNoTracking()
            .Select(o => new { o.Vendor, o.Name, o.Edition })
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        foreach (var entry in os)
        {
            Add(values, entry.Vendor, entry.Name, entry.Edition);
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

        return values;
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
