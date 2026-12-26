using Cmdb.Domain.Catalog;
using Cmdb.Domain.Common;
using Cmdb.Domain.Inventory;
using Cmdb.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Cmdb.Infrastructure.Tests;

public sealed class RepositoryTests : IDisposable
{
    private readonly SqliteTestDatabase _database = new();

    public void Dispose() => _database.Dispose();

    private static OsReleaseDetails Windows2022(string edition = "Datacenter") =>
        new(OsFamily.Windows, "Microsoft", "Windows Server 2022", edition, "10", "0", new DateOnly(2031, 10, 14));

    private static SoftwareInstallation Install(ProductCatalogEntryId product, string version, string? path = null) =>
        new(product, SoftwareVersion.Create(version), path);

    private async Task<T> SaveAsync<T>(Func<Persistence.CmdbDbContext, T> create)
    {
        await using var db = _database.NewContext();
        var entity = create(db);
        await db.SaveChangesAsync();
        return entity;
    }

    private Task<AvailabilityZone> SaveZoneAsync(string? name = null) => SaveAsync(db =>
    {
        var zone = AvailabilityZone.Create(AvailabilityZoneName.Create(name ?? $"zone-{Guid.NewGuid():N}"), "Test zone");
        new AvailabilityZoneRepository(db).Add(zone);
        return zone;
    });

    private Task<OsCatalogEntry> SaveOsAsync(OsReleaseDetails? details = null) => SaveAsync(db =>
    {
        var os = OsCatalogEntry.Create(details ?? Windows2022($"Edition {Guid.NewGuid():N}"));
        new OsCatalogRepository(db).Add(os);
        return os;
    });

    private Task<ProductCatalogEntry> SaveProductAsync(string name, string? vendor = "Microsoft", ProductType type = ProductType.Middleware) => SaveAsync(db =>
    {
        var product = ProductCatalogEntry.Create(new ProductDetails(vendor, name, type));
        new ProductCatalogRepository(db).Add(product);
        return product;
    });

    private Task<Team> SaveTeamAsync(string name) => SaveAsync(db =>
    {
        var team = Team.Create(TeamName.Create(name), "A team");
        new TeamRepository(db).Add(team);
        return team;
    });

    private async Task<VirtualMachine> SaveVmAsync(
        string name,
        AvailabilityZoneId? zone = null,
        OsCatalogEntryId? os = null,
        Action<VirtualMachine>? configure = null,
        TeamId? owner = null)
    {
        var zoneId = zone ?? (await SaveZoneAsync()).Id;
        var osId = os ?? (await SaveOsAsync()).Id;
        return await SaveAsync(db =>
        {
            var vm = VirtualMachine.Register(MachineName.Create(name), zoneId, DeploymentEnvironment.Production, osId, "20348.2849", owner, "Web server");
            configure?.Invoke(vm);
            new VirtualMachineRepository(db).Add(vm);
            return vm;
        });
    }

    [Fact]
    public async Task Virtual_machine_round_trips_with_os_and_installed_software()
    {
        var zone = await SaveZoneAsync("UK South");
        var os = await SaveOsAsync(Windows2022());
        var iis = await SaveProductAsync("IIS");
        var team = await SaveTeamAsync("Platform");
        var saved = await SaveVmAsync("web-01", zone.Id, os.Id, vm => vm.InstallSoftware(Install(iis.Id, "10.0", @"C:\inetpub")), team.Id);

        await using var db = _database.NewContext();
        var loaded = await new VirtualMachineRepository(db).GetByIdAsync(saved.Id);

        Assert.NotNull(loaded);
        Assert.Equal("web-01", loaded.Name.Value);
        Assert.Equal(zone.Id, loaded.AvailabilityZoneId);
        Assert.Equal(DeploymentEnvironment.Production, loaded.Environment);
        Assert.Equal((os.Id, "20348.2849"), (loaded.OperatingSystemId, loaded.OperatingSystemBuild));
        Assert.Equal(((TeamId?)team.Id, "Web server"), (loaded.OwnerId, loaded.Description));
        var installed = Assert.Single(loaded.InstalledSoftware);
        Assert.Equal((iis.Id, "10.0", @"C:\inetpub"), (installed.ProductId, installed.Version.Value, installed.InstallPath));
    }

    [Fact]
    public async Task Teams_round_trip_and_are_found_by_name_ignoring_case()
    {
        var saved = await SaveTeamAsync("équipe réseau");
        await SaveTeamAsync("Alpha");

        await using (var db = _database.NewContext())
        {
            var team = (await new TeamRepository(db).GetByNameAsync(TeamName.Create("ÉQUIPE RÉSEAU")))!;
            Assert.Equal((saved.Id, "équipe réseau", "A team"), (team.Id, team.Name.Value, team.Description));
            team.Rename(TeamName.Create("Équipe Réseau")); // only the case changes
            await db.SaveChangesAsync();
        }

        await using var read = _database.NewContext();
        Assert.Equal(["Alpha", "Équipe Réseau"], (await new TeamRepository(read).ListAsync()).Select(t => t.Name.Value));
    }

    [Fact]
    public async Task Two_teams_cannot_share_a_name()
    {
        await SaveTeamAsync("Payments");
        await Assert.ThrowsAsync<DbUpdateException>(() => SaveTeamAsync("PAYMENTS"));
    }

    [Fact]
    public async Task A_team_that_owns_a_vm_cannot_be_deleted_and_vms_are_counted()
    {
        var team = await SaveTeamAsync("Payments");
        await SaveVmAsync("web-01", owner: team.Id);
        await SaveVmAsync("web-02");

        await using var db = _database.NewContext();
        Assert.Equal(1, await new VirtualMachineRepository(db).CountOwnedByAsync(team.Id));
        db.Remove(await db.Teams.SingleAsync());
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task A_team_that_owns_an_application_cannot_be_deleted_and_applications_are_counted()
    {
        var team = await SaveTeamAsync("Payments");
        var zone = await SaveZoneAsync();
        await SaveAsync(db => db.Add(BusinessApplication.Create(ApplicationName.Create("DTA"), zone.Id, team.Id, null)).Entity);

        await using var db = _database.NewContext();
        Assert.Equal(1, await new ApplicationRepository(db).CountOwnedByAsync(team.Id));
        db.Remove(await db.Teams.SingleAsync());
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task A_vm_cannot_be_owned_by_a_team_that_does_not_exist() =>
        await Assert.ThrowsAsync<DbUpdateException>(() => SaveVmAsync("web-01", owner: TeamId.New()));

    [Fact]
    public async Task An_application_cannot_be_owned_by_a_team_that_does_not_exist()
    {
        var zone = await SaveZoneAsync();
        await Assert.ThrowsAsync<DbUpdateException>(() =>
            SaveAsync(db => db.Add(BusinessApplication.Create(ApplicationName.Create("DTA"), zone.Id, TeamId.New(), null)).Entity));
    }

    [Fact]
    public async Task Changes_to_a_loaded_vm_are_saved()
    {
        var tomcat = await SaveProductAsync("Tomcat", "Apache");
        var java = await SaveProductAsync("Java", "Oracle", ProductType.Runtime);
        var newOs = await SaveOsAsync();
        var saved = await SaveVmAsync("app-01", configure: vm => vm.InstallSoftware(Install(tomcat.Id, "9.0")));
        var tomcatInstall = saved.InstalledSoftware.Single().Id;

        await using (var db = _database.NewContext())
        {
            var vm = (await new VirtualMachineRepository(db).GetByIdAsync(saved.Id))!;
            vm.Rename(MachineName.Create("app-02"));
            vm.ChangeEnvironment(DeploymentEnvironment.Test);
            vm.ChangeOperatingSystem(newOs.Id, "20348.3000");
            vm.UpdateSoftware(tomcatInstall, SoftwareVersion.Create("10.1"), null);
            vm.InstallSoftware(Install(java.Id, "21"));
            await db.SaveChangesAsync();
        }

        await using (var db = _database.NewContext())
        {
            var vm = (await new VirtualMachineRepository(db).GetByIdAsync(saved.Id))!;
            Assert.Equal("app-02", vm.Name.Value);
            Assert.Equal(DeploymentEnvironment.Test, vm.Environment);
            Assert.Equal((newOs.Id, "20348.3000"), (vm.OperatingSystemId, vm.OperatingSystemBuild));
            Assert.Equal("10.1", vm.InstalledSoftware.Single(s => s.Id == tomcatInstall).Version.Value);
            Assert.Contains(vm.InstalledSoftware, s => s.ProductId == java.Id);

            vm.UninstallSoftware(tomcatInstall);
            await db.SaveChangesAsync();
        }

        await using (var db = _database.NewContext())
        {
            Assert.Equal(1, await db.Set<InstalledSoftware>().CountAsync());
        }
    }

    [Fact]
    public async Task Case_only_changes_to_names_and_versions_are_saved()
    {
        var zone = await SaveZoneAsync("uk south");
        var sql = await SaveProductAsync("SQL Server", type: ProductType.Database);
        var saved = await SaveVmAsync("web-01", zone.Id, configure: vm => vm.InstallSoftware(Install(sql.Id, "2019 cu12")));
        var install = saved.InstalledSoftware.Single().Id;

        await using (var db = _database.NewContext())
        {
            var vm = (await new VirtualMachineRepository(db).GetByIdAsync(saved.Id))!;
            vm.Rename(MachineName.Create("WEB-01"));
            vm.UpdateSoftware(install, SoftwareVersion.Create("2019 CU12"), null);
            (await new AvailabilityZoneRepository(db).GetByIdAsync(zone.Id))!.Rename(AvailabilityZoneName.Create("UK South"));
            await db.SaveChangesAsync();
        }

        await using (var db = _database.NewContext())
        {
            var vm = (await new VirtualMachineRepository(db).GetByIdAsync(saved.Id))!;
            Assert.Equal("WEB-01", vm.Name.Value);
            Assert.Equal("2019 CU12", vm.InstalledSoftware.Single().Version.Value);
            Assert.Equal("UK South", (await new AvailabilityZoneRepository(db).GetByIdAsync(zone.Id))!.Name.Value);
        }
    }

    [Fact]
    public async Task Removing_a_vm_removes_its_installed_software()
    {
        var sql = await SaveProductAsync("SQL Server", type: ProductType.Database);
        var saved = await SaveVmAsync("db-01", configure: vm => vm.InstallSoftware(Install(sql.Id, "2022")));

        await using (var db = _database.NewContext())
        {
            var repository = new VirtualMachineRepository(db);
            repository.Remove((await repository.GetByIdAsync(saved.Id))!);
            await db.SaveChangesAsync();
        }

        await using (var db = _database.NewContext())
        {
            Assert.Equal(0, await db.VirtualMachines.CountAsync());
            Assert.Equal(0, await db.Set<InstalledSoftware>().CountAsync());
        }
    }

    [Fact]
    public async Task Vm_is_found_by_name_ignoring_case()
    {
        var saved = await SaveVmAsync("Web-01");

        await using var db = _database.NewContext();
        var repository = new VirtualMachineRepository(db);

        Assert.Equal(saved.Id, (await repository.GetByNameAsync(MachineName.Create("WEB-01")))?.Id);
        Assert.Null(await repository.GetByNameAsync(MachineName.Create("web-02")));
    }

    [Fact]
    public async Task Database_rejects_duplicate_machine_names_regardless_of_case()
    {
        await SaveVmAsync("web-01");

        await Assert.ThrowsAsync<DbUpdateException>(() => SaveVmAsync("WEB-01"));
    }

    [Fact]
    public async Task Database_rejects_unknown_zone_os_or_product()
    {
        var zone = await SaveZoneAsync();
        var os = await SaveOsAsync();

        await Assert.ThrowsAsync<DbUpdateException>(() => SaveVmAsync("vm-1", AvailabilityZoneId.New(), os.Id));
        await Assert.ThrowsAsync<DbUpdateException>(() => SaveVmAsync("vm-2", zone.Id, OsCatalogEntryId.New()));
        await Assert.ThrowsAsync<DbUpdateException>(() =>
            SaveVmAsync("vm-3", zone.Id, os.Id, vm => vm.InstallSoftware(Install(ProductCatalogEntryId.New(), "1.0"))));
    }

    [Fact]
    public async Task Zones_round_trip_and_are_found_by_name_ignoring_case()
    {
        var zone = await SaveZoneAsync("UK South");
        await SaveZoneAsync("eu-west-1a");

        await using var db = _database.NewContext();
        var repository = new AvailabilityZoneRepository(db);

        var loaded = await repository.GetByIdAsync(zone.Id);
        Assert.Equal(("UK South", "Test zone"), (loaded?.Name.Value, loaded?.Description));
        Assert.Equal(zone.Id, (await repository.GetByNameAsync(AvailabilityZoneName.Create("uk south")))?.Id);
        Assert.Equal(["eu-west-1a", "UK South"], (await repository.ListAsync()).Select(z => z.Name.Value));
    }

    [Fact]
    public async Task Database_rejects_duplicate_zone_names_regardless_of_case()
    {
        await SaveZoneAsync("UK South");

        await Assert.ThrowsAsync<DbUpdateException>(() => SaveZoneAsync("uk SOUTH"));
    }

    [Fact]
    public async Task Os_catalogue_round_trips_and_is_found_by_key_ignoring_case()
    {
        var saved = await SaveOsAsync(Windows2022());
        await SaveOsAsync(new OsReleaseDetails(OsFamily.Linux, "Red Hat", "Red Hat Enterprise Linux", null, "9", "4", null));

        await using (var db = _database.NewContext())
        {
            var repository = new OsCatalogRepository(db);
            var loaded = (await repository.GetByIdAsync(saved.Id))!;
            Assert.Equal(
                (OsFamily.Windows, "Microsoft", "Windows Server 2022", "Datacenter", "10", "0", new DateOnly(2031, 10, 14)),
                (loaded.Family, loaded.Vendor, loaded.Name, loaded.Edition, loaded.MajorVersion, loaded.MinorVersion, loaded.EolDate));
            Assert.Equal(saved.Id, (await repository.GetByKeyAsync(Windows2022() with { Vendor = "MICROSOFT" }))?.Id);
            Assert.Null(await repository.GetByKeyAsync(Windows2022("Standard")));
            Assert.Equal(2, (await repository.ListAsync()).Count);

            loaded.Revise(Windows2022("Standard"));
            await db.SaveChangesAsync();
        }

        await using (var db = _database.NewContext())
        {
            Assert.Equal(saved.Id, (await new OsCatalogRepository(db).GetByKeyAsync(Windows2022("standard")))?.Id);
        }
    }

    [Fact]
    public async Task Database_rejects_duplicate_os_entries_regardless_of_case()
    {
        await SaveOsAsync(Windows2022());

        await Assert.ThrowsAsync<DbUpdateException>(() => SaveOsAsync(Windows2022("DATACENTER")));
    }

    [Fact]
    public async Task Product_catalogue_round_trips_finds_missing_ids_and_rejects_duplicates()
    {
        var iis = await SaveProductAsync("IIS");
        var inHouse = await SaveProductAsync("Billing", vendor: null, type: ProductType.Application);

        await using (var db = _database.NewContext())
        {
            var repository = new ProductCatalogRepository(db);
            var loaded = (await repository.GetByIdAsync(iis.Id))!;
            Assert.Equal(("Microsoft", "IIS", ProductType.Middleware), (loaded.Vendor, loaded.Name, loaded.Type));
            Assert.Equal(inHouse.Id, (await repository.GetByKeyAsync(new ProductDetails(null, "BILLING", ProductType.Other)))?.Id);

            var unknown = ProductCatalogEntryId.New();
            Assert.Equal([unknown], await repository.FindMissingAsync([iis.Id, unknown]));
            Assert.Empty(await repository.FindMissingAsync([]));
        }

        await Assert.ThrowsAsync<DbUpdateException>(() => SaveProductAsync("iis", "microsoft"));
    }

    [Fact]
    public async Task Database_rejects_the_same_product_version_twice_on_one_vm()
    {
        var tomcat = await SaveProductAsync("Tomcat", "Apache");
        var saved = await SaveVmAsync("app-01", configure: vm => vm.InstallSoftware(Install(tomcat.Id, "9.0")));

        // Bypass the aggregate to prove the unique index backs up its rule.
        await using var db = _database.NewContext();
        var duplicate = Guid.NewGuid();
        var ex = Assert.ThrowsAny<Microsoft.Data.Sqlite.SqliteException>(() => db.Database.ExecuteSql(
            $"INSERT INTO InstalledSoftware (Id, VirtualMachineId, ProductId, Version, NormalizedVersion) VALUES ({duplicate}, {saved.Id.Value}, {tomcat.Id.Value}, {"9.0"}, {"9.0"})"));
        Assert.Contains("UNIQUE", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Usage_counts_and_rules_service_block_deleting_things_in_use()
    {
        var zone = await SaveZoneAsync();
        var os = await SaveOsAsync();
        var iis = await SaveProductAsync("IIS");
        var unusedProduct = await SaveProductAsync("Unused");
        await SaveVmAsync("web-01", zone.Id, os.Id, vm =>
        {
            vm.InstallSoftware(Install(iis.Id, "8.5"));
            vm.InstallSoftware(Install(iis.Id, "10.0"));
        });
        await SaveVmAsync("web-02", zone.Id, os.Id);

        await using var db = _database.NewContext();
        var vms = new VirtualMachineRepository(db);
        var zones = new AvailabilityZoneRepository(db);
        var osCatalog = new OsCatalogRepository(db);
        var products = new ProductCatalogRepository(db);
        var rules = new InventoryRulesService(vms, zones, osCatalog, products, new ApplicationRepository(db), new TeamRepository(db));

        Assert.Equal(2, await vms.CountInAvailabilityZoneAsync(zone.Id));
        Assert.Equal(2, await vms.CountRunningOsAsync(os.Id));
        Assert.Equal(1, await vms.CountWithProductAsync(iis.Id));
        Assert.Equal(0, await vms.CountWithProductAsync(unusedProduct.Id));

        await Assert.ThrowsAsync<DomainConflictException>(() => rules.EnsureZoneCanBeDeletedAsync(zone.Id));
        await Assert.ThrowsAsync<DomainConflictException>(() => rules.EnsureOsEntryCanBeDeletedAsync(os.Id));
        await Assert.ThrowsAsync<DomainConflictException>(() => rules.EnsureProductCanBeDeletedAsync(iis.Id));
        await rules.EnsureProductCanBeDeletedAsync(unusedProduct.Id);

        // Foreign keys are the second line of defence: each one blocks its own delete.
        zones.Remove((await zones.GetByIdAsync(zone.Id))!);
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        db.ChangeTracker.Clear();

        osCatalog.Remove((await osCatalog.GetByIdAsync(os.Id))!);
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        db.ChangeTracker.Clear();

        products.Remove((await products.GetByIdAsync(iis.Id))!);
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }
}
