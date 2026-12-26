using Cmdb.Domain.Catalog;
using Cmdb.Domain.Common;
using Cmdb.Domain.Inventory;

namespace Cmdb.Domain.Tests.Inventory;

public class BusinessApplicationTests
{
    private static readonly ChangeStamp Now = new(new DateTimeOffset(2026, 12, 21, 9, 0, 0, TimeSpan.Zero), "Rob");
    private static readonly TeamId Owner = TeamId.New();

    private static BusinessApplication Dta() =>
        BusinessApplication.Create(ApplicationName.Create("DTA"), AvailabilityZoneId.New(), Owner, "Tenant app");

    private static EndpointDetails Url(string url, Exposure exposure = Exposure.Internal, DeploymentEnvironment environment = DeploymentEnvironment.Production, string? site = null) =>
        new(EndpointUrl.Create(url), exposure, environment, site);

    [Fact]
    public void Names_ignore_case_and_are_limited()
    {
        Assert.Equal(ApplicationName.Create("DTA"), ApplicationName.Create(" dta "));
        Assert.Throws<DomainException>(() => ApplicationName.Create(" "));
        Assert.Throws<DomainException>(() => ApplicationName.Create(new string('x', ApplicationName.MaxLength + 1)));
    }

    [Fact]
    public void Create_requires_a_zone_and_keeps_its_details()
    {
        var app = Dta();
        Assert.Equal(("DTA", (TeamId?)Owner, "Tenant app"), (app.Name.Value, app.OwnerId, app.Description));
        Assert.False(app.NeedsReview);
        Assert.Throws<DomainException>(() => BusinessApplication.Create(ApplicationName.Create("DTA"), default, null, null));
    }

    [Fact]
    public void The_owner_can_be_changed_or_cleared()
    {
        var app = Dta();
        var other = TeamId.New();

        app.UpdateDetails(other, null);
        Assert.Equal(other, app.OwnerId);
        app.UpdateDetails(null, null);
        Assert.Null(app.OwnerId);
        Assert.Throws<DomainException>(() => app.UpdateDetails(default(TeamId), null));
    }

    [Fact]
    public void Component_names_are_unique_ignoring_case()
    {
        var app = Dta();
        var web = app.AddComponent("Front end", ComponentType.Web, null);
        var api = app.AddComponent("Back end", ComponentType.Api, null);

        Assert.Throws<DomainConflictException>(() => app.AddComponent("FRONT END", ComponentType.Web, null));
        Assert.Throws<DomainConflictException>(() => app.UpdateComponent(api, "front end", ComponentType.Api, null));
        Assert.Throws<DomainException>(() => app.AddComponent("Other", (ComponentType)99, null));
        app.UpdateComponent(web, "FRONT END", ComponentType.Other, ProductCatalogEntryId.New());

        var component = app.Components.Single(c => c.Id == web);
        Assert.Equal(("FRONT END", ComponentType.Other), (component.Name, component.Type));
        Assert.NotNull(component.ProductId);
    }

    [Fact]
    public void Removing_a_component_takes_its_placements_and_endpoints()
    {
        var app = Dta();
        var web = app.AddComponent("Web", ComponentType.Web, null);
        app.PlaceComponent(web, VirtualMachineId.New(), null);
        app.AddEndpoint(web, Url("https://a.internal"));

        app.RemoveComponent(web);

        Assert.Empty(app.Components);
        Assert.Throws<DomainException>(() => app.RemoveComponent(web));
    }

    [Fact]
    public void A_component_is_placed_once_per_vm()
    {
        var app = Dta();
        var web = app.AddComponent("Web", ComponentType.Web, null);
        var vm = VirtualMachineId.New();
        var placement = app.PlaceComponent(web, vm, null);

        Assert.Throws<DomainConflictException>(() => app.PlaceComponent(web, vm, InstalledSoftwareId.New()));
        Assert.Throws<DomainException>(() => app.PlaceComponent(web, default, null));

        var software = InstalledSoftwareId.New();
        app.LinkPlacementToSoftware(web, placement, software);
        Assert.Equal(software, app.Components.Single().Placements.Single().InstalledSoftwareId);
        app.RemovePlacement(web, placement);
        Assert.Empty(app.Components.Single().Placements);
    }

    [Fact]
    public void A_url_is_used_once_in_an_application_even_across_components_and_environments()
    {
        var app = Dta();
        var web = app.AddComponent("Web", ComponentType.Web, null);
        var api = app.AddComponent("Api", ComponentType.Api, null);
        var orders = app.AddEndpoint(web, Url("https://api.internal/orders", site: "Orders"));
        var billing = app.AddEndpoint(api, Url("https://api.internal/billing"));

        Assert.Throws<DomainConflictException>(() => app.AddEndpoint(api, Url("https://API.internal/orders/", environment: DeploymentEnvironment.Test)));
        Assert.Throws<DomainConflictException>(() => app.UpdateEndpoint(api, billing, Url("https://api.internal/orders")));
        app.UpdateEndpoint(web, orders, Url("https://api.internal/orders", Exposure.External, DeploymentEnvironment.Test));

        var endpoint = app.Components.Single(c => c.Id == web).Endpoints.Single();
        Assert.Equal((Exposure.External, DeploymentEnvironment.Test, null), (endpoint.Exposure, endpoint.Environment, endpoint.SiteName));
        app.RemoveEndpoint(api, billing);
        Assert.Empty(app.Components.Single(c => c.Id == api).Endpoints);
    }

    [Fact]
    public void Dependencies_are_never_on_itself_and_never_repeated()
    {
        var app = Dta();
        var other = BusinessApplicationId.New();
        app.DependOn(other);

        Assert.Throws<DomainException>(() => app.DependOn(app.Id));
        Assert.Throws<DomainConflictException>(() => app.DependOn(other));
        app.StopDependingOn(other);
        Assert.Empty(app.Dependencies);
        Assert.Throws<DomainException>(() => app.StopDependingOn(other));
    }

    [Fact]
    public void Losing_a_vm_removes_its_placements_and_says_which_components_have_none_left_in_its_environment()
    {
        var app = Dta();
        var gone = VirtualMachineId.New();
        var stays = VirtualMachineId.New();
        var web = app.AddComponent("Web", ComponentType.Web, null);
        var database = app.AddComponent("Database", ComponentType.Database, null);
        app.PlaceComponent(web, gone, null);
        app.PlaceComponent(web, stays, null);
        app.PlaceComponent(database, gone, null);

        app.LoseVirtualMachine(gone, MachineName.Create("vm-db01"), DeploymentEnvironment.Production, new HashSet<VirtualMachineId> { stays }, Now);

        Assert.True(app.NeedsReview);
        var reason = Assert.Single(app.ReviewReasons);
        Assert.Equal("vm-db01 was deleted. Database has no VMs left in Production. Web lost a placement.", reason.What);
        Assert.Equal((Now.At, "Rob"), (reason.At, reason.By));
        Assert.Equal([stays], app.Components.SelectMany(c => c.Placements).Select(p => p.VirtualMachineId));
    }

    [Fact]
    public void A_component_still_running_elsewhere_has_nothing_left_in_the_lost_environment()
    {
        var app = Dta();
        var (production, test) = (VirtualMachineId.New(), VirtualMachineId.New());
        var web = app.AddComponent("Web", ComponentType.Web, null);
        app.PlaceComponent(web, production, null);
        app.PlaceComponent(web, test, null);

        app.LoseVirtualMachine(production, MachineName.Create("vm-web01"), DeploymentEnvironment.Production, new HashSet<VirtualMachineId>(), Now);

        Assert.Equal("vm-web01 was deleted. Web has no VMs left in Production.", Assert.Single(app.ReviewReasons).What);
    }

    [Fact]
    public void Components_with_nothing_left_are_named_before_the_others()
    {
        var app = Dta();
        var (gone, stays) = (VirtualMachineId.New(), VirtualMachineId.New());
        foreach (var name in new[] { "A", "B", "C", "D" })
        {
            var component = app.AddComponent(name, ComponentType.Other, null);
            app.PlaceComponent(component, gone, null);
            if (name != "D")
            {
                app.PlaceComponent(component, stays, null);
            }
        }

        app.LoseVirtualMachine(gone, MachineName.Create("vm-1"), DeploymentEnvironment.Test, new HashSet<VirtualMachineId> { stays }, Now);

        Assert.Equal("vm-1 was deleted. D has no VMs left in Test. A lost a placement. B lost a placement. 1 more component lost a placement.", Assert.Single(app.ReviewReasons).What);
    }

    [Theory]
    [InlineData(4, 0, "A has no VMs left in Test. B has no VMs left in Test. C has no VMs left in Test. 1 more component has no VMs left in Test.")]
    [InlineData(5, 2, "A has no VMs left in Test. B has no VMs left in Test. C has no VMs left in Test. 2 more components have no VMs left in Test. 2 more components lost a placement.")]
    public void Unnamed_components_with_nothing_left_are_counted_as_such(int gone, int stillRunning, string expected)
    {
        var app = Dta();
        var (lost, stays) = (VirtualMachineId.New(), VirtualMachineId.New());
        for (var i = 0; i < gone + stillRunning; i++)
        {
            var component = app.AddComponent(((char)('A' + i)).ToString(), ComponentType.Other, null);
            app.PlaceComponent(component, lost, null);
            if (i >= gone)
            {
                app.PlaceComponent(component, stays, null);
            }
        }

        app.LoseVirtualMachine(lost, MachineName.Create("vm-1"), DeploymentEnvironment.Test, new HashSet<VirtualMachineId> { stays }, Now);

        Assert.Equal($"vm-1 was deleted. {expected}", Assert.Single(app.ReviewReasons).What);
    }

    [Fact]
    public void A_vm_changing_environment_keeps_its_placements()
    {
        var app = Dta();
        var vm = VirtualMachineId.New();
        app.PlaceComponent(app.AddComponent("Web", ComponentType.Web, null), vm, null);

        app.NoteEnvironmentChange(vm, MachineName.Create("vm-01"), DeploymentEnvironment.Staging, DeploymentEnvironment.Production, new HashSet<VirtualMachineId>(), Now);

        Assert.Equal("vm-01 moved from Staging to Production. It runs Web. Web has no VMs left in Staging.", Assert.Single(app.ReviewReasons).What);
        Assert.Single(app.Components.Single().Placements);
    }

    [Fact]
    public void A_vm_changing_environment_names_only_the_components_with_nothing_left_behind()
    {
        var app = Dta();
        var (moved, stays) = (VirtualMachineId.New(), VirtualMachineId.New());
        foreach (var name in new[] { "Api", "Cache", "Web" })
        {
            var component = app.AddComponent(name, ComponentType.Other, null);
            app.PlaceComponent(component, moved, null);
            if (name == "Web")
            {
                app.PlaceComponent(component, stays, null);
            }
        }

        app.NoteEnvironmentChange(moved, MachineName.Create("vm-01"), DeploymentEnvironment.Staging, DeploymentEnvironment.Production, new HashSet<VirtualMachineId> { stays }, Now);

        Assert.Equal("vm-01 moved from Staging to Production. It runs Api, Cache, Web. Api, Cache have no VMs left in Staging.", Assert.Single(app.ReviewReasons).What);
    }

    [Fact]
    public void Uninstalled_software_is_unlinked_but_the_placement_stays()
    {
        var app = Dta();
        var vm = VirtualMachineId.New();
        var software = InstalledSoftwareId.New();
        app.PlaceComponent(app.AddComponent("Cache", ComponentType.Cache, null), vm, software);

        app.LoseSoftware(software, "Redis 7.2.4", MachineName.Create("vm-01"), Now);

        Assert.Equal("Redis 7.2.4 was uninstalled from vm-01. It was used by Cache.", Assert.Single(app.ReviewReasons).What);
        Assert.Null(app.Components.Single().Placements.Single().InstalledSoftwareId);
    }

    [Fact]
    public void A_deleted_dependency_is_removed_and_noted()
    {
        var app = Dta();
        var elastic = BusinessApplicationId.New();
        app.DependOn(elastic);

        app.LoseDependency(elastic, ApplicationName.Create("Elasticsearch"), Now);

        Assert.Equal("Elasticsearch, which this application depends on, was deleted.", Assert.Single(app.ReviewReasons).What);
        Assert.Empty(app.Dependencies);
    }

    [Fact]
    public void Things_the_application_does_not_use_leave_no_reason()
    {
        var app = Dta();
        app.PlaceComponent(app.AddComponent("Web", ComponentType.Web, null), VirtualMachineId.New(), null);

        app.LoseVirtualMachine(VirtualMachineId.New(), MachineName.Create("x"), DeploymentEnvironment.Test, new HashSet<VirtualMachineId>(), Now);
        app.NoteEnvironmentChange(VirtualMachineId.New(), MachineName.Create("x"), DeploymentEnvironment.Test, DeploymentEnvironment.Staging, new HashSet<VirtualMachineId>(), Now);
        app.LoseSoftware(InstalledSoftwareId.New(), "x", MachineName.Create("x"), Now);
        app.LoseDependency(BusinessApplicationId.New(), ApplicationName.Create("x"), Now);

        Assert.False(app.NeedsReview);
    }

    [Fact]
    public void Marking_as_reviewed_clears_only_the_reasons_seen()
    {
        var app = Dta();
        var (first, second) = (BusinessApplicationId.New(), BusinessApplicationId.New());
        app.DependOn(first);
        app.DependOn(second);
        app.LoseDependency(first, ApplicationName.Create("First"), Now);
        var seen = app.ReviewReasons.Single().Id;
        app.LoseDependency(second, ApplicationName.Create("Second"), Now);

        Assert.True(app.MarkReviewed([seen]));
        Assert.True(app.NeedsReview);
        Assert.StartsWith("Second", app.ReviewReasons.Single().What, StringComparison.Ordinal);
        Assert.False(app.MarkReviewed([seen]));
        Assert.Throws<DomainException>(() => app.MarkReviewed([]));
    }

    [Fact]
    public void The_longest_names_fit_in_a_reason()
    {
        var app = Dta();
        var vm = VirtualMachineId.New();
        var software = InstalledSoftwareId.New();
        for (var i = 0; i < 9; i++)
        {
            app.PlaceComponent(app.AddComponent(i + new string('c', ApplicationComponent.NameMaxLength - 1), ComponentType.Other, null), vm, software);
        }

        var name = MachineName.Create(new string('v', MachineName.MaxLength));
        app.NoteEnvironmentChange(vm, name, DeploymentEnvironment.Development, DeploymentEnvironment.Production, new HashSet<VirtualMachineId>(), Now);
        app.LoseSoftware(software, new string('s', 265), name, Now);
        app.LoseVirtualMachine(vm, name, DeploymentEnvironment.Development, new HashSet<VirtualMachineId>(), Now);

        Assert.Equal(3, app.ReviewReasons.Count);
        Assert.All(app.ReviewReasons, r => Assert.Contains("6 more", r.What, StringComparison.Ordinal));
    }
}
