using Cmdb.Application;
using Cmdb.Domain.Catalog;
using Cmdb.Domain.Common;
using Cmdb.Domain.Inventory;

namespace Cmdb.Infrastructure.Tests;

/// <summary>
/// When two requests race past the rules checks, the database's constraints still refuse the change, and
/// the unit of work reports it as a conflict rather than a database error. Each constraint is tested on its own.
/// </summary>
public sealed class UnitOfWorkTests : IDisposable
{
    private readonly SqliteTestDatabase _database = new();

    public void Dispose() => _database.Dispose();

    [Fact]
    public async Task Unique_index_violation_is_a_conflict()
    {
        await using (var db = _database.NewContext())
        {
            db.Add(AvailabilityZone.Create(AvailabilityZoneName.Create("UK South"), null));
            await ((IUnitOfWork)db).SaveChangesAsync();
        }

        await using var second = _database.NewContext();
        second.Add(AvailabilityZone.Create(AvailabilityZoneName.Create("uk south"), null));

        await Assert.ThrowsAsync<DomainConflictException>(() => ((IUnitOfWork)second).SaveChangesAsync());
    }

    [Fact]
    public async Task Foreign_key_violation_is_a_conflict()
    {
        await using var db = _database.NewContext();
        var os = OsCatalogEntry.Create(new OsReleaseDetails(OsFamily.Linux, "Red Hat", "RHEL", null, "9", null, null));
        db.Add(os);
        db.Add(VirtualMachine.Register(MachineName.Create("web-01"), AvailabilityZoneId.New(), DeploymentEnvironment.Test, os.Id, null, null, null));

        await Assert.ThrowsAsync<DomainConflictException>(() => ((IUnitOfWork)db).SaveChangesAsync());
    }

    [Fact]
    public async Task Deleting_something_another_request_already_deleted_is_a_conflict()
    {
        var zone = AvailabilityZone.Create(AvailabilityZoneName.Create("UK South"), null);
        await using (var setup = _database.NewContext())
        {
            setup.Add(zone);
            await setup.SaveChangesAsync();
        }

        await using var first = _database.NewContext();
        var loaded = await first.AvailabilityZones.FindAsync(zone.Id);
        await using (var second = _database.NewContext())
        {
            second.Remove((await second.AvailabilityZones.FindAsync(zone.Id))!);
            await second.SaveChangesAsync();
        }

        first.Remove(loaded!);
        await Assert.ThrowsAsync<DomainConflictException>(() => ((IUnitOfWork)first).SaveChangesAsync());
    }
}
