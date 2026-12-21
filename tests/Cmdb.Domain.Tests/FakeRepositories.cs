using Cmdb.Domain.Catalog;
using Cmdb.Domain.Inventory;

namespace Cmdb.Domain.Tests;

/// <summary>In-memory repositories for testing domain services.</summary>
internal sealed class FakeRepositories : IVirtualMachineRepository, IAvailabilityZoneRepository, IOsCatalogRepository, IProductCatalogRepository
{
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
}
