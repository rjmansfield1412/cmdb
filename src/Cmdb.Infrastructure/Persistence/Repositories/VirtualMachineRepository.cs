using Cmdb.Domain.Catalog;
using Cmdb.Domain.Inventory;
using Microsoft.EntityFrameworkCore;

namespace Cmdb.Infrastructure.Persistence.Repositories;

internal sealed class VirtualMachineRepository(CmdbDbContext db) : IVirtualMachineRepository
{
    public Task<VirtualMachine?> GetByIdAsync(VirtualMachineId id, CancellationToken cancellationToken = default) =>
        db.VirtualMachines.Include(v => v.InstalledSoftware).SingleOrDefaultAsync(v => v.Id == id, cancellationToken);

    public Task<VirtualMachine?> GetByNameAsync(MachineName name, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(name);
        var normalized = name.Normalized;
        return db.VirtualMachines
            .Include(v => v.InstalledSoftware)
            .SingleOrDefaultAsync(v => EF.Property<string>(v, CmdbDbContext.NormalizedName) == normalized, cancellationToken);
    }

    public async Task<IReadOnlyList<VirtualMachine>> ListByIdsAsync(IReadOnlyCollection<VirtualMachineId> ids, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ids);
        return ids.Count == 0
            ? []
            : await db.VirtualMachines.Include(v => v.InstalledSoftware).Where(v => ids.Contains(v.Id)).ToListAsync(cancellationToken).ConfigureAwait(false);
    }

    public Task<int> CountInAvailabilityZoneAsync(AvailabilityZoneId zoneId, CancellationToken cancellationToken = default) =>
        db.VirtualMachines.CountAsync(v => v.AvailabilityZoneId == zoneId, cancellationToken);

    public Task<int> CountRunningOsAsync(OsCatalogEntryId osId, CancellationToken cancellationToken = default) =>
        db.VirtualMachines.CountAsync(v => v.OperatingSystemId == osId, cancellationToken);

    public Task<int> CountWithProductAsync(ProductCatalogEntryId productId, CancellationToken cancellationToken = default) =>
        db.VirtualMachines.CountAsync(v => v.InstalledSoftware.Any(s => s.ProductId == productId), cancellationToken);

    public Task<int> CountOwnedByAsync(TeamId teamId, CancellationToken cancellationToken = default) =>
        db.VirtualMachines.CountAsync(v => v.OwnerId == teamId, cancellationToken);

    public void Add(VirtualMachine virtualMachine) => db.VirtualMachines.Add(virtualMachine);

    public void Remove(VirtualMachine virtualMachine) => db.VirtualMachines.Remove(virtualMachine);
}
