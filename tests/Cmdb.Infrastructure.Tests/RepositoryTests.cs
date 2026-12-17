using Cmdb.Domain.Inventory;
using Cmdb.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Cmdb.Infrastructure.Tests;

public sealed class RepositoryTests : IDisposable
{
    private readonly SqliteTestDatabase _database = new();

    public void Dispose() => _database.Dispose();

    private static SoftwareComponentDetails Component(string name, string version, ComponentType type, string? vendor = "Microsoft") =>
        new(name, vendor, ComponentVersion.Create(version), type, null);

    private async Task<AvailabilityZone> SaveZoneAsync(string name)
    {
        await using var db = _database.NewContext();
        var zone = AvailabilityZone.Create(AvailabilityZoneName.Create(name), "Test zone");
        new AvailabilityZoneRepository(db).Add(zone);
        await db.SaveChangesAsync();
        return zone;
    }

    private async Task<VirtualMachine> SaveVmAsync(string name, AvailabilityZoneId? zone = null, Action<VirtualMachine>? configure = null)
    {
        zone ??= (await SaveZoneAsync($"zone-{Guid.NewGuid():N}")).Id;
        await using var db = _database.NewContext();
        var vm = VirtualMachine.Register(MachineName.Create(name), zone.Value, "Production", "Platform", "Web server");
        configure?.Invoke(vm);
        new VirtualMachineRepository(db).Add(vm);
        await db.SaveChangesAsync();
        return vm;
    }

    [Fact]
    public async Task Virtual_machine_round_trips_with_its_software_inventory()
    {
        var zone = await SaveZoneAsync("UK South");
        var saved = await SaveVmAsync("web-01", zone.Id, vm =>
        {
            vm.InstallComponent(Component("Windows Server", "2022", ComponentType.OperatingSystem));
            vm.InstallComponent(new SoftwareComponentDetails("IIS", "Microsoft", ComponentVersion.Create("10.0"), ComponentType.Middleware, @"C:\inetpub"));
        });

        await using var db = _database.NewContext();
        var loaded = await new VirtualMachineRepository(db).GetByIdAsync(saved.Id);

        Assert.NotNull(loaded);
        Assert.Equal("web-01", loaded.Name.Value);
        Assert.Equal(zone.Id, loaded.AvailabilityZoneId);
        Assert.Equal(("Production", "Platform", "Web server"), (loaded.Environment, loaded.Owner, loaded.Description));
        Assert.Equal(2, loaded.Components.Count);
        var iis = loaded.Components.Single(c => c.Name == "IIS");
        Assert.Equal(("Microsoft", "10.0", ComponentType.Middleware, @"C:\inetpub"), (iis.Vendor, iis.Version.Value, iis.Type, iis.InstallPath));
    }

    [Fact]
    public async Task Changes_to_a_loaded_vm_and_its_inventory_are_saved()
    {
        var saved = await SaveVmAsync("app-01", configure: vm => vm.InstallComponent(Component("Tomcat", "9.0", ComponentType.Middleware, "Apache")));
        var tomcat = saved.Components.Single().Id;

        await using (var db = _database.NewContext())
        {
            var vm = (await new VirtualMachineRepository(db).GetByIdAsync(saved.Id))!;
            vm.Rename(MachineName.Create("app-02"));
            vm.UpdateComponent(tomcat, Component("Tomcat", "10.1", ComponentType.Middleware, "Apache"));
            vm.InstallComponent(Component("Java", "21", ComponentType.Runtime, "Oracle"));
            await db.SaveChangesAsync();
        }

        await using (var db = _database.NewContext())
        {
            var vm = (await new VirtualMachineRepository(db).GetByIdAsync(saved.Id))!;
            Assert.Equal("app-02", vm.Name.Value);
            Assert.Equal("10.1", vm.Components.Single(c => c.Id == tomcat).Version.Value);
            Assert.Contains(vm.Components, c => c.Name == "Java");

            vm.UninstallComponent(tomcat);
            await db.SaveChangesAsync();
        }

        await using (var db = _database.NewContext())
        {
            Assert.Equal(1, await db.Set<SoftwareComponent>().CountAsync());
        }
    }

    [Fact]
    public async Task Removing_a_vm_removes_its_inventory()
    {
        var saved = await SaveVmAsync("db-01", configure: vm => vm.InstallComponent(Component("SQL Server", "2022", ComponentType.Database)));

        await using (var db = _database.NewContext())
        {
            var repository = new VirtualMachineRepository(db);
            repository.Remove((await repository.GetByIdAsync(saved.Id))!);
            await db.SaveChangesAsync();
        }

        await using (var db = _database.NewContext())
        {
            Assert.Equal(0, await db.VirtualMachines.CountAsync());
            Assert.Equal(0, await db.Set<SoftwareComponent>().CountAsync());
        }
    }

    [Fact]
    public async Task Vm_is_found_by_name_ignoring_case()
    {
        var saved = await SaveVmAsync("Web-01");

        await using var db = _database.NewContext();
        var found = await new VirtualMachineRepository(db).GetByNameAsync(MachineName.Create("WEB-01"));

        Assert.Equal(saved.Id, found?.Id);
        Assert.Null(await new VirtualMachineRepository(db).GetByNameAsync(MachineName.Create("web-02")));
    }

    [Fact]
    public async Task Database_rejects_duplicate_machine_names_regardless_of_case()
    {
        await SaveVmAsync("web-01");

        await Assert.ThrowsAsync<DbUpdateException>(() => SaveVmAsync("WEB-01"));
    }

    [Fact]
    public async Task Renamed_vm_updates_its_normalized_name()
    {
        var saved = await SaveVmAsync("old-name");

        await using (var db = _database.NewContext())
        {
            var vm = (await new VirtualMachineRepository(db).GetByIdAsync(saved.Id))!;
            vm.Rename(MachineName.Create("new-name"));
            await db.SaveChangesAsync();
        }

        await using (var db = _database.NewContext())
        {
            Assert.NotNull(await new VirtualMachineRepository(db).GetByNameAsync(MachineName.Create("NEW-NAME")));
        }
    }

    [Fact]
    public async Task Case_only_changes_to_names_and_versions_are_saved()
    {
        var zone = await SaveZoneAsync("uk south");
        var saved = await SaveVmAsync("web-01", configure: vm => vm.InstallComponent(Component("SQL Server", "2019 cu12", ComponentType.Database)));
        var sql = saved.Components.Single().Id;

        await using (var db = _database.NewContext())
        {
            var vm = (await new VirtualMachineRepository(db).GetByIdAsync(saved.Id))!;
            vm.Rename(MachineName.Create("WEB-01"));
            vm.UpdateComponent(sql, Component("SQL Server", "2019 CU12", ComponentType.Database));
            (await new AvailabilityZoneRepository(db).GetByIdAsync(zone.Id))!.Rename(AvailabilityZoneName.Create("UK South"));
            await db.SaveChangesAsync();
        }

        await using (var db = _database.NewContext())
        {
            var vm = (await new VirtualMachineRepository(db).GetByIdAsync(saved.Id))!;
            Assert.Equal("WEB-01", vm.Name.Value);
            Assert.Equal("2019 CU12", vm.Components.Single().Version.Value);
            Assert.Equal("UK South", (await new AvailabilityZoneRepository(db).GetByIdAsync(zone.Id))!.Name.Value);
        }
    }

    [Fact]
    public async Task Database_rejects_a_vm_in_an_unknown_zone() =>
        await Assert.ThrowsAsync<DbUpdateException>(() => SaveVmAsync("web-01", AvailabilityZoneId.New()));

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
    public async Task Vms_in_a_zone_are_counted_and_block_deleting_the_zone()
    {
        var zone = await SaveZoneAsync("UK South");
        await SaveVmAsync("web-01", zone.Id);
        await SaveVmAsync("web-02", zone.Id);
        await SaveVmAsync("web-03");

        await using var db = _database.NewContext();
        var vms = new VirtualMachineRepository(db);
        var zones = new AvailabilityZoneRepository(db);

        Assert.Equal(2, await vms.CountInAvailabilityZoneAsync(zone.Id));

        var service = new InventoryUniquenessService(vms, zones);
        await Assert.ThrowsAsync<Domain.Common.DomainException>(() => service.EnsureZoneCanBeDeletedAsync(zone.Id));

        // The foreign key is a second line of defence.
        zones.Remove((await zones.GetByIdAsync(zone.Id))!);
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }
}
