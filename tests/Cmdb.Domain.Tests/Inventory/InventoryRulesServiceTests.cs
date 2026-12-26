using Cmdb.Domain.Catalog;
using Cmdb.Domain.Common;
using Cmdb.Domain.Inventory;
using static Cmdb.Domain.Tests.TestData;

namespace Cmdb.Domain.Tests.Inventory;

public class InventoryRulesServiceTests
{
    private readonly FakeRepositories _db = new();

    private InventoryRulesService Rules => new(_db, _db, _db, _db, _db, _db);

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

        await Assert.ThrowsAsync<DomainConflictException>(() => Rules.EnsureMachineNameIsAvailableAsync(MachineName.Create("WEB-01"), null));
        await Rules.EnsureMachineNameIsAvailableAsync(MachineName.Create("WEB-01"), existing.Id);
        await Rules.EnsureMachineNameIsAvailableAsync(MachineName.Create("web-02"), null);
    }

    [Fact]
    public async Task Zone_name_used_by_another_zone_is_rejected()
    {
        var (zone, _, _) = SeedCatalog();

        await Assert.ThrowsAsync<DomainConflictException>(() => Rules.EnsureZoneNameIsAvailableAsync(AvailabilityZoneName.Create("uk south"), null));
        await Rules.EnsureZoneNameIsAvailableAsync(AvailabilityZoneName.Create("uk south"), zone.Id);
    }

    [Fact]
    public async Task Vm_references_must_exist()
    {
        var (zone, os, iis) = SeedCatalog();
        var vm = NewVm(zone: zone.Id, os: os.Id);
        vm.InstallSoftware(new SoftwareInstallation(iis.Id, SoftwareVersion.Create("10.0"), null));

        await Rules.EnsureReferencesExistAsync(vm);

        await Assert.ThrowsAsync<DomainException>(() => Rules.EnsureReferencesExistAsync(NewVm(zone: AvailabilityZoneId.New(), os: os.Id)));
        await Assert.ThrowsAsync<DomainException>(() => Rules.EnsureReferencesExistAsync(NewVm(zone: zone.Id, os: OsCatalogEntryId.New())));

        vm.InstallSoftware(new SoftwareInstallation(ProductCatalogEntryId.New(), SoftwareVersion.Create("1.0"), null));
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
        vm.InstallSoftware(new SoftwareInstallation(iis.Id, SoftwareVersion.Create("10.0"), null));
        _db.Vms.Add(vm);

        var zoneEx = await Assert.ThrowsAsync<DomainConflictException>(() => Rules.EnsureZoneCanBeDeletedAsync(zone.Id));
        Assert.Contains("1 virtual machine", zoneEx.Message, StringComparison.Ordinal);
        await Assert.ThrowsAsync<DomainConflictException>(() => Rules.EnsureOsEntryCanBeDeletedAsync(os.Id));
        await Assert.ThrowsAsync<DomainConflictException>(() => Rules.EnsureProductCanBeDeletedAsync(iis.Id));
    }

    [Fact]
    public async Task Zones_and_products_used_only_by_applications_cannot_be_deleted()
    {
        var (zone, _, iis) = SeedCatalog();
        var app = BusinessApplication.Create(ApplicationName.Create("DTA"), zone.Id, null, null);
        _db.Applications.Add(app);

        var zoneEx = await Assert.ThrowsAsync<DomainConflictException>(() => Rules.EnsureZoneCanBeDeletedAsync(zone.Id));
        Assert.Contains("1 application.", zoneEx.Message, StringComparison.Ordinal);
        await Rules.EnsureProductCanBeDeletedAsync(iis.Id);

        app.AddComponent("Web", ComponentType.Web, iis.Id);
        await Assert.ThrowsAsync<DomainConflictException>(() => Rules.EnsureProductCanBeDeletedAsync(iis.Id));
    }

    [Fact]
    public async Task An_owner_must_be_a_team_that_exists()
    {
        var team = Team.Create(TeamName.Create("Payments"), null);
        _db.Teams.Add(team);

        await Rules.EnsureOwnerExistsAsync(null);
        await Rules.EnsureOwnerExistsAsync(team.Id);
        await Assert.ThrowsAsync<DomainException>(() => Rules.EnsureOwnerExistsAsync(TeamId.New()));
    }

    [Fact]
    public async Task A_team_that_owns_something_cannot_be_deleted_and_the_message_says_what()
    {
        var (zone, _, _) = SeedCatalog();
        var team = Team.Create(TeamName.Create("Payments"), null);
        await Rules.EnsureTeamCanBeDeletedAsync(team.Id);

        var app = BusinessApplication.Create(ApplicationName.Create("DTA"), zone.Id, team.Id, null);
        _db.Applications.Add(app);
        var one = await Assert.ThrowsAsync<DomainConflictException>(() => Rules.EnsureTeamCanBeDeletedAsync(team.Id));
        Assert.Contains("owns 1 application.", one.Message, StringComparison.Ordinal);

        _db.Vms.AddRange([NewVm("a", owner: team.Id), NewVm("b", owner: team.Id), NewVm("c")]);
        var both = await Assert.ThrowsAsync<DomainConflictException>(() => Rules.EnsureTeamCanBeDeletedAsync(team.Id));
        Assert.Contains("owns 2 virtual machines and 1 application.", both.Message, StringComparison.Ordinal);

        _db.Applications.Clear();
        var vms = await Assert.ThrowsAsync<DomainConflictException>(() => Rules.EnsureTeamCanBeDeletedAsync(team.Id));
        Assert.Contains("owns 2 virtual machines.", vms.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_external_domain_belongs_to_one_zone()
    {
        var (zone, _, _) = SeedCatalog();
        zone.SetExternalDomain(ExternalDomain.Create("eu.example.com"));

        await Assert.ThrowsAsync<DomainConflictException>(() => Rules.EnsureExternalDomainIsAvailableAsync(ExternalDomain.Create("EU.example.com"), AvailabilityZoneId.New()));
        await Rules.EnsureExternalDomainIsAvailableAsync(ExternalDomain.Create("eu.example.com"), zone.Id);
        zone.SetExternalDomain(null);
        Assert.Null(zone.ExternalDomain);
    }
}
