using Cmdb.Application;
using Cmdb.Domain.Inventory;
using Microsoft.EntityFrameworkCore;

namespace Cmdb.Infrastructure.Persistence;

/// <summary>
/// The CMDB's EF Core model, independent of the database provider. Each provider has a small
/// subclass (for example <see cref="Sqlite.SqliteCmdbDbContext"/>) that owns its own migrations.
/// </summary>
public abstract class CmdbDbContext(DbContextOptions options) : DbContext(options), IUnitOfWork
{
    /// <summary>Shadow column holding the upper-case name, used for case-insensitive lookups and unique indexes.</summary>
    internal const string NormalizedName = "NormalizedName";

    public DbSet<VirtualMachine> VirtualMachines => Set<VirtualMachine>();

    public DbSet<AvailabilityZone> AvailabilityZones => Set<AvailabilityZone>();

    async Task IUnitOfWork.SaveChangesAsync(CancellationToken cancellationToken) =>
        await SaveChangesAsync(cancellationToken).ConfigureAwait(false);

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        StampNormalizedNames();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        StampNormalizedNames();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CmdbDbContext).Assembly);

    private void StampNormalizedNames()
    {
        ChangeTracker.DetectChanges();

        foreach (var entry in ChangeTracker.Entries<VirtualMachine>())
        {
            if (entry.State is EntityState.Added or EntityState.Modified)
            {
                entry.Property<string>(NormalizedName).CurrentValue = entry.Entity.Name.Normalized;
            }
        }

        foreach (var entry in ChangeTracker.Entries<AvailabilityZone>())
        {
            if (entry.State is EntityState.Added or EntityState.Modified)
            {
                entry.Property<string>(NormalizedName).CurrentValue = entry.Entity.Name.Normalized;
            }
        }
    }
}
