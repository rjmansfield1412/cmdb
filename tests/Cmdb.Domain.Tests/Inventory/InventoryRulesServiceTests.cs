using Cmdb.Domain.Catalog;
using Cmdb.Domain.Common;
using Cmdb.Domain.Inventory;
using static Cmdb.Domain.Tests.TestData;

namespace Cmdb.Domain.Tests.Inventory;

public class InventoryRulesServiceTests
{
    private readonly Fakes _db = new();

    private InventoryRulesService Rules => new(_db, _db, _db, _db);

    private (AvailabilityZone Zone, OsCatalogEntry Os, ProductCatalogEntry Iis) SeedCatalog()
    {
        var zone = AvailabilityZone.Create(AvailabilityZoneName.Create("UK South"), null);
        var os = OsCatalogEntry.Create(Windows2022());
        var iis = ProductCatalogEntry.Create(TestData.Iis());
        _db.Zones.Add(zone);
        _db.Os.Add(os);
        _db.Products.Add(iis);
        return (zone, os, iis);
    }

    [Fact]
    public async Task Machine_name_used_by_another_vm_is_rejected()
    {
        var existing = NewVm("web-01");
        _db.Vms.Add(existing);

        await Assert.ThrowsAsync<DomainException>(() => Rules.EnsureMachineNameIsAvailableAsync(MachineName.Create("WEB-01"), null));
        await Rules.EnsureMachineNameIsAvailableAsync(MachineName.Create("WEB-01"), existing.Id);
        await Rules.EnsureMachineNameIsAvailableAsync(MachineName.Create("web-02"), null);
    }

    [Fact]
    public async Task Zone_name_used_by_another_zone_is_rejected()
    {
        var (zone, _, _) = SeedCatalog();

        await Assert.ThrowsAsync<DomainException>(() => Rules.EnsureZoneNameIsAvailableAsync(AvailabilityZoneName.Create("uk south"), null));
        await Rules.EnsureZoneNameIsAvailableAsync(AvailabilityZoneName.Create("uk south"), zone.Id);
    }

    [Fact]
    public async Task Duplicate_catalogue_entries_are_rejected()
    {
        var (_, os, iis) = SeedCatalog();

        await Assert.ThrowsAsync<DomainException>(() => Rules.EnsureOsEntryIsUniqueAsync(Windows2022() with { Name = "WINDOWS SERVER 2022" }, null));
        await Rules.EnsureOsEntryIsUniqueAsync(Windows2022(), os.Id);
        await Rules.EnsureOsEntryIsUniqueAsync(Windows2022("Standard"), null);

        await Assert.ThrowsAsync<DomainException>(() => Rules.EnsureProductIsUniqueAsync(new ProductDetails("microsoft", "iis", ProductType.Middleware), null));
        await Rules.EnsureProductIsUniqueAsync(TestData.Iis(), iis.Id);
    }

    [Fact]
    public async Task Vm_references_must_exist()
    {
        var (zone, os, iis) = SeedCatalog();
        var vm = NewVm(zone: zone.Id, os: os.Id);
        vm.InstallSoftware(new SoftwareInstallation(iis.Id, ComponentVersion.Create("10.0"), null));

        await Rules.EnsureReferencesExistAsync(vm);

        await Assert.ThrowsAsync<DomainException>(() => Rules.EnsureReferencesExistAsync(NewVm(zone: AvailabilityZoneId.New(), os: os.Id)));
        await Assert.ThrowsAsync<DomainException>(() => Rules.EnsureReferencesExistAsync(NewVm(zone: zone.Id, os: OsCatalogEntryId.New())));

        vm.InstallSoftware(new SoftwareInstallation(ProductCatalogEntryId.New(), ComponentVersion.Create("1.0"), null));
        var ex = await Assert.ThrowsAsync<DomainException>(() => Rules.EnsureReferencesExistAsync(vm));
        Assert.Contains("product", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Things_in_use_cannot_be_deleted()
    {
        var (zone, os, iis) = SeedCatalog();

        await Rules.EnsureZoneCanBeDeletedAsync(zone.Id);
        await Rules.EnsureOsEntryCanBeDeletedAsync(os.Id);
        await Rules.EnsureProductCanBeDeletedAsync(iis.Id);

        var vm = NewVm(zone: zone.Id, os: os.Id);
        vm.InstallSoftware(new SoftwareInstallation(iis.Id, ComponentVersion.Create("10.0"), null));
        _db.Vms.Add(vm);

        var zoneEx = await Assert.ThrowsAsync<DomainException>(() => Rules.EnsureZoneCanBeDeletedAsync(zone.Id));
        Assert.Contains("1 virtual machine", zoneEx.Message, StringComparison.Ordinal);
        await Assert.ThrowsAsync<DomainException>(() => Rules.EnsureOsEntryCanBeDeletedAsync(os.Id));
        await Assert.ThrowsAsync<DomainException>(() => Rules.EnsureProductCanBeDeletedAsync(iis.Id));
    }

    private sealed class Fakes : IVirtualMachineRepository, IAvailabilityZoneRepository, IOsCatalogRepository, IProductCatalogRepository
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
}
