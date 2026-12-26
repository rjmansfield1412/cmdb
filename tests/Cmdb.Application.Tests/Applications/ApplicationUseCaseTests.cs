using Cmdb.Application.Applications;
using Cmdb.Application.Catalog;
using Cmdb.Application.VirtualMachines;
using Cmdb.Application.Zones;
using Cmdb.Domain.Audit;
using Cmdb.Domain.Catalog;
using Cmdb.Domain.Common;
using Cmdb.Domain.Identity;
using Cmdb.Domain.Inventory;

namespace Cmdb.Application.Tests.Applications;

/// <summary>Application use cases, and what VM, software and application changes do to the applications that rely on them.</summary>
public class ApplicationUseCaseTests
{
    private readonly FakeCmdb _db = new();
    private Guid _os;

    public ApplicationUseCaseTests()
    {
        var rob = User.Create(Username.Create("Rob"));
        _db.Users.Add(rob);
        _db.UserId = rob.Id;
    }

    private async Task<Guid> ZoneAsync(string name) => (await _db.ZoneCases.CreateAsync(new ZoneInput(name, null))).Id;

    private async Task<Guid> AppAsync(string name, Guid zone) =>
        (await _db.ApplicationCases.CreateAsync(new CreateApplicationInput(name, zone, null, null))).Id;

    private async Task<Guid> VmAsync(string name, Guid zone, DeploymentEnvironment environment = DeploymentEnvironment.Production)
    {
        if (_os == default)
        {
            _os = (await _db.OsCases.CreateAsync(new OsEntryInput(OsFamily.Linux, "Red Hat", "RHEL", null, "9", null, null))).Id;
        }

        return (await _db.VmCases.RegisterAsync(new RegisterVmInput(name, zone, environment, _os, null, null, null))).Id;
    }

    private async Task<Guid> TeamAsync(string name) => (await _db.TeamCases.CreateAsync(new TeamInput(name, null))).Id;

    private async Task<Guid> ComponentAsync(Guid app, string name, Guid? product = null) =>
        (await _db.ApplicationCases.AddComponentAsync(app, new ComponentInput(name, ComponentType.Other, product))).ComponentId;

    /// <summary>Runs a change and returns the audit entries it wrote, checking it saved exactly once.</summary>
    private async Task<List<AuditEntry>> AuditOfAsync(Func<Task> change)
    {
        var (entries, saves) = (_db.Audit.Count, _db.Saves);
        await change();
        Assert.Equal(saves + 1, _db.Saves);
        return _db.Audit.Skip(entries).ToList();
    }

    [Fact]
    public async Task An_endpoint_lists_only_the_vms_in_its_environment()
    {
        var zone = await ZoneAsync("EU");
        var app = await AppAsync("DTA", zone);
        var web = await ComponentAsync(app, "Web");
        await _db.ApplicationCases.PlaceComponentAsync(app, web, new PlacementInput(await VmAsync("prod-1", zone), null));
        await _db.ApplicationCases.PlaceComponentAsync(app, web, new PlacementInput(await VmAsync("test-1", zone, DeploymentEnvironment.Test), null));
        await _db.ApplicationCases.AddEndpointAsync(app, web, new EndpointInput("https://dta.eu.example.com", Exposure.External, DeploymentEnvironment.Production, null));
        var (_, dto) = await _db.ApplicationCases.AddEndpointAsync(app, web, new EndpointInput("https://test.dta.eu.example.com", Exposure.External, DeploymentEnvironment.Test, null));

        var component = Assert.Single(dto.Components);
        Assert.Equal(["prod-1", "test-1"], component.Placements.Select(p => p.VirtualMachineName));
        Assert.Equal(["prod-1"], component.Endpoints.Single(e => e.Environment == DeploymentEnvironment.Production).VirtualMachines.Select(v => v.Name));
        Assert.Equal(["test-1"], component.Endpoints.Single(e => e.Environment == DeploymentEnvironment.Test).VirtualMachines.Select(v => v.Name));
    }

    [Fact]
    public async Task Every_change_to_an_application_writes_one_entry_against_it()
    {
        var zone = await ZoneAsync("EU");
        var vm = await VmAsync("vm-1", zone);
        var other = await AppAsync("Elastic", zone);
        var team = await TeamAsync("New team");
        var cases = _db.ApplicationCases;
        Guid app = default, web = default, placement = default, endpoint = default;
        var changes = new (string Summary, Func<Task> Change)[]
        {
            ("Created", async () => app = await AppAsync("DTA", zone)),
            ("Renamed", () => cases.RenameAsync(app, new RenameApplicationInput("DTA 2"))),
            ("Owner and description changed", () => cases.UpdateDetailsAsync(app, new UpdateApplicationDetailsInput(team, "x"))),
            ("Added component Web", async () => web = await ComponentAsync(app, "Web")),
            ("Changed component Web UI", () => cases.UpdateComponentAsync(app, web, new ComponentInput("Web UI", ComponentType.Web, null))),
            ("Placed Web UI on vm-1", async () => placement = (await cases.PlaceComponentAsync(app, web, new PlacementInput(vm, null))).PlacementId),
            ("Changed the software link of Web UI on vm-1", () => cases.LinkPlacementAsync(app, web, placement, new LinkPlacementInput(null))),
            ("Added endpoint https://a.test", async () => endpoint = (await cases.AddEndpointAsync(app, web, new EndpointInput("https://a.test", Exposure.Internal, DeploymentEnvironment.Test, null))).EndpointId),
            ("Changed endpoint https://b.test", () => cases.UpdateEndpointAsync(app, web, endpoint, new EndpointInput("https://b.test", Exposure.Internal, DeploymentEnvironment.Test, null))),
            ("Removed endpoint https://b.test", () => cases.RemoveEndpointAsync(app, web, endpoint)),
            ("Removed Web UI from vm-1", () => cases.RemovePlacementAsync(app, web, placement)),
            ("Added dependency on Elastic", () => cases.AddDependencyAsync(app, new DependencyInput(other))),
            ("Removed dependency on Elastic", () => cases.RemoveDependencyAsync(app, other)),
            ("Removed component Web UI", () => cases.RemoveComponentAsync(app, web)),
            ("Deleted", () => cases.DeleteAsync(app)),
        };

        foreach (var (summary, change) in changes)
        {
            var entry = Assert.Single(await AuditOfAsync(change));
            Assert.Equal((summary, AuditItemType.Application, app), (entry.Summary, entry.ItemType, entry.ItemId));
        }
    }

    [Fact]
    public async Task A_refused_change_saves_and_records_nothing()
    {
        var (eu, us) = (await ZoneAsync("EU"), await ZoneAsync("US"));
        var app = await AppAsync("DTA", eu);
        var web = await ComponentAsync(app, "Web");
        var elsewhere = await VmAsync("us-1", us);
        var (entries, saves) = (_db.Audit.Count, _db.Saves);

        await Assert.ThrowsAsync<DomainConflictException>(() => AppAsync("dta", eu));
        await Assert.ThrowsAsync<DomainException>(() => AppAsync("X", Guid.NewGuid()));
        await Assert.ThrowsAsync<DomainException>(() => _db.ApplicationCases.PlaceComponentAsync(app, web, new PlacementInput(elsewhere, null)));
        await Assert.ThrowsAsync<NotFoundException>(() => _db.ApplicationCases.PlaceComponentAsync(app, Guid.NewGuid(), new PlacementInput(elsewhere, null)));
        await Assert.ThrowsAsync<NotFoundException>(() => _db.ApplicationCases.RemovePlacementAsync(app, web, Guid.NewGuid()));
        await Assert.ThrowsAsync<NotFoundException>(() => _db.ApplicationCases.RemoveEndpointAsync(app, web, Guid.NewGuid()));
        await Assert.ThrowsAsync<NotFoundException>(() => _db.ApplicationCases.RemoveDependencyAsync(app, Guid.NewGuid()));
        await Assert.ThrowsAsync<NotFoundException>(() => _db.ApplicationCases.GetAsync(Guid.NewGuid()));

        Assert.Equal((entries, saves), (_db.Audit.Count, _db.Saves));
        Assert.Empty(_db.PendingAudit);
    }

    [Fact]
    public async Task Deleting_a_vm_removes_placements_and_flags_only_the_applications_on_it()
    {
        var zone = await ZoneAsync("EU");
        var vm = await VmAsync("vm-db01", zone);
        var app = await AppAsync("DTA", zone);
        var bystander = await AppAsync("Other", zone);
        await _db.ApplicationCases.PlaceComponentAsync(app, await ComponentAsync(app, "Database"), new PlacementInput(vm, null));

        var entries = await AuditOfAsync(() => _db.VmCases.DeleteAsync(vm));

        Assert.Equal([(AuditItemType.Application, AuditAction.Updated, "Needs review: vm-db01 was deleted"), (AuditItemType.VirtualMachine, AuditAction.Deleted, "Deleted")],
            entries.Select(e => (e.ItemType, e.Action, e.Summary)));
        var dto = await _db.ApplicationCases.GetAsync(app);
        var reason = Assert.Single(dto.ReviewReasons);
        Assert.Equal(("vm-db01 was deleted. Database has no VMs left in Production.", "Rob", _db.Clock.GetUtcNow()), (reason.What, reason.By, reason.At));
        Assert.True(dto.NeedsReview);
        Assert.Empty(dto.Components.Single().Placements);
        Assert.False((await _db.ApplicationCases.GetAsync(bystander)).NeedsReview);
    }

    [Fact]
    public async Task Only_a_real_environment_change_flags_the_application()
    {
        var zone = await ZoneAsync("EU");
        var vm = await VmAsync("vm-1", zone, DeploymentEnvironment.Staging);
        var app = await AppAsync("DTA", zone);
        await _db.ApplicationCases.PlaceComponentAsync(app, await ComponentAsync(app, "Web"), new PlacementInput(vm, null));

        await AuditOfAsync(() => _db.VmCases.ChangeEnvironmentAsync(vm, new ChangeEnvironmentInput(DeploymentEnvironment.Staging)));
        Assert.False((await _db.ApplicationCases.GetAsync(app)).NeedsReview);

        var entries = await AuditOfAsync(() => _db.VmCases.ChangeEnvironmentAsync(vm, new ChangeEnvironmentInput(DeploymentEnvironment.Production)));
        Assert.Contains(entries, e => e.Summary == "Needs review: vm-1 changed environment");
        var dto = await _db.ApplicationCases.GetAsync(app);
        Assert.Equal("vm-1 moved from Staging to Production. It runs Web. Web has no VMs left in Staging.", Assert.Single(dto.ReviewReasons).What);
        Assert.Single(dto.Components.Single().Placements);
    }

    [Fact]
    public async Task Losing_the_last_production_vm_is_said_even_if_a_test_vm_remains()
    {
        var zone = await ZoneAsync("EU");
        var (first, second, test) = (await VmAsync("prod-1", zone), await VmAsync("prod-2", zone), await VmAsync("test-1", zone, DeploymentEnvironment.Test));
        var app = await AppAsync("DTA", zone);
        var web = await ComponentAsync(app, "Web");
        foreach (var vm in new[] { first, second, test })
        {
            await _db.ApplicationCases.PlaceComponentAsync(app, web, new PlacementInput(vm, null));
        }

        await _db.VmCases.ChangeEnvironmentAsync(first, new ChangeEnvironmentInput(DeploymentEnvironment.Staging));
        await _db.VmCases.DeleteAsync(second);

        Assert.Equal(["prod-1 moved from Production to Staging. It runs Web.", "prod-2 was deleted. Web has no VMs left in Production."],
            _db.Applications.Single().ReviewReasons.Select(r => r.What));
    }

    [Fact]
    public async Task Owners_are_teams_that_exist_or_nobody()
    {
        var zone = await ZoneAsync("EU");
        var (vm, app) = (await VmAsync("vm-1", zone), await AppAsync("DTA", zone));
        var team = await TeamAsync("Payments");

        Assert.Equal(new TeamReferenceDto(team, "Payments"), (await _db.VmCases.UpdateDetailsAsync(vm, new UpdateVmDetailsInput(team, null))).Owner);
        Assert.Equal(new TeamReferenceDto(team, "Payments"), (await _db.ApplicationCases.UpdateDetailsAsync(app, new UpdateApplicationDetailsInput(team, null))).Owner);
        await Assert.ThrowsAsync<DomainConflictException>(() => _db.TeamCases.DeleteAsync(team));

        await _db.TeamCases.UpdateAsync(team, new TeamInput("Cards", null));
        Assert.Equal("Cards", (await _db.VmCases.GetAsync(vm)).Owner!.Name);

        var saves = _db.Saves;
        var missing = Guid.NewGuid();
        await Assert.ThrowsAsync<DomainException>(() => _db.VmCases.UpdateDetailsAsync(vm, new UpdateVmDetailsInput(missing, null)));
        await Assert.ThrowsAsync<DomainException>(() => _db.VmCases.RegisterAsync(new RegisterVmInput("vm-2", zone, DeploymentEnvironment.Test, _os, null, missing, null)));
        await Assert.ThrowsAsync<DomainException>(() => _db.ApplicationCases.UpdateDetailsAsync(app, new UpdateApplicationDetailsInput(missing, null)));
        await Assert.ThrowsAsync<DomainException>(() => _db.ApplicationCases.CreateAsync(new CreateApplicationInput("X", zone, missing, null)));
        Assert.Equal(saves, _db.Saves);
    }

    [Fact]
    public async Task Catalogue_entries_say_how_many_things_use_them()
    {
        var zone = await ZoneAsync("EU");
        var vm = await VmAsync("vm-1", zone);
        await VmAsync("vm-2", zone);
        var redis = (await _db.ProductCases.CreateAsync(new ProductInput(null, "Redis", ProductType.Database))).Id;
        Assert.Equal(new CatalogUsageDto(0, 0), await _db.ProductCases.GetUsageAsync(redis));

        await _db.VmCases.InstallSoftwareAsync(vm, new InstallSoftwareInput(redis, "7.2", null));
        await ComponentAsync(await AppAsync("DTA", zone), "Cache", redis);

        Assert.Equal(new CatalogUsageDto(1, 1), await _db.ProductCases.GetUsageAsync(redis));
        Assert.Equal(new CatalogUsageDto(2, 0), await _db.OsCases.GetUsageAsync(_os));
        await Assert.ThrowsAsync<NotFoundException>(() => _db.ProductCases.GetUsageAsync(Guid.NewGuid()));
        await Assert.ThrowsAsync<NotFoundException>(() => _db.OsCases.GetUsageAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task Uninstalling_software_flags_the_application_but_upgrading_it_does_not()
    {
        var zone = await ZoneAsync("EU");
        var vm = await VmAsync("vm-1", zone);
        var redis = (await _db.ProductCases.CreateAsync(new ProductInput(null, "Redis", ProductType.Database))).Id;
        var (software, _) = await _db.VmCases.InstallSoftwareAsync(vm, new InstallSoftwareInput(redis, "7.2", null));
        var app = await AppAsync("DTA", zone);
        await _db.ApplicationCases.PlaceComponentAsync(app, await ComponentAsync(app, "Cache", redis), new PlacementInput(vm, software));

        await AuditOfAsync(() => _db.VmCases.UpdateSoftwareAsync(vm, software, new UpdateSoftwareInput("7.4", "/opt/redis")));
        var before = await _db.ApplicationCases.GetAsync(app);
        Assert.False(before.NeedsReview);
        Assert.Equal(("Redis", "7.4"), (before.Components.Single().Placements.Single().Software!.ProductName, before.Components.Single().Placements.Single().Software!.Version));

        await AuditOfAsync(() => _db.VmCases.UninstallSoftwareAsync(vm, software));
        var after = await _db.ApplicationCases.GetAsync(app);
        Assert.Equal("Redis 7.4 was uninstalled from vm-1. It was used by Cache.", Assert.Single(after.ReviewReasons).What);
        Assert.Null(after.Components.Single().Placements.Single().Software);
    }

    [Fact]
    public async Task Deleting_an_application_flags_the_ones_that_depended_on_it()
    {
        var zone = await ZoneAsync("EU");
        var (elastic, portal) = (await AppAsync("Elastic", zone), await AppAsync("Portal", zone));
        await _db.ApplicationCases.AddDependencyAsync(portal, new DependencyInput(elastic));
        Assert.Equal(["Portal"], (await _db.ApplicationCases.GetAsync(elastic)).UsedBy.Select(a => a.Name));

        var entries = await AuditOfAsync(() => _db.ApplicationCases.DeleteAsync(elastic));

        Assert.Equal(2, entries.Count);
        var dto = await _db.ApplicationCases.GetAsync(portal);
        Assert.Empty(dto.DependsOn);
        Assert.StartsWith("Elastic,", Assert.Single(dto.ReviewReasons).What, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Marking_as_reviewed_clears_what_was_seen_and_is_recorded_once()
    {
        var zone = await ZoneAsync("EU");
        var (elastic, portal) = (await AppAsync("Elastic", zone), await AppAsync("Portal", zone));
        await _db.ApplicationCases.AddDependencyAsync(portal, new DependencyInput(elastic));
        await _db.ApplicationCases.DeleteAsync(elastic);
        var seen = (await _db.ApplicationCases.GetAsync(portal)).ReviewReasons.Select(r => r.Id).ToList();

        var entry = Assert.Single(await AuditOfAsync(() => _db.ApplicationCases.MarkReviewedAsync(portal, new ReviewInput(seen))));
        Assert.Equal("Marked as reviewed", entry.Summary);
        Assert.False((await _db.ApplicationCases.GetAsync(portal)).NeedsReview);

        var saves = _db.Saves;
        await _db.ApplicationCases.MarkReviewedAsync(portal, new ReviewInput(seen));
        Assert.Equal(saves, _db.Saves);
        await Assert.ThrowsAsync<DomainException>(() => _db.ApplicationCases.MarkReviewedAsync(portal, new ReviewInput(null)));
    }

    [Fact]
    public async Task Copying_to_another_zone_takes_what_can_be_shared_and_lists_the_rest()
    {
        var (eu, us) = (await ZoneAsync("EU"), await ZoneAsync("US West"));
        var (elastic, billing, dta) = (await AppAsync("Elastic", eu), await AppAsync("Billing", eu), await AppAsync("DTA", eu));
        var usElastic = await AppAsync("ELASTIC", us);
        await _db.ApplicationCases.AddDependencyAsync(dta, new DependencyInput(elastic));
        await _db.ApplicationCases.AddDependencyAsync(dta, new DependencyInput(billing));
        var redis = (await _db.ProductCases.CreateAsync(new ProductInput(null, "Redis", ProductType.Database))).Id;
        var web = await ComponentAsync(dta, "Web", redis);
        await _db.ApplicationCases.PlaceComponentAsync(dta, web, new PlacementInput(await VmAsync("eu-1", eu), null));
        foreach (var (url, exposure) in new[] { ("https://dta.eu.example.com", Exposure.External), ("https://dta.internal", Exposure.Internal), ("https://taken.internal", Exposure.Internal) })
        {
            await _db.ApplicationCases.AddEndpointAsync(dta, web, new EndpointInput(url, exposure, DeploymentEnvironment.Test, "Site"));
        }

        await _db.ApplicationCases.AddEndpointAsync(usElastic, await ComponentAsync(usElastic, "Node"), new EndpointInput("https://taken.internal", Exposure.Internal, DeploymentEnvironment.Production, null));

        var team = await TeamAsync("Apps team");
        await _db.ApplicationCases.UpdateDetailsAsync(dta, new UpdateApplicationDetailsInput(team, null));

        CopiedApplicationDto copy = null!;
        var entry = Assert.Single(await AuditOfAsync(async () => copy = await _db.CopyCases.CopyAsync(dta, new CopyApplicationInput(us))));

        Assert.Equal((AuditAction.Created, "Copied from EU", copy.Application.Id), (entry.Action, entry.Summary, entry.ItemId));
        Assert.Equal(("DTA", "US West", new TeamReferenceDto(team, "Apps team")), (copy.Application.Name, copy.Application.Zone.Name, copy.Application.Owner));
        var component = Assert.Single(copy.Application.Components);
        Assert.Equal(("Web", (Guid?)redis, 0), (component.Name, component.Product?.Id, component.Placements.Count));
        var endpoint = Assert.Single(component.Endpoints);
        Assert.Equal(("https://dta.internal", DeploymentEnvironment.Test, "Site"), (endpoint.Url, endpoint.Environment, endpoint.SiteName));
        Assert.Equal([usElastic], copy.Application.DependsOn.Select(d => d.Id));
        Assert.Equal(["Billing"], copy.DependenciesLeftOut);
        Assert.Equal([("https://dta.eu.example.com", UrlLeftOutReason.External), ("https://taken.internal", UrlLeftOutReason.AlreadyUsed)], copy.UrlsLeftOut.Select(u => (u.Url, u.Reason)));

        await Assert.ThrowsAsync<DomainConflictException>(() => _db.CopyCases.CopyAsync(dta, new CopyApplicationInput(us)));
        await Assert.ThrowsAsync<DomainException>(() => _db.CopyCases.CopyAsync(dta, new CopyApplicationInput(Guid.NewGuid())));
    }

    [Fact]
    public async Task Impact_of_a_vm_lists_what_runs_on_it_then_what_depends_on_that()
    {
        var zone = await ZoneAsync("EU");
        var (elastic, portal, billing) = (await AppAsync("Elastic", zone), await AppAsync("Portal", zone), await AppAsync("Billing", zone));
        await _db.ApplicationCases.AddDependencyAsync(portal, new DependencyInput(elastic));
        await _db.ApplicationCases.AddDependencyAsync(billing, new DependencyInput(portal));
        var (vm, second) = (await VmAsync("es-1", zone, DeploymentEnvironment.Test), await VmAsync("es-2", zone));
        var node = await ComponentAsync(elastic, "Node");
        await _db.ApplicationCases.PlaceComponentAsync(elastic, node, new PlacementInput(vm, null));
        await _db.ApplicationCases.PlaceComponentAsync(elastic, node, new PlacementInput(second, null));
        await _db.ApplicationCases.PlaceComponentAsync(elastic, node, new PlacementInput(await VmAsync("es-3", zone, DeploymentEnvironment.Test), null));

        var impact = await _db.ImpactCases.GetVirtualMachineImpactAsync(vm);

        Assert.Equal(DeploymentEnvironment.Test, impact.Environment);
        var placed = Assert.Single(impact.Placed);
        Assert.Equal(("Elastic", "Node", 1), (placed.Name, placed.Components.Single().Name, placed.Components.Single().OthersInEnvironment));
        Assert.Equal(["Portal", "Billing"], impact.Indirect.Select(a => a.Name));
        Assert.Equal(["Portal", "Elastic"], impact.Indirect[1].Through.Select(a => a.Name));

        var fromApplication = await _db.ImpactCases.GetApplicationImpactAsync(elastic);
        Assert.Equal([("Portal", 0), ("Billing", 1)], fromApplication.Affected.Select(a => (a.Name, a.Through.Count)));
        await Assert.ThrowsAsync<NotFoundException>(() => _db.ImpactCases.GetVirtualMachineImpactAsync(Guid.NewGuid()));
        await Assert.ThrowsAsync<NotFoundException>(() => _db.ImpactCases.GetApplicationImpactAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task A_zones_external_domain_is_set_and_cleared_without_touching_its_name()
    {
        var (eu, us) = (await ZoneAsync("EU"), await ZoneAsync("US"));

        var entry = Assert.Single(await AuditOfAsync(() => _db.ZoneCases.SetExternalDomainAsync(eu, new ExternalDomainInput("EU.example.com"))));
        Assert.Equal((AuditItemType.AvailabilityZone, "External domain changed"), (entry.ItemType, entry.Summary));
        await Assert.ThrowsAsync<DomainConflictException>(() => _db.ZoneCases.SetExternalDomainAsync(us, new ExternalDomainInput("eu.example.com")));

        var renamed = await _db.ZoneCases.UpdateAsync(eu, new ZoneInput("Europe", null));
        Assert.Equal(("Europe", "eu.example.com"), (renamed.Name, renamed.ExternalDomain));
        Assert.Null((await _db.ZoneCases.SetExternalDomainAsync(eu, new ExternalDomainInput(null))).ExternalDomain);
    }

    [Fact]
    public async Task The_longest_names_and_urls_can_be_recorded()
    {
        static string Long(int length, char c = 'x') => new(c, length);
        var zone = await ZoneAsync(Long(AvailabilityZoneName.MaxLength));
        var vm = await VmAsync(Long(MachineName.MaxLength), zone);
        var product = (await _db.ProductCases.CreateAsync(new ProductInput(null, Long(ProductCatalogEntry.NameMaxLength), ProductType.Other))).Id;
        var (software, _) = await _db.VmCases.InstallSoftwareAsync(vm, new InstallSoftwareInput(product, Long(SoftwareVersion.MaxLength, '1'), null));
        var (app, other) = (await AppAsync(Long(ApplicationName.MaxLength), zone), await AppAsync(Long(ApplicationName.MaxLength, 'y'), zone));
        var component = await ComponentAsync(app, Long(ApplicationComponent.NameMaxLength));
        await _db.ApplicationCases.AddDependencyAsync(app, new DependencyInput(other));
        await _db.ApplicationCases.PlaceComponentAsync(app, component, new PlacementInput(vm, software));
        const string prefix = "https://a.test/";
        var (endpoint, _) = await _db.ApplicationCases.AddEndpointAsync(app, component, new EndpointInput(prefix + Long(EndpointUrl.MaxLength - prefix.Length), Exposure.Internal, DeploymentEnvironment.Test, null));
        await _db.ApplicationCases.RemoveEndpointAsync(app, component, endpoint);

        await _db.VmCases.UninstallSoftwareAsync(vm, software);
        await _db.VmCases.ChangeEnvironmentAsync(vm, new ChangeEnvironmentInput(DeploymentEnvironment.Development));
        await _db.VmCases.DeleteAsync(vm);
        await _db.ApplicationCases.DeleteAsync(other);

        Assert.Equal(4, (await _db.ApplicationCases.GetAsync(app)).ReviewReasons.Count);
    }
}
