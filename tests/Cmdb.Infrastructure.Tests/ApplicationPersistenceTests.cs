using Cmdb.Application;
using Cmdb.Domain.Catalog;
using Cmdb.Domain.Common;
using Cmdb.Domain.Inventory;
using Cmdb.Infrastructure.Persistence.Repositories;
using Cmdb.Infrastructure.Search;
using Microsoft.EntityFrameworkCore;

namespace Cmdb.Infrastructure.Tests;

/// <summary>Applications against in-memory SQLite: round trips, lookups, and each database safeguard on its own.</summary>
public sealed class ApplicationPersistenceTests : IDisposable
{
    private readonly SqliteTestDatabase _database = new();
    private readonly AvailabilityZone _eu = AvailabilityZone.Create(AvailabilityZoneName.Create("EU"), null);
    private readonly AvailabilityZone _us = AvailabilityZone.Create(AvailabilityZoneName.Create("US West"), null);
    private readonly ProductCatalogEntry _redis = ProductCatalogEntry.Create(new ProductDetails(null, "Redis", ProductType.Database));
    private static readonly Team Owner = Team.Create(TeamName.Create("Apps team"), null);
    private readonly VirtualMachine _vm;
    private readonly InstalledSoftwareId _redisInstall;

    public ApplicationPersistenceTests()
    {
        var os = OsCatalogEntry.Create(new OsReleaseDetails(OsFamily.Linux, "Red Hat", "RHEL", null, "9", null, null));
        _vm = VirtualMachine.Register(MachineName.Create("vm-1"), _eu.Id, DeploymentEnvironment.Production, os.Id, null, null, null);
        _redisInstall = _vm.InstallSoftware(new SoftwareInstallation(_redis.Id, SoftwareVersion.Create("7.2"), null));
        using var db = _database.NewContext();
        db.AddRange(Owner, _eu, _us, os, _redis, _vm);
        db.SaveChanges();
    }

    public void Dispose() => _database.Dispose();

    private static BusinessApplication New(string name, AvailabilityZone zone) =>
        BusinessApplication.Create(ApplicationName.Create(name), zone.Id, Owner.Id, "Tenant app");

    private static EndpointDetails Url(string url, Exposure exposure = Exposure.Internal) => new(EndpointUrl.Create(url), exposure, DeploymentEnvironment.Production, "Site");

    private async Task SaveAsync(params object[] added)
    {
        await using var db = _database.NewContext();
        db.AddRange(added);
        await db.SaveChangesAsync();
    }

    /// <summary>Loads the application, changes it and saves, all in a fresh context.</summary>
    private async Task ChangeAsync(BusinessApplicationId id, Action<BusinessApplication> change)
    {
        await using var db = _database.NewContext();
        change((await new ApplicationRepository(db).GetByIdAsync(id))!);
        await db.SaveChangesAsync();
    }

    private async Task<BusinessApplication> LoadAsync(BusinessApplicationId id)
    {
        await using var db = _database.NewContext();
        return (await new ApplicationRepository(db).GetByIdAsync(id))!;
    }

    private Task<DbUpdateException> AssertRefusedAsync(params object[] added) => Assert.ThrowsAsync<DbUpdateException>(() => SaveAsync(added));

    [Fact]
    public async Task An_application_round_trips_with_everything_in_it()
    {
        var elastic = New("Elastic", _eu);
        var app = New("DTA", _eu);
        var cache = app.AddComponent("Cache", ComponentType.Cache, _redis.Id);
        app.PlaceComponent(cache, _vm.Id, _redisInstall);
        app.AddEndpoint(cache, Url("https://DTA.eu.example.com/Orders/", Exposure.External));
        app.DependOn(elastic.Id);
        await SaveAsync(elastic, app);

        var loaded = await LoadAsync(app.Id);

        Assert.Equal(("DTA", _eu.Id, (TeamId?)Owner.Id, "Tenant app"), (loaded.Name.Value, loaded.AvailabilityZoneId, loaded.OwnerId, loaded.Description));
        var component = Assert.Single(loaded.Components);
        Assert.Equal(("Cache", ComponentType.Cache, (ProductCatalogEntryId?)_redis.Id), (component.Name, component.Type, component.ProductId));
        Assert.Equal((_vm.Id, (InstalledSoftwareId?)_redisInstall), (component.Placements.Single().VirtualMachineId, component.Placements.Single().InstalledSoftwareId));
        var endpoint = component.Endpoints.Single();
        Assert.Equal(("https://dta.eu.example.com/Orders", "dta.eu.example.com", Exposure.External, DeploymentEnvironment.Production, "Site"),
            (endpoint.Url.Value, endpoint.Url.Host, endpoint.Exposure, endpoint.Environment, endpoint.SiteName));
        Assert.Equal(elastic.Id, loaded.Dependencies.Single().DependsOnId);
    }

    [Fact]
    public async Task Changes_to_a_loaded_application_are_saved_including_case_only_ones()
    {
        var elastic = New("Elastic", _eu);
        var app = New("dta", _eu);
        var web = app.AddComponent("web", ComponentType.Web, null);
        var endpoint = app.AddEndpoint(web, Url("https://a.internal/x"));
        await SaveAsync(elastic, app);

        await ChangeAsync(app.Id, a =>
        {
            a.Rename(ApplicationName.Create("DTA"));
            a.UpdateComponent(web, "WEB", ComponentType.Api, _redis.Id);
            a.UpdateEndpoint(web, endpoint, Url("https://a.internal/X"));
            a.PlaceComponent(web, _vm.Id, null);
            a.AddComponent("Worker", ComponentType.Worker, null);
            a.DependOn(elastic.Id);
        });

        var loaded = await LoadAsync(app.Id);
        Assert.Equal("DTA", loaded.Name.Value);
        var component = loaded.Components.Single(c => c.Id == web);
        Assert.Equal(("WEB", ComponentType.Api), (component.Name, component.Type));
        Assert.Equal("https://a.internal/X", component.Endpoints.Single().Url.Value);
        Assert.Single(component.Placements);
        Assert.Equal(2, loaded.Components.Count);

        await ChangeAsync(app.Id, a =>
        {
            a.RemoveComponent(web);
            a.StopDependingOn(elastic.Id);
        });
        loaded = await LoadAsync(app.Id);
        Assert.Equal("Worker", loaded.Components.Single().Name);
        Assert.Empty(loaded.Dependencies);
    }

    [Fact]
    public async Task Lookups_find_applications_by_name_vm_dependency_and_url()
    {
        var (elastic, app, usApp) = (New("Elastic", _eu), New("José", _eu), New("José", _us));
        var web = app.AddComponent("Web", ComponentType.Web, _redis.Id);
        app.PlaceComponent(web, _vm.Id, null);
        app.AddEndpoint(web, Url("https://dta.internal"));
        app.DependOn(elastic.Id);
        await SaveAsync(elastic, app, usApp);

        await using var db = _database.NewContext();
        var repository = new ApplicationRepository(db);
        Assert.Equal(app.Id, (await repository.GetByNameAsync(_eu.Id, ApplicationName.Create("JOSÉ")))?.Id);
        Assert.Equal(usApp.Id, (await repository.GetByNameAsync(_us.Id, ApplicationName.Create("josé")))?.Id);
        Assert.Equal([app.Id], (await repository.ListPlacedOnAsync(_vm.Id)).Select(a => a.Id));
        Assert.Equal([app.Id], (await repository.ListDependingOnAsync(elastic.Id)).Select(a => a.Id));
        var use = Assert.Single(await repository.ListUsesOfUrlAsync(EndpointUrl.Create("https://DTA.internal/")));
        Assert.Equal((app.Name, _eu.Id, Exposure.Internal), (use.ApplicationName, use.AvailabilityZoneId, use.Exposure));
        Assert.Equal((2, 1), (await repository.CountInAvailabilityZoneAsync(_eu.Id), await repository.CountInAvailabilityZoneAsync(_us.Id)));
        Assert.Equal(1, await repository.CountWithProductAsync(_redis.Id));

        var graph = await new EfApplicationGraphQuery(db).GetZoneGraphAsync(_eu.Id);
        Assert.Equal(2, graph.Names.Count);
        Assert.Equal((app.Id, elastic.Id), (graph.Dependencies.Single().From, graph.Dependencies.Single().DependsOn));
        Assert.Equal([_vm.Id], (await new VirtualMachineRepository(db).ListByIdsAsync([_vm.Id, VirtualMachineId.New()])).Select(v => v.Id));
    }

    [Fact]
    public async Task Losing_a_vm_its_software_or_a_dependency_saves_together_with_the_delete()
    {
        var elastic = New("Elastic", _eu);
        var app = New("DTA", _eu);
        var cache = app.AddComponent("Cache", ComponentType.Cache, null);
        app.PlaceComponent(cache, _vm.Id, _redisInstall);
        app.DependOn(elastic.Id);
        elastic.DependOn(app.Id);
        await SaveAsync(elastic, app);
        var stamp = new ChangeStamp(new DateTimeOffset(2026, 12, 21, 20, 0, 0, TimeSpan.Zero), "Rob");

        await using (var db = _database.NewContext())
        {
            var loaded = (await new ApplicationRepository(db).ListPlacedOnAsync(_vm.Id)).Single();
            var vm = (await new VirtualMachineRepository(db).GetByIdAsync(_vm.Id))!;
            loaded.LoseSoftware(_redisInstall, "Redis 7.2", vm.Name, stamp);
            vm.UninstallSoftware(_redisInstall);
            await db.SaveChangesAsync();
        }

        Assert.Null((await LoadAsync(app.Id)).Components.Single().Placements.Single().InstalledSoftwareId);

        await using (var db = _database.NewContext())
        {
            var repository = new ApplicationRepository(db);
            var loaded = (await repository.ListPlacedOnAsync(_vm.Id)).Single();
            var vm = (await new VirtualMachineRepository(db).GetByIdAsync(_vm.Id))!;
            loaded.LoseVirtualMachine(vm.Id, vm.Name, vm.Environment, new HashSet<VirtualMachineId>(), stamp);
            db.Remove(vm);
            loaded.LoseDependency(elastic.Id, elastic.Name, stamp);
            repository.Remove((await repository.GetByIdAsync(elastic.Id))!);
            await db.SaveChangesAsync();
        }

        var after = await LoadAsync(app.Id);
        Assert.Equal(3, after.ReviewReasons.Count);
        Assert.All(after.ReviewReasons, r => Assert.Equal((stamp.At, "Rob"), (r.At, r.By)));
        Assert.Empty(after.Components.Single().Placements);
        Assert.Empty(after.Dependencies);

        await ChangeAsync(app.Id, a => a.MarkReviewed(a.ReviewReasons.Select(r => r.Id).ToList()));
        Assert.False((await LoadAsync(app.Id)).NeedsReview);
    }

    [Fact]
    public async Task Names_are_unique_per_zone()
    {
        await SaveAsync(New("DTA", _eu), New("DTA", _us));

        await AssertRefusedAsync(New("dta", _eu));
    }

    [Fact]
    public async Task Internal_urls_are_unique_per_zone()
    {
        BusinessApplication With(string name, AvailabilityZone zone, string url)
        {
            var app = New(name, zone);
            app.AddEndpoint(app.AddComponent("Web", ComponentType.Web, null), Url(url));
            return app;
        }

        await SaveAsync(With("A", _eu, "https://api.internal/orders"), With("B", _eu, "https://api.internal/Orders"), With("A", _us, "https://api.internal/orders"));

        await AssertRefusedAsync(With("C", _eu, "https://api.internal/orders"));
    }

    [Fact]
    public async Task External_urls_are_unique_everywhere_and_follow_a_change_of_exposure()
    {
        var eu = New("A", _eu);
        var web = eu.AddComponent("Web", ComponentType.Web, null);
        var endpoint = eu.AddEndpoint(web, Url("https://a.example.com", Exposure.External));
        await SaveAsync(eu);
        BusinessApplication Us()
        {
            var us = New("A", _us);
            us.AddEndpoint(us.AddComponent("Web", ComponentType.Web, null), Url("https://a.example.com", Exposure.External));
            return us;
        }

        await AssertRefusedAsync(Us());

        await ChangeAsync(eu.Id, a => a.UpdateEndpoint(web, endpoint, Url("https://a.example.com")));
        await SaveAsync(Us());
    }

    [Fact]
    public async Task External_domains_are_unique_and_optional()
    {
        await using (var db = _database.NewContext())
        {
            var zone = (await new AvailabilityZoneRepository(db).GetByIdAsync(_eu.Id))!;
            zone.SetExternalDomain(ExternalDomain.Create("EU.example.com"));
            await db.SaveChangesAsync();
        }

        await using (var db = _database.NewContext())
        {
            Assert.Equal(_eu.Id, (await new AvailabilityZoneRepository(db).GetByExternalDomainAsync(ExternalDomain.Create("eu.example.com")))?.Id);
        }

        await SaveAsync(AvailabilityZone.Create(AvailabilityZoneName.Create("No domain"), null));
        var clash = AvailabilityZone.Create(AvailabilityZoneName.Create("Clash"), null);
        clash.SetExternalDomain(ExternalDomain.Create("eu.example.com"));
        await AssertRefusedAsync(clash);
    }

    [Theory]
    [InlineData("INSERT INTO ApplicationComponents (Id, ApplicationId, Name, NormalizedName, Type) SELECT upper(hex(randomblob(4))) || '-0000-0000-0000-000000000000', ApplicationId, 'x', NormalizedName, Type FROM ApplicationComponents")]
    [InlineData("INSERT INTO Placements (Id, ComponentId, VirtualMachineId) SELECT upper(hex(randomblob(4))) || '-0000-0000-0000-000000000000', ComponentId, VirtualMachineId FROM Placements")]
    [InlineData("INSERT INTO ApplicationDependencies (ApplicationId, DependsOnId) SELECT ApplicationId, DependsOnId FROM ApplicationDependencies")]
    [InlineData("DELETE FROM VirtualMachines")]
    [InlineData("DELETE FROM InstalledSoftware")]
    [InlineData("DELETE FROM Applications WHERE Name = 'Elastic'")]
    [InlineData("DELETE FROM ProductCatalog WHERE Name = 'Only a component'")]
    [InlineData("DELETE FROM AvailabilityZones WHERE Name = 'US West'")]
    public async Task The_database_itself_refuses(string sql)
    {
        var product = ProductCatalogEntry.Create(new ProductDetails(null, "Only a component", ProductType.Other));
        var elastic = New("Elastic", _eu);
        var app = New("DTA", _eu);
        var cache = app.AddComponent("Cache", ComponentType.Cache, product.Id);
        app.PlaceComponent(cache, _vm.Id, _redisInstall);
        app.DependOn(elastic.Id);
        await SaveAsync(product, elastic, app, New("DTA", _us));

        await using var db = _database.NewContext();
        var ex = await Assert.ThrowsAsync<Microsoft.Data.Sqlite.SqliteException>(() => db.Database.ExecuteSqlRawAsync(sql));
        Assert.Contains("constraint failed", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_vm_can_be_deleted_while_a_placement_is_linked_to_its_software()
    {
        var app = New("DTA", _eu);
        app.PlaceComponent(app.AddComponent("Cache", ComponentType.Cache, null), _vm.Id, _redisInstall);
        await SaveAsync(app);

        await using (var db = _database.NewContext())
        {
            var loaded = (await new ApplicationRepository(db).ListPlacedOnAsync(_vm.Id)).Single();
            loaded.LoseVirtualMachine(_vm.Id, _vm.Name, _vm.Environment, new HashSet<VirtualMachineId>(), new ChangeStamp(DateTimeOffset.UnixEpoch, "Rob"));
            db.Remove((await new VirtualMachineRepository(db).GetByIdAsync(_vm.Id))!);
            await db.SaveChangesAsync();
        }

        Assert.Empty((await LoadAsync(app.Id)).Components.Single().Placements);
    }

    public static TheoryData<string> SimultaneousChanges => ["url and exposure", "product and link", "removals", "dependency and name"];

    [Theory]
    [MemberData(nameof(SimultaneousChanges))]
    public async Task Of_two_simultaneous_changes_to_one_application_the_second_is_a_conflict(string changes)
    {
        var elastic = New("Elastic", _eu);
        var app = New("DTA", _eu);
        var web = app.AddComponent("Web", ComponentType.Web, null);
        var endpoint = app.AddEndpoint(web, Url("https://one.test"));
        var placement = app.PlaceComponent(web, _vm.Id, null);
        app.DependOn(elastic.Id);
        await SaveAsync(elastic, app);
        (Action<BusinessApplication> First, Action<BusinessApplication> Second) = changes switch
        {
            "url and exposure" => (a => a.UpdateEndpoint(web, endpoint, Url("https://one.test", Exposure.External)), a => a.UpdateEndpoint(web, endpoint, Url("https://two.test"))),
            "product and link" => (a => a.UpdateComponent(web, "Web", ComponentType.Web, _redis.Id), a => a.LinkPlacementToSoftware(web, placement, _redisInstall)),
            "removals" => (a => a.RemovePlacement(web, placement), a => a.RemoveEndpoint(web, endpoint)),
            _ => ((Action<BusinessApplication>)(a => a.StopDependingOn(elastic.Id)), (Action<BusinessApplication>)(a => a.Rename(ApplicationName.Create("DTA 2")))),
        };

        await using var db = _database.NewContext();
        var loaded = (await new ApplicationRepository(db).GetByIdAsync(app.Id))!;
        await ChangeAsync(app.Id, First);
        Second(loaded);

        await Assert.ThrowsAsync<DomainConflictException>(() => ((IUnitOfWork)db).SaveChangesAsync());
    }

    [Fact]
    public async Task A_placement_added_while_its_vm_is_deleted_is_reported_as_a_conflict()
    {
        var app = New("DTA", _eu);
        var web = app.AddComponent("Web", ComponentType.Web, null);
        await SaveAsync(app);
        await using var db = _database.NewContext();
        var loaded = (await new ApplicationRepository(db).GetByIdAsync(app.Id))!;
        await using (var other = _database.NewContext())
        {
            other.Remove((await new VirtualMachineRepository(other).GetByIdAsync(_vm.Id))!);
            await other.SaveChangesAsync();
        }

        loaded.PlaceComponent(web, _vm.Id, null);
        await Assert.ThrowsAsync<DomainConflictException>(() => ((IUnitOfWork)db).SaveChangesAsync());
    }
}
