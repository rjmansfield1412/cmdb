using Cmdb.Domain.Catalog;
using Cmdb.Domain.Common;
using Cmdb.Domain.Inventory;
using static Cmdb.Domain.Tests.TestData;

namespace Cmdb.Domain.Tests.Inventory;

public class VirtualMachineTests
{
    private static readonly ProductCatalogEntryId Iis = ProductCatalogEntryId.New();
    private static readonly ProductCatalogEntryId Tomcat = ProductCatalogEntryId.New();

    private static SoftwareInstallation Install(ProductCatalogEntryId product, string version, string? path = null) =>
        new(product, SoftwareVersion.Create(version), path);

    [Fact]
    public void Register_sets_details()
    {
        var zone = AvailabilityZoneId.New();
        var os = OsCatalogEntryId.New();
        var owner = TeamId.New();

        var vm = NewVm(zone: zone, os: os, owner: owner, environment: DeploymentEnvironment.Staging);

        Assert.NotEqual(Guid.Empty, vm.Id.Value);
        Assert.Equal("web-01", vm.Name.Value);
        Assert.Equal(zone, vm.AvailabilityZoneId);
        Assert.Equal(DeploymentEnvironment.Staging, vm.Environment);
        Assert.Equal(os, vm.OperatingSystemId);
        Assert.Equal("20348.2849", vm.OperatingSystemBuild);
        Assert.Equal(((TeamId?)owner, "Public web server"), (vm.OwnerId, vm.Description));
        Assert.Empty(vm.InstalledSoftware);
    }

    [Fact]
    public void Zone_environment_and_operating_system_are_required()
    {
        var name = MachineName.Create("x");

        Assert.Throws<DomainException>(() => VirtualMachine.Register(name, default, DeploymentEnvironment.Test, OsCatalogEntryId.New(), null, null, null));
        Assert.Throws<DomainException>(() => VirtualMachine.Register(name, AvailabilityZoneId.New(), (DeploymentEnvironment)0, OsCatalogEntryId.New(), null, null, null));
        Assert.Throws<DomainException>(() => VirtualMachine.Register(name, AvailabilityZoneId.New(), DeploymentEnvironment.Test, default, null, null, null));

        var vm = NewVm();
        Assert.Throws<DomainException>(() => vm.ChangeEnvironment((DeploymentEnvironment)42));
        Assert.Throws<DomainException>(() => vm.ChangeOperatingSystem(default, null));
    }

    [Fact]
    public void Optional_text_is_trimmed_blank_becomes_null_and_length_is_limited()
    {
        var vm = VirtualMachine.Register(MachineName.Create("x"), AvailabilityZoneId.New(), DeploymentEnvironment.Development, OsCatalogEntryId.New(), " ", null, " ");

        Assert.Null(vm.OperatingSystemBuild);
        Assert.Null(vm.OwnerId);
        Assert.Null(vm.Description);
        Assert.Throws<DomainException>(() => vm.UpdateDetails(null, new string('d', 1001)));
        Assert.Throws<DomainException>(() => vm.ChangeOperatingSystem(OsCatalogEntryId.New(), new string('b', 101)));
    }

    [Fact]
    public void Rename_and_change_environment_os_and_details()
    {
        var vm = NewVm();
        var zone = vm.AvailabilityZoneId;
        var os = OsCatalogEntryId.New();

        vm.Rename(MachineName.Create("web-02"));
        vm.ChangeEnvironment(DeploymentEnvironment.Test);
        vm.ChangeOperatingSystem(os, " 5.14.0-427.el9 ");
        var owner = TeamId.New();
        vm.UpdateDetails(owner, "Staging box");

        Assert.Equal("web-02", vm.Name.Value);
        Assert.Equal(zone, vm.AvailabilityZoneId);
        Assert.Equal(DeploymentEnvironment.Test, vm.Environment);
        Assert.Equal((os, "5.14.0-427.el9"), (vm.OperatingSystemId, vm.OperatingSystemBuild));
        Assert.Equal(((TeamId?)owner, "Staging box"), (vm.OwnerId, vm.Description));
    }

    [Fact]
    public void The_owner_can_be_cleared_but_not_left_blank_by_mistake()
    {
        var vm = NewVm(owner: TeamId.New());

        Assert.Throws<DomainException>(() => vm.UpdateDetails(default(TeamId), null));
        Assert.NotNull(vm.OwnerId);
        vm.UpdateDetails(null, null);
        Assert.Null(vm.OwnerId);
    }

    [Fact]
    public void Install_software_adds_it_to_the_inventory()
    {
        var vm = NewVm();

        var id = vm.InstallSoftware(Install(Iis, "10.0", @" C:\inetpub "));

        var installed = Assert.Single(vm.InstalledSoftware);
        Assert.Equal(id, installed.Id);
        Assert.Equal(Iis, installed.ProductId);
        Assert.Equal("10.0", installed.Version.Value);
        Assert.Equal(@"C:\inetpub", installed.InstallPath);
    }

    [Fact]
    public void Same_product_and_version_cannot_be_installed_twice_but_other_versions_can()
    {
        var vm = NewVm();
        vm.InstallSoftware(Install(Tomcat, "9.0"));
        vm.InstallSoftware(Install(Tomcat, "10.1"));
        vm.InstallSoftware(Install(Iis, "9.0"));

        var ex = Assert.Throws<DomainException>(() => vm.InstallSoftware(Install(Tomcat, "9.0")));
        Assert.Contains("already installed", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(3, vm.InstalledSoftware.Count);
    }

    [Fact]
    public void Installation_is_validated()
    {
        var vm = NewVm();

        Assert.Throws<DomainException>(() => vm.InstallSoftware(Install(default, "1.0")));
        Assert.Throws<DomainException>(() => vm.InstallSoftware(Install(Iis, "1.0", new string('p', 401))));
    }

    [Fact]
    public void Update_software_changes_it_and_keeps_the_duplicate_rule()
    {
        var vm = NewVm();
        var old = vm.InstallSoftware(Install(Tomcat, "9.0"));
        var newer = vm.InstallSoftware(Install(Tomcat, "10.1"));

        vm.UpdateSoftware(newer, SoftwareVersion.Create("10.1"), "/opt/tomcat"); // same version, new path: fine
        vm.UpdateSoftware(old, SoftwareVersion.Create("9.0.98"), null);

        Assert.Equal("9.0.98", vm.InstalledSoftware.Single(s => s.Id == old).Version.Value);
        Assert.Equal("/opt/tomcat", vm.InstalledSoftware.Single(s => s.Id == newer).InstallPath);
        Assert.Throws<DomainException>(() => vm.UpdateSoftware(old, SoftwareVersion.Create("10.1"), null));
        Assert.Equal(Tomcat, vm.InstalledSoftware.Single(s => s.Id == old).ProductId);
    }

    [Fact]
    public void Uninstall_software_removes_it()
    {
        var vm = NewVm();
        var id = vm.InstallSoftware(Install(Iis, "10.0"));

        vm.UninstallSoftware(id);

        Assert.Empty(vm.InstalledSoftware);
    }

    [Fact]
    public void Unknown_installation_ids_are_rejected()
    {
        var vm = NewVm();

        Assert.Throws<DomainException>(() => vm.UninstallSoftware(InstalledSoftwareId.New()));
        Assert.Throws<DomainException>(() => vm.UpdateSoftware(InstalledSoftwareId.New(), SoftwareVersion.Create("10.0"), null));
    }

    [Fact]
    public void Referenced_products_lists_each_product_once()
    {
        var vm = NewVm();
        vm.InstallSoftware(Install(Tomcat, "9.0"));
        vm.InstallSoftware(Install(Tomcat, "10.1"));
        vm.InstallSoftware(Install(Iis, "10.0"));

        Assert.Equal(2, vm.ReferencedProducts.Count);
        Assert.Contains(Iis, vm.ReferencedProducts);
        Assert.Contains(Tomcat, vm.ReferencedProducts);
    }
}
