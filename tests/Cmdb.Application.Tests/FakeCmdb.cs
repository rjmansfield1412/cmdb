using Cmdb.Application.Applications;
using Cmdb.Application.Audit;
using Cmdb.Application.Catalog;
using Cmdb.Application.VirtualMachines;
using Cmdb.Application.Zones;
using Cmdb.Domain.Catalog;
using Cmdb.Domain.Audit;
using Cmdb.Domain.Identity;
using Cmdb.Application.Identity;
using Cmdb.Domain.Inventory;
using Microsoft.Extensions.Time.Testing;

namespace Cmdb.Application.Tests;

/// <summary>In-memory repositories, unit of work and signed-in user for testing use cases.</summary>
internal sealed class FakeCmdb : IVirtualMachineRepository, IAvailabilityZoneRepository, IOsCatalogRepository, IProductCatalogRepository, ITeamRepository,
    IApplicationRepository, IApplicationGraphQuery, IUserRepository, IAuditLogRepository, IUnitOfWork, ICurrentUser
{
    public List<User> Users { get; } = [];

    /// <summary>Entries added since the last save.</summary>
    public List<AuditEntry> PendingAudit { get; } = [];

    /// <summary>Entries that were saved.</summary>
    public List<AuditEntry> Audit { get; } = [];

    public int Saves { get; private set; }

    public FakeTimeProvider Clock { get; } = new(new DateTimeOffset(2026, 12, 21, 20, 0, 0, TimeSpan.Zero));

    // The use cases, wired to this fake.
    public AuditRecorder Recorder => new(this, this, Clock);

    public InventoryRulesService InventoryRules => new(this, this, this, this, this, this);

    public CatalogRulesService CatalogRules => new(this, this, this);

    public ApplicationRulesService ApplicationRules => new(this, this, this, this);

    public AffectedApplications Affected => new(this, this, this, this, Clock, Recorder);

    public ZoneService ZoneCases => new(this, InventoryRules, this, Recorder);

    public ProductCatalogService ProductCases => new(this, this, this, CatalogRules, InventoryRules, this, Recorder);

    public TeamCatalogService TeamCases => new(this, CatalogRules, InventoryRules, this, Recorder);

    public OsCatalogService OsCases => new(this, this, CatalogRules, InventoryRules, this, Recorder);

    public VirtualMachineService VmCases => new(this, this, this, this, this, InventoryRules, Affected, this, Recorder);

    public ApplicationReader Reader => new(this, this, this, this, this);

    public ApplicationService ApplicationCases => new(this, this, ApplicationRules, InventoryRules, Reader, Affected, this, Recorder);

    public ApplicationCopyService CopyCases => new(this, this, this, ApplicationRules, Reader, this, Recorder);

    public ApplicationImpactService ImpactCases => new(this, this, this);

    public Task<ApplicationGraph> GetZoneGraphAsync(AvailabilityZoneId zoneId, CancellationToken cancellationToken = default)
    {
        var apps = Applications.Where(a => a.AvailabilityZoneId == zoneId).ToList();
        return Task.FromResult(new ApplicationGraph(
            apps.ToDictionary(a => a.Id, a => a.Name.Value),
            apps.SelectMany(a => a.Dependencies.Select(d => new DependencyEdge(a.Id, d.DependsOnId))).ToList()));
    }

    public UserId? UserId { get; set; } = Cmdb.Domain.Identity.UserId.New();

    public Role Role { get; set; } = Role.Administrator;

    public bool IsVerified { get; set; }

    public void Add(User user) => Users.Add(user);

    public Task<User?> GetByIdAsync(UserId id, CancellationToken cancellationToken = default) => Task.FromResult(Users.SingleOrDefault(u => u.Id == id));

    public Task<User?> GetByUsernameAsync(Username username, CancellationToken cancellationToken = default) => Task.FromResult(Users.SingleOrDefault(u => !u.IsVerified && u.Username == username));

    public Task<User?> GetByExternalIdentityAsync(ExternalIdentity identity, CancellationToken cancellationToken = default) => Task.FromResult(Users.SingleOrDefault(u => u.ExternalIdentity == identity));

    public Task<IReadOnlyList<User>> ListAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<User>>([.. Users]);

    public void Add(AuditEntry entry) => PendingAudit.Add(entry);

    public Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        Saves++;
        Audit.AddRange(PendingAudit);
        PendingAudit.Clear();
        return Task.CompletedTask;
    }

    public List<VirtualMachine> Vms { get; } = [];

    public List<AvailabilityZone> Zones { get; } = [];

    public List<OsCatalogEntry> Os { get; } = [];

    public List<ProductCatalogEntry> Products { get; } = [];

    // Virtual machines
    public Task<VirtualMachine?> GetByIdAsync(VirtualMachineId id, CancellationToken cancellationToken = default) => Task.FromResult(Vms.SingleOrDefault(v => v.Id == id));

    public Task<VirtualMachine?> GetByNameAsync(MachineName name, CancellationToken cancellationToken = default) => Task.FromResult(Vms.SingleOrDefault(v => v.Name == name));

    public Task<int> CountInAvailabilityZoneAsync(AvailabilityZoneId zoneId, CancellationToken cancellationToken = default) => Task.FromResult(Vms.Count(v => v.AvailabilityZoneId == zoneId));

    public Task<int> CountRunningOsAsync(OsCatalogEntryId osId, CancellationToken cancellationToken = default) => Task.FromResult(Vms.Count(v => v.OperatingSystemId == osId));

    public Task<int> CountWithProductAsync(ProductCatalogEntryId productId, CancellationToken cancellationToken = default) => Task.FromResult(Vms.Count(v => v.ReferencedProducts.Contains(productId)));

    public void Add(VirtualMachine virtualMachine) => Vms.Add(virtualMachine);

    public void Remove(VirtualMachine virtualMachine) => Vms.Remove(virtualMachine);

    // Zones
    public Task<AvailabilityZone?> GetByIdAsync(AvailabilityZoneId id, CancellationToken cancellationToken = default) => Task.FromResult(Zones.SingleOrDefault(z => z.Id == id));

    public Task<AvailabilityZone?> GetByNameAsync(AvailabilityZoneName name, CancellationToken cancellationToken = default) => Task.FromResult(Zones.SingleOrDefault(z => z.Name == name));

    Task<IReadOnlyList<AvailabilityZone>> IAvailabilityZoneRepository.ListAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<AvailabilityZone>>(Zones);

    public void Add(AvailabilityZone zone) => Zones.Add(zone);

    public void Remove(AvailabilityZone zone) => Zones.Remove(zone);

    // OS catalogue
    public Task<OsCatalogEntry?> GetByIdAsync(OsCatalogEntryId id, CancellationToken cancellationToken = default) => Task.FromResult(Os.SingleOrDefault(o => o.Id == id));

    public Task<OsCatalogEntry?> GetByKeyAsync(OsReleaseDetails details, CancellationToken cancellationToken = default) =>
        Task.FromResult(Os.SingleOrDefault(o => o.UniqueKey == OsCatalogEntry.KeyFor(details)));

    Task<IReadOnlyList<OsCatalogEntry>> IOsCatalogRepository.ListAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<OsCatalogEntry>>(Os);

    public void Add(OsCatalogEntry entry) => Os.Add(entry);

    public void Remove(OsCatalogEntry entry) => Os.Remove(entry);

    // Product catalogue
    public Task<ProductCatalogEntry?> GetByIdAsync(ProductCatalogEntryId id, CancellationToken cancellationToken = default) => Task.FromResult(Products.SingleOrDefault(p => p.Id == id));

    public Task<ProductCatalogEntry?> GetByKeyAsync(ProductDetails details, CancellationToken cancellationToken = default) =>
        Task.FromResult(Products.SingleOrDefault(p => p.UniqueKey == ProductCatalogEntry.KeyFor(details)));

    public Task<IReadOnlyList<ProductCatalogEntryId>> FindMissingAsync(IReadOnlyCollection<ProductCatalogEntryId> ids, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<ProductCatalogEntryId>>(ids.Where(id => Products.All(p => p.Id != id)).ToList());

    Task<IReadOnlyList<ProductCatalogEntry>> IProductCatalogRepository.ListAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<ProductCatalogEntry>>(Products);

    public void Add(ProductCatalogEntry entry) => Products.Add(entry);

    public void Remove(ProductCatalogEntry entry) => Products.Remove(entry);

    // Applications
    public List<BusinessApplication> Applications { get; } = [];

    public Task<BusinessApplication?> GetByIdAsync(BusinessApplicationId id, CancellationToken cancellationToken = default) => Task.FromResult(Applications.SingleOrDefault(a => a.Id == id));

    public Task<BusinessApplication?> GetByNameAsync(AvailabilityZoneId zoneId, ApplicationName name, CancellationToken cancellationToken = default) =>
        Task.FromResult(Applications.SingleOrDefault(a => a.AvailabilityZoneId == zoneId && a.Name == name));

    public Task<IReadOnlyList<BusinessApplication>> ListPlacedOnAsync(VirtualMachineId virtualMachineId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<BusinessApplication>>(Applications.Where(a => a.Components.Any(c => c.Placements.Any(p => p.VirtualMachineId == virtualMachineId))).ToList());

    public Task<IReadOnlyList<BusinessApplication>> ListDependingOnAsync(BusinessApplicationId id, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<BusinessApplication>>(Applications.Where(a => a.Dependencies.Any(d => d.DependsOnId == id)).ToList());

    public Task<IReadOnlyList<UrlUse>> ListUsesOfUrlAsync(EndpointUrl url, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<UrlUse>>(
            (from a in Applications
             from c in a.Components
             from e in c.Endpoints
             where e.Url == url
             select new UrlUse(e.Id, a.Name, a.AvailabilityZoneId, e.Exposure)).ToList());

    Task<int> IApplicationRepository.CountInAvailabilityZoneAsync(AvailabilityZoneId zoneId, CancellationToken cancellationToken) => Task.FromResult(Applications.Count(a => a.AvailabilityZoneId == zoneId));

    Task<int> IApplicationRepository.CountWithProductAsync(ProductCatalogEntryId productId, CancellationToken cancellationToken) => Task.FromResult(Applications.Count(a => a.Components.Any(c => c.ProductId == productId)));

    public void Add(BusinessApplication application) => Applications.Add(application);

    public void Remove(BusinessApplication application) => Applications.Remove(application);

    // Teams
    public List<Team> Teams { get; } = [];

    public Task<Team?> GetByIdAsync(TeamId id, CancellationToken cancellationToken = default) => Task.FromResult(Teams.SingleOrDefault(t => t.Id == id));

    public Task<Team?> GetByNameAsync(TeamName name, CancellationToken cancellationToken = default) => Task.FromResult(Teams.SingleOrDefault(t => t.Name == name));

    Task<IReadOnlyList<Team>> ITeamRepository.ListAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<Team>>(Teams);

    public void Add(Team team) => Teams.Add(team);

    public void Remove(Team team) => Teams.Remove(team);

    Task<int> IVirtualMachineRepository.CountOwnedByAsync(TeamId teamId, CancellationToken cancellationToken) => Task.FromResult(Vms.Count(v => v.OwnerId == teamId));

    Task<int> IApplicationRepository.CountOwnedByAsync(TeamId teamId, CancellationToken cancellationToken) => Task.FromResult(Applications.Count(a => a.OwnerId == teamId));

    // Additions to the VM and zone repositories
    public Task<IReadOnlyList<VirtualMachine>> ListByIdsAsync(IReadOnlyCollection<VirtualMachineId> ids, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<VirtualMachine>>(Vms.Where(v => ids.Contains(v.Id)).ToList());

    public Task<AvailabilityZone?> GetByExternalDomainAsync(ExternalDomain domain, CancellationToken cancellationToken = default) =>
        Task.FromResult(Zones.SingleOrDefault(z => z.ExternalDomain == domain));
}
