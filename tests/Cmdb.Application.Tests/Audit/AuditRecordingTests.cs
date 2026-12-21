using Cmdb.Application.Audit;
using Cmdb.Application.Catalog;
using Cmdb.Application.VirtualMachines;
using Cmdb.Application.Zones;
using Cmdb.Domain.Audit;
using Cmdb.Domain.Catalog;
using Cmdb.Domain.Common;
using Cmdb.Domain.Inventory;
using Microsoft.Extensions.Time.Testing;

namespace Cmdb.Application.Tests.Audit;

/// <summary>Every use case that changes something records exactly one audit entry in the same save; a failed change records none.</summary>
public class AuditRecordingTests
{
    private readonly FakeCmdb _db = new();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 21, 20, 0, 0, TimeSpan.Zero));

    private AuditRecorder Recorder => new(_db, _db, _clock);

    private ZoneService Zones => new(_db, new InventoryRulesService(_db, _db, _db, _db), _db, Recorder);

    private ProductCatalogService Products => new(_db, new CatalogRulesService(_db, _db), new InventoryRulesService(_db, _db, _db, _db), _db, Recorder);

    private OsCatalogService Os => new(_db, new CatalogRulesService(_db, _db), new InventoryRulesService(_db, _db, _db, _db), _db, Recorder);

    private VirtualMachineService Vms => new(_db, _db, _db, _db, new InventoryRulesService(_db, _db, _db, _db), _db, Recorder);

    private AuditEntry Last => _db.Audit[^1];

    [Fact]
    public async Task Zone_changes_are_recorded()
    {
        var zone = await Zones.CreateAsync(new ZoneInput("UK South", null));
        Assert.Equal((AuditAction.Created, AuditItemType.AvailabilityZone, zone.Id, "UK South", _db.UserId!.Value), (Last.Action, Last.ItemType, Last.ItemId, Last.ItemName, Last.UserId));

        await Zones.UpdateAsync(zone.Id, new ZoneInput("UK West", "Moved"));
        Assert.Equal((AuditAction.Updated, "UK West"), (Last.Action, Last.ItemName));

        await Zones.DeleteAsync(zone.Id);
        Assert.Equal((AuditAction.Deleted, "UK West"), (Last.Action, Last.ItemName));
        Assert.Equal(3, _db.Audit.Count);
        Assert.Equal(3, _db.Saves);
    }

    [Fact]
    public async Task A_failed_change_records_nothing()
    {
        await Zones.CreateAsync(new ZoneInput("UK South", null));

        await Assert.ThrowsAsync<DomainConflictException>(() => Zones.CreateAsync(new ZoneInput("uk south", null)));

        Assert.Single(_db.Audit);
        Assert.Empty(_db.PendingAudit);
    }

    [Fact]
    public async Task Catalogue_changes_are_recorded_with_display_names()
    {
        var os = await Os.CreateAsync(new OsEntryInput(OsFamily.Linux, "Red Hat", "RHEL", "Server", "9", "4", null));
        Assert.Equal((AuditItemType.OsCatalogEntry, "RHEL Server 9.4"), (Last.ItemType, Last.ItemName));

        var redis = await Products.CreateAsync(new ProductInput("Redis Ltd", "Redis", ProductType.Database));
        Assert.Equal((AuditItemType.ProductCatalogEntry, "Redis"), (Last.ItemType, Last.ItemName));

        await Products.DeleteAsync(redis.Id);
        await Os.DeleteAsync(os.Id);
        Assert.Equal(4, _db.Audit.Count);
    }

    [Fact]
    public async Task Vm_and_software_changes_carry_the_vm_id()
    {
        var zone = await Zones.CreateAsync(new ZoneInput("UK South", null));
        var os = await Os.CreateAsync(new OsEntryInput(OsFamily.Linux, "Red Hat", "RHEL", null, "9", null, null));
        var redis = await Products.CreateAsync(new ProductInput(null, "Redis", ProductType.Database));

        var vm = await Vms.RegisterAsync(new RegisterVmInput("cache-01", zone.Id, DeploymentEnvironment.Production, os.Id, null, null, null));
        Assert.Equal((AuditAction.Created, AuditItemType.VirtualMachine, vm.Id, "cache-01", (Guid?)vm.Id), (Last.Action, Last.ItemType, Last.ItemId, Last.ItemName, Last.VirtualMachineId));

        await Vms.RenameAsync(vm.Id, new RenameVmInput("cache-02"));
        Assert.Equal(("cache-02", "Renamed"), (Last.ItemName, Last.Summary));

        var (softwareId, _) = await Vms.InstallSoftwareAsync(vm.Id, new InstallSoftwareInput(redis.Id, "7.2.4", null));
        Assert.Equal((AuditAction.Created, AuditItemType.InstalledSoftware, softwareId, "Redis 7.2.4", (Guid?)vm.Id, "Installed Redis 7.2.4"),
            (Last.Action, Last.ItemType, Last.ItemId, Last.ItemName, Last.VirtualMachineId, Last.Summary));

        await Vms.UpdateSoftwareAsync(vm.Id, softwareId, new UpdateSoftwareInput("7.4.0", null));
        Assert.Equal((AuditAction.Updated, "Redis 7.4.0"), (Last.Action, Last.ItemName));

        await Vms.UninstallSoftwareAsync(vm.Id, softwareId);
        Assert.Equal((AuditAction.Deleted, "Uninstalled Redis 7.4.0"), (Last.Action, Last.Summary));

        await Vms.MoveToZoneAsync(vm.Id, new MoveVmInput(zone.Id));
        await Vms.ChangeEnvironmentAsync(vm.Id, new ChangeEnvironmentInput(DeploymentEnvironment.Test));
        await Vms.ChangeOperatingSystemAsync(vm.Id, new ChangeOperatingSystemInput(os.Id, "5.14"));
        await Vms.UpdateDetailsAsync(vm.Id, new UpdateVmDetailsInput("Cache team", null));
        await Vms.DeleteAsync(vm.Id);
        Assert.Equal((AuditAction.Deleted, "cache-02"), (Last.Action, Last.ItemName));

        var vmEntries = _db.Audit.Where(e => e.VirtualMachineId == vm.Id).ToList();
        Assert.Equal(10, vmEntries.Count);
        Assert.All(_db.Audit, e => Assert.Equal(_db.UserId, e.UserId));
    }

    [Fact]
    public async Task Changing_without_a_signed_in_user_is_a_programming_error()
    {
        _db.UserId = null;

        await Assert.ThrowsAsync<InvalidOperationException>(() => Zones.CreateAsync(new ZoneInput("UK South", null)));
        Assert.Equal(0, _db.Saves);
    }

    [Fact]
    public async Task The_longest_valid_names_can_be_recorded()
    {
        static string Long(int length, char c) => new(c, length);
        var os = await Os.CreateAsync(new OsEntryInput(
            OsFamily.Linux,
            Long(OsCatalogEntry.VendorMaxLength, 'v'),
            Long(OsCatalogEntry.NameMaxLength, 'n'),
            Long(OsCatalogEntry.EditionMaxLength, 'e'),
            Long(OsCatalogEntry.VersionMaxLength, '9'),
            Long(OsCatalogEntry.VersionMaxLength, '8'),
            null));
        await Os.UpdateAsync(os.Id, new OsEntryInput(
            OsFamily.Linux,
            Long(OsCatalogEntry.VendorMaxLength, 'v'),
            Long(OsCatalogEntry.NameMaxLength, 'm'),
            Long(OsCatalogEntry.EditionMaxLength, 'e'),
            Long(OsCatalogEntry.VersionMaxLength, '9'),
            Long(OsCatalogEntry.VersionMaxLength, '8'),
            null));
        var product = await Products.CreateAsync(new ProductInput(Long(ProductCatalogEntry.VendorMaxLength, 'v'), Long(ProductCatalogEntry.NameMaxLength, 'p'), ProductType.Other));
        var zone = await Zones.CreateAsync(new ZoneInput(Long(AvailabilityZoneName.MaxLength, 'z'), null));
        var vm = await Vms.RegisterAsync(new RegisterVmInput(Long(MachineName.MaxLength, 'h'), zone.Id, DeploymentEnvironment.Test, os.Id, null, null, null));

        var (softwareId, _) = await Vms.InstallSoftwareAsync(vm.Id, new InstallSoftwareInput(product.Id, Long(ComponentVersion.MaxLength, '1'), null));
        await Vms.UpdateSoftwareAsync(vm.Id, softwareId, new UpdateSoftwareInput(Long(ComponentVersion.MaxLength, '2'), null));
        await Vms.UninstallSoftwareAsync(vm.Id, softwareId);
        await Vms.DeleteAsync(vm.Id);
        await Os.DeleteAsync(os.Id);

        Assert.Equal(10, _db.Audit.Count);
        Assert.Contains(_db.Audit, e => e.ItemName.Length == (OsCatalogEntry.NameMaxLength + OsCatalogEntry.EditionMaxLength + (2 * OsCatalogEntry.VersionMaxLength) + 3));
    }
}
