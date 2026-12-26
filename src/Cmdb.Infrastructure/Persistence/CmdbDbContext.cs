using Cmdb.Application;
using Cmdb.Domain.Audit;
using Cmdb.Domain.Catalog;
using Cmdb.Domain.Common;
using Cmdb.Domain.Identity;
using Cmdb.Domain.Inventory;
using Cmdb.Infrastructure.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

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

    /// <summary>Shadow property holding a component's upper-case name. Named apart from the domain's own NormalizedName.</summary>
    internal const string NormalizedComponentName = "NormalizedComponentName";

    /// <summary>Shadow column holding an endpoint's upper-case URL, for case-insensitive search.</summary>
    internal const string NormalizedUrl = "NormalizedUrl";

    /// <summary>Shadow column copying the application's zone onto its endpoints, for the per-zone unique index.</summary>
    internal const string EndpointZoneId = "AvailabilityZoneId";

    /// <summary>Shadow column holding the URL of an External endpoint and null for an Internal one, for the CMDB-wide unique index.</summary>
    internal const string ExternalUrl = "ExternalUrl";

    /// <summary>
    /// Shadow concurrency token on an application, raised by any change inside the aggregate. Its rules span several
    /// rows (a URL and its exposure, a component's product and its placements' software), so two people changing
    /// different rows at once must not both succeed.
    /// </summary>
    internal const string Version = "Version";

    public DbSet<VirtualMachine> VirtualMachines => Set<VirtualMachine>();

    public DbSet<AvailabilityZone> AvailabilityZones => Set<AvailabilityZone>();

    public DbSet<OsCatalogEntry> OsCatalog => Set<OsCatalogEntry>();

    public DbSet<ProductCatalogEntry> ProductCatalog => Set<ProductCatalogEntry>();

    public DbSet<BusinessApplication> Applications => Set<BusinessApplication>();

    public DbSet<Team> Teams => Set<Team>();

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
        Stamp<Team>(NormalizedName, team => team.Name.Normalized);
        Stamp<User>(NormalizedName, user => user.IsVerified ? null : user.Username.Normalized);
        Stamp<BusinessApplication>(NormalizedName, application => application.Name.Normalized);
        Stamp<ApplicationComponent>(NormalizedComponentName, component => component.NormalizedName);
        Stamp<Endpoint>(NormalizedUrl, endpoint => endpoint.Url.Value.ToUpperInvariant());
        StampEndpointScopes();
        RaiseApplicationVersions();
    }

    /// <summary>Copies onto each new or changed endpoint what its two unique indexes need.</summary>
    private void StampEndpointScopes()
    {
        var zones = ChangeTracker.Entries<BusinessApplication>()
            .SelectMany(a => a.Entity.Components.SelectMany(c => c.Endpoints).Select(e => (e.Id, a.Entity.AvailabilityZoneId)))
            .ToDictionary(e => e.Id, e => e.AvailabilityZoneId);
        foreach (var entry in ChangeTracker.Entries<Endpoint>().Where(e => e.State is EntityState.Added or EntityState.Modified))
        {
            entry.Property<AvailabilityZoneId>(EndpointZoneId).CurrentValue = zones[entry.Entity.Id];
            entry.Property<string?>(ExternalUrl).CurrentValue = entry.Entity.Exposure == Exposure.External ? entry.Entity.Url.Value : null;
        }
    }

    /// <summary>Raises the version of every loaded application with a change to itself or to anything it owns.</summary>
    private void RaiseApplicationVersions()
    {
        static bool IsChanged(EntityEntry entry) => entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted;

        // A removed row is no longer reachable from its application, so go by the foreign keys as they were loaded.
        static TKey Owner<TKey>(EntityEntry entry, string key)
        {
            var property = entry.Property(key);
            return (TKey)(entry.State == EntityState.Added ? property.CurrentValue : property.OriginalValue)!;
        }

        var components = ChangeTracker.Entries<ApplicationComponent>().ToDictionary(c => c.Entity.Id, c => Owner<BusinessApplicationId>(c, ApplicationKeys.ApplicationId));
        var changed = ChangeTracker.Entries<ApplicationComponent>().Where(IsChanged).Select(c => components[c.Entity.Id])
            .Concat(ChangeTracker.Entries<Placement>().Where(IsChanged).Select(p => components[Owner<ApplicationComponentId>(p, ApplicationKeys.ComponentId)]))
            .Concat(ChangeTracker.Entries<Endpoint>().Where(IsChanged).Select(e => components[Owner<ApplicationComponentId>(e, ApplicationKeys.ComponentId)]))
            .Concat(ChangeTracker.Entries<ApplicationDependency>().Where(IsChanged).Select(d => Owner<BusinessApplicationId>(d, ApplicationKeys.ApplicationId)))
            .Concat(ChangeTracker.Entries<ReviewReason>().Where(IsChanged).Select(r => Owner<BusinessApplicationId>(r, ApplicationKeys.ApplicationId)))
            .ToHashSet();
        foreach (var application in ChangeTracker.Entries<BusinessApplication>().ToList())
        {
            if (application.State == EntityState.Modified || (application.State == EntityState.Unchanged && changed.Contains(application.Entity.Id)))
            {
                var version = application.Property<long>(Version);
                version.CurrentValue = version.OriginalValue + 1;
            }
        }
    }

    private void Stamp<TEntity>(string property, Func<TEntity, string?> value)
        where TEntity : class
    {
        foreach (var entry in ChangeTracker.Entries<TEntity>())
        {
            if (entry.State is EntityState.Added or EntityState.Modified)
            {
                entry.Property<string?>(property).CurrentValue = value(entry.Entity);
            }
        }
    }
}
