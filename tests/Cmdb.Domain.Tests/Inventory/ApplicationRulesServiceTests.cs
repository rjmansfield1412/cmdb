using Cmdb.Domain.Catalog;
using Cmdb.Domain.Common;
using Cmdb.Domain.Inventory;

namespace Cmdb.Domain.Tests.Inventory;

public class ApplicationRulesServiceTests
{
    private readonly FakeRepositories _repositories = new();
    private readonly ApplicationRulesService _rules;
    private readonly AvailabilityZone _eu = AvailabilityZone.Create(AvailabilityZoneName.Create("EU"), null);
    private readonly AvailabilityZone _us = AvailabilityZone.Create(AvailabilityZoneName.Create("US West"), null);

    public ApplicationRulesServiceTests()
    {
        _rules = new ApplicationRulesService(_repositories, _repositories, _repositories, _repositories);
        _repositories.Zones.AddRange([_eu, _us]);
    }

    private BusinessApplication App(string name, AvailabilityZone zone)
    {
        var app = BusinessApplication.Create(ApplicationName.Create(name), zone.Id, null, null);
        _repositories.Applications.Add(app);
        return app;
    }

    private static EndpointDetails Url(string url, Exposure exposure) => new(EndpointUrl.Create(url), exposure, DeploymentEnvironment.Production, null);

    [Fact]
    public async Task Names_are_unique_within_a_zone_only()
    {
        var dta = App("DTA", _eu);

        await Assert.ThrowsAsync<DomainConflictException>(() => _rules.EnsureNameIsAvailableAsync(_eu.Id, ApplicationName.Create("dta"), null));
        await _rules.EnsureNameIsAvailableAsync(_eu.Id, ApplicationName.Create("dta"), dta.Id);
        await _rules.EnsureNameIsAvailableAsync(_us.Id, ApplicationName.Create("DTA"), null);
    }

    [Fact]
    public async Task Zone_and_product_must_exist()
    {
        await _rules.EnsureZoneExistsAsync(_eu.Id);
        await Assert.ThrowsAsync<DomainException>(() => _rules.EnsureZoneExistsAsync(AvailabilityZoneId.New()));

        var app = App("DTA", _eu);
        await _rules.EnsureComponentProductIsAllowedAsync(app, null, null);
        await Assert.ThrowsAsync<DomainException>(() => _rules.EnsureComponentProductIsAllowedAsync(app, null, ProductCatalogEntryId.New()));
    }

    [Fact]
    public async Task Components_are_placed_only_on_vms_in_the_same_zone()
    {
        var app = App("DTA", _eu);
        var web = app.AddComponent("Web", ComponentType.Web, null);
        var (here, there) = (TestData.NewVm("eu-1", _eu.Id), TestData.NewVm("us-1", _us.Id));
        _repositories.Vms.AddRange([here, there]);

        await _rules.EnsurePlacementIsAllowedAsync(app, web, here.Id, null);
        await Assert.ThrowsAsync<DomainException>(() => _rules.EnsurePlacementIsAllowedAsync(app, web, there.Id, null));
        await Assert.ThrowsAsync<DomainException>(() => _rules.EnsurePlacementIsAllowedAsync(app, web, VirtualMachineId.New(), null));
    }

    [Fact]
    public async Task Linked_software_must_be_on_the_vm_and_match_the_components_product()
    {
        var redis = ProductCatalogEntry.Create(new ProductDetails(null, "Redis", ProductType.Database));
        var iis = ProductCatalogEntry.Create(TestData.Iis());
        _repositories.Products.AddRange([redis, iis]);
        var vm = TestData.NewVm("eu-1", _eu.Id);
        _repositories.Vms.Add(vm);
        var redisInstall = vm.InstallSoftware(new SoftwareInstallation(redis.Id, ComponentVersion.Create("7"), null));
        var iisInstall = vm.InstallSoftware(new SoftwareInstallation(iis.Id, ComponentVersion.Create("10"), null));
        var app = App("DTA", _eu);
        var cache = app.AddComponent("Cache", ComponentType.Cache, redis.Id);
        var any = app.AddComponent("Any", ComponentType.Other, null);

        await _rules.EnsurePlacementIsAllowedAsync(app, cache, vm.Id, redisInstall);
        await _rules.EnsurePlacementIsAllowedAsync(app, any, vm.Id, iisInstall);
        await Assert.ThrowsAsync<DomainException>(() => _rules.EnsurePlacementIsAllowedAsync(app, cache, vm.Id, iisInstall));
        await Assert.ThrowsAsync<DomainException>(() => _rules.EnsurePlacementIsAllowedAsync(app, cache, vm.Id, InstalledSoftwareId.New()));

        app.PlaceComponent(any, vm.Id, iisInstall);
        await _rules.EnsureComponentProductIsAllowedAsync(app, any, iis.Id);
        await Assert.ThrowsAsync<DomainException>(() => _rules.EnsureComponentProductIsAllowedAsync(app, any, redis.Id));
    }

    [Theory]
    [InlineData(Exposure.Internal, Exposure.Internal, true, true)]
    [InlineData(Exposure.Internal, Exposure.External, true, true)]
    [InlineData(Exposure.External, Exposure.External, true, true)]
    [InlineData(Exposure.Internal, Exposure.Internal, false, false)]
    [InlineData(Exposure.Internal, Exposure.External, false, false)]
    [InlineData(Exposure.External, Exposure.External, false, true)]
    public async Task A_url_is_unique_in_its_zone_and_an_external_one_everywhere(Exposure existing, Exposure added, bool sameZone, bool conflict)
    {
        var first = App("First", _eu);
        first.AddEndpoint(first.AddComponent("Web", ComponentType.Web, null), Url("https://x.example.com/a", existing));
        var second = App("Second", sameZone ? _eu : _us);

        var check = () => _rules.EnsureUrlIsAllowedAsync(second, Url("https://X.example.com/a/", added), null, null);

        if (conflict)
        {
            await Assert.ThrowsAsync<DomainConflictException>(check);
        }
        else
        {
            await check();
        }
    }

    [Fact]
    public async Task An_endpoint_may_keep_its_own_url()
    {
        var app = App("DTA", _eu);
        var endpoint = app.AddEndpoint(app.AddComponent("Web", ComponentType.Web, null), Url("https://x.example.com", Exposure.External));

        await _rules.EnsureUrlIsAllowedAsync(app, Url("https://x.example.com", Exposure.Internal), endpoint, null);
    }

    [Fact]
    public async Task External_urls_must_be_on_the_zones_domain_when_it_has_one()
    {
        _eu.SetExternalDomain(ExternalDomain.Create("eu.example.com"));
        var app = App("DTA", _eu);

        await _rules.EnsureUrlIsAllowedAsync(app, Url("https://dta.eu.example.com", Exposure.External), null, null);
        await _rules.EnsureUrlIsAllowedAsync(app, Url("https://other.internal", Exposure.Internal), null, null);
        await Assert.ThrowsAsync<DomainException>(() => _rules.EnsureUrlIsAllowedAsync(app, Url("https://dta.noteu.example.com", Exposure.External), null, null));
        await _rules.EnsureUrlIsAllowedAsync(App("DTA", _us), Url("https://anything.test", Exposure.External), null, null);
    }

    [Fact]
    public async Task An_external_url_recorded_before_the_zone_had_a_domain_may_stay()
    {
        _eu.SetExternalDomain(ExternalDomain.Create("eu.example.com"));
        var app = App("DTA", _eu);
        var old = Url("https://old.test", Exposure.External);

        await _rules.EnsureUrlIsAllowedAsync(app, old with { Environment = DeploymentEnvironment.Test }, EndpointId.New(), before: old);
        await Assert.ThrowsAsync<DomainException>(() => _rules.EnsureUrlIsAllowedAsync(app, Url("https://new.test", Exposure.External), EndpointId.New(), before: old));
        await Assert.ThrowsAsync<DomainException>(() => _rules.EnsureUrlIsAllowedAsync(app, old, EndpointId.New(), before: Url("https://old.test", Exposure.Internal)));
    }

    [Fact]
    public async Task Dependencies_stay_in_the_zone_and_may_form_a_cycle()
    {
        var (a, b, elsewhere) = (App("A", _eu), App("B", _eu), App("A", _us));

        await _rules.EnsureDependencyIsAllowedAsync(a, b.Id);
        a.DependOn(b.Id);
        await _rules.EnsureDependencyIsAllowedAsync(b, a.Id);
        await Assert.ThrowsAsync<DomainException>(() => _rules.EnsureDependencyIsAllowedAsync(a, elsewhere.Id));
        await Assert.ThrowsAsync<DomainException>(() => _rules.EnsureDependencyIsAllowedAsync(a, BusinessApplicationId.New()));
    }
}
