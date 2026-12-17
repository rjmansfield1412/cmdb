using Cmdb.Domain.Inventory;
using Microsoft.EntityFrameworkCore;

namespace Cmdb.Infrastructure.Persistence.Repositories;

internal sealed class VirtualMachineRepository(CmdbDbContext db) : IVirtualMachineRepository
{
    public Task<VirtualMachine?> GetByIdAsync(VirtualMachineId id, CancellationToken cancellationToken = default) =>
        db.VirtualMachines.Include(v => v.Components).SingleOrDefaultAsync(v => v.Id == id, cancellationToken);

    public Task<VirtualMachine?> GetByNameAsync(MachineName name, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(name);
        var normalized = name.Normalized;
        return db.VirtualMachines
            .Include(v => v.Components)
            .SingleOrDefaultAsync(v => EF.Property<string>(v, CmdbDbContext.NormalizedName) == normalized, cancellationToken);
    }

    public Task<int> CountInAvailabilityZoneAsync(AvailabilityZoneId zoneId, CancellationToken cancellationToken = default) =>
        db.VirtualMachines.CountAsync(v => v.AvailabilityZoneId == zoneId, cancellationToken);

    public void Add(VirtualMachine virtualMachine) => db.VirtualMachines.Add(virtualMachine);

    public void Remove(VirtualMachine virtualMachine) => db.VirtualMachines.Remove(virtualMachine);
}
