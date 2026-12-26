using Cmdb.Domain.Inventory;
using Cmdb.Infrastructure.Persistence.Repositories;
using Cmdb.Infrastructure.Persistence.Sqlite;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Cmdb.Infrastructure.Tests;

/// <summary>The migration that makes owners teams drops the old owner text and keeps everything else.</summary>
public sealed class OwnerMigrationTests : IDisposable
{
    private const string Previous = "20261221230929_Applications";
    private readonly SqliteConnection _connection = new("Data Source=:memory:");

    public OwnerMigrationTests()
    {
        _connection.Open();
        SqliteFunctions.Register(_connection);
    }

    public void Dispose() => _connection.Dispose();

    private SqliteCmdbDbContext NewContext() => new(new DbContextOptionsBuilder<SqliteCmdbDbContext>().UseSqlite(_connection).Options);

    [Fact]
    public async Task Vms_and_applications_with_owner_text_are_kept_without_an_owner()
    {
        var (zone, os, product, vm, software, app, component, placement) =
            (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        await using (var db = NewContext())
        {
            await db.GetService<IMigrator>().MigrateAsync(Previous);
            await db.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO AvailabilityZones (Id, Name, NormalizedName) VALUES ({zone}, 'EU', 'EU');
                INSERT INTO OsCatalog (Id, Family, Vendor, Name, MajorVersion, NormalizedKey) VALUES ({os}, 'Linux', 'Red Hat', 'RHEL', '9', 'KEY');
                INSERT INTO ProductCatalog (Id, Name, Type, NormalizedKey) VALUES ({product}, 'Redis', 'Database', 'REDIS');
                INSERT INTO VirtualMachines (Id, Name, NormalizedName, AvailabilityZoneId, Environment, OperatingSystemId, Owner, Description)
                    VALUES ({vm}, 'vm-1', 'VM-1', {zone}, 'Production', {os}, 'Payments', 'Cache box');
                INSERT INTO InstalledSoftware (Id, VirtualMachineId, ProductId, Version, NormalizedVersion) VALUES ({software}, {vm}, {product}, '7.2', '7.2');
                INSERT INTO Applications (Id, Name, NormalizedName, AvailabilityZoneId, Owner, Description, Version) VALUES ({app}, 'DTA', 'DTA', {zone}, 'Apps', 'Tenant app', 0);
                INSERT INTO ApplicationComponents (Id, ApplicationId, Name, NormalizedName, Type) VALUES ({component}, {app}, 'Cache', 'CACHE', 'Cache');
                INSERT INTO Placements (Id, ComponentId, VirtualMachineId, InstalledSoftwareId) VALUES ({placement}, {component}, {vm}, {software});
                """);
        }

        await using (var db = NewContext())
        {
            await db.Database.MigrateAsync();
        }

        await using var read = NewContext();
        var loadedVm = (await new VirtualMachineRepository(read).GetByIdAsync(new VirtualMachineId(vm)))!;
        Assert.Equal(("vm-1", null, "Cache box", "7.2"), (loadedVm.Name.Value, loadedVm.OwnerId, loadedVm.Description, loadedVm.InstalledSoftware.Single().Version.Value));
        var loadedApp = (await new ApplicationRepository(read).GetByIdAsync(new BusinessApplicationId(app)))!;
        Assert.Equal(("DTA", null, "Tenant app"), (loadedApp.Name.Value, loadedApp.OwnerId, loadedApp.Description));
        Assert.Equal(software, loadedApp.Components.Single().Placements.Single().InstalledSoftwareId!.Value.Value);
        Assert.Empty(read.Teams);
    }

    [Fact]
    public async Task The_migration_can_be_undone_when_a_team_owns_something()
    {
        var (zone, team, app) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        await using var db = NewContext();
        await db.Database.MigrateAsync();
        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO AvailabilityZones (Id, Name, NormalizedName) VALUES ({zone}, 'EU', 'EU');
            INSERT INTO Teams (Id, Name, NormalizedName) VALUES ({team}, 'Payments', 'PAYMENTS');
            INSERT INTO Applications (Id, Name, NormalizedName, AvailabilityZoneId, OwnerId, Version) VALUES ({app}, 'DTA', 'DTA', {zone}, {team}, 0);
            """);

        await db.GetService<IMigrator>().MigrateAsync(Previous);

        Assert.Equal(1, await db.Database.SqlQuery<int>($"SELECT COUNT(*) AS Value FROM Applications WHERE Name = 'DTA' AND Owner IS NULL").SingleAsync());
    }
}
