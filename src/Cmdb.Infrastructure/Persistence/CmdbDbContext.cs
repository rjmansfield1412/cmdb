using Cmdb.Application;
using Cmdb.Domain.Audit;
using Cmdb.Domain.Catalog;
using Cmdb.Domain.Common;
using Cmdb.Domain.Identity;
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

    /// <summary>Shadow column holding a catalogue entry's case-insensitive unique key.</summary>
    internal const string NormalizedKey = "NormalizedKey";

    /// <summary>Shadow column holding an installed version in upper case, for the per-VM unique index.</summary>
    internal const string NormalizedVersion = "NormalizedVersion";

    public DbSet<VirtualMachine> VirtualMachines => Set<VirtualMachine>();

    public DbSet<AvailabilityZone> AvailabilityZones => Set<AvailabilityZone>();

    public DbSet<OsCatalogEntry> OsCatalog => Set<OsCatalogEntry>();

    public DbSet<ProductCatalogEntry> ProductCatalog => Set<ProductCatalogEntry>();

    public DbSet<User> Users => Set<User>();

    public DbSet<AuditEntry> AuditLog => Set<AuditEntry>();

    /// <summary>
    /// Saves for a use case. A unique index or foreign key that refuses the change (two requests racing past
    /// the rules checks) becomes a <see cref="DomainConflictException"/>, so callers see a conflict, not a database error.
    /// </summary>
    async Task IUnitOfWork.SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            throw new DomainConflictException("Someone else changed or deleted this item at the same time. Reload and try again.", ex);
        }
        catch (DbUpdateException ex) when (IsConstraintViolation(ex))
        {
            throw new DomainConflictException(
                "The change conflicts with data saved at the same time, for example a name that was just taken or an item that was just deleted. Reload and try again.",
                ex);
        }
    }

    /// <summary>True when the provider reports that a unique, foreign key or similar constraint refused the save.</summary>
    protected abstract bool IsConstraintViolation(DbUpdateException exception);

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

        Stamp<VirtualMachine>(NormalizedName, vm => vm.Name.Normalized);
        Stamp<AvailabilityZone>(NormalizedName, zone => zone.Name.Normalized);
        Stamp<OsCatalogEntry>(NormalizedKey, entry => entry.UniqueKey);
        Stamp<ProductCatalogEntry>(NormalizedKey, entry => entry.UniqueKey);
        Stamp<InstalledSoftware>(NormalizedVersion, installed => installed.Version.Normalized);
        Stamp<User>(NormalizedName, user => user.Username.Normalized);
    }

    private void Stamp<TEntity>(string property, Func<TEntity, string> value)
        where TEntity : class
    {
        foreach (var entry in ChangeTracker.Entries<TEntity>())
        {
            if (entry.State is EntityState.Added or EntityState.Modified)
            {
                entry.Property<string>(property).CurrentValue = value(entry.Entity);
            }
        }
    }
}
