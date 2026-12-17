using Cmdb.Domain.Common;
using Cmdb.Domain.Inventory;

namespace Cmdb.Domain.Tests.Inventory;

public class VirtualMachineTests
{
    private static VirtualMachine NewVm(string name = "web-01", AvailabilityZoneId? zone = null) =>
        VirtualMachine.Register(MachineName.Create(name), zone ?? AvailabilityZoneId.New(), "Production", "Platform team", "Public web server");

    private static SoftwareComponentDetails Iis(string version = "10.0") =>
        new("IIS", "Microsoft", ComponentVersion.Create(version), ComponentType.Middleware, @"C:\inetpub");

    private static SoftwareComponentDetails Windows(string version = "2022") =>
        new("Windows Server", "Microsoft", ComponentVersion.Create(version), ComponentType.OperatingSystem, null);

    [Fact]
    public void Register_sets_details()
    {
        var zone = AvailabilityZoneId.New();
        var vm = NewVm(zone: zone);

        Assert.NotEqual(Guid.Empty, vm.Id.Value);
        Assert.Equal("web-01", vm.Name.Value);
        Assert.Equal(zone, vm.AvailabilityZoneId);
        Assert.Equal("Production", vm.Environment);
        Assert.Equal("Platform team", vm.Owner);
        Assert.Equal("Public web server", vm.Description);
        Assert.Empty(vm.Components);
    }

    [Fact]
    public void Blank_optional_details_are_stored_as_null()
    {
        var vm = VirtualMachine.Register(MachineName.Create("x"), AvailabilityZoneId.New(), " ", "", null);

        Assert.Null(vm.Environment);
        Assert.Null(vm.Owner);
        Assert.Null(vm.Description);
    }

    [Fact]
    public void Overlong_details_are_rejected() =>
        Assert.Throws<DomainException>(() => VirtualMachine.Register(MachineName.Create("x"), AvailabilityZoneId.New(), new string('e', 101), null, null));

    [Fact]
    public void Rename_move_and_update_details()
    {
        var vm = NewVm();
        var zone = AvailabilityZoneId.New();

        vm.Rename(MachineName.Create("web-02"));
        vm.MoveToAvailabilityZone(zone);
        vm.UpdateDetails("Test", "QA", "Staging box");

        Assert.Equal("web-02", vm.Name.Value);
        Assert.Equal(zone, vm.AvailabilityZoneId);
        Assert.Equal(("Test", "QA", "Staging box"), (vm.Environment, vm.Owner, vm.Description));
    }

    [Fact]
    public void A_vm_must_be_in_an_availability_zone()
    {
        Assert.Throws<DomainException>(() => VirtualMachine.Register(MachineName.Create("x"), default, null, null, null));
        Assert.Throws<DomainException>(() => NewVm().MoveToAvailabilityZone(default));
    }

    [Fact]
    public void Install_component_adds_it_to_the_inventory()
    {
        var vm = NewVm();

        var id = vm.InstallComponent(Iis());

        var component = Assert.Single(vm.Components);
        Assert.Equal(id, component.Id);
        Assert.Equal("IIS", component.Name);
        Assert.Equal("Microsoft", component.Vendor);
        Assert.Equal("10.0", component.Version.Value);
        Assert.Equal(ComponentType.Middleware, component.Type);
        Assert.Equal(@"C:\inetpub", component.InstallPath);
    }

    [Fact]
    public void Same_component_name_and_version_cannot_be_installed_twice()
    {
        var vm = NewVm();
        vm.InstallComponent(Iis("10.0"));

        var ex = Assert.Throws<DomainException>(() => vm.InstallComponent(Iis("10.0") with { Name = "iis" }));
        Assert.Contains("already installed", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Same_component_with_a_different_version_can_be_installed()
    {
        var vm = NewVm();
        vm.InstallComponent(Iis("8.5"));
        vm.InstallComponent(Iis("10.0"));

        Assert.Equal(2, vm.Components.Count);
    }

    [Fact]
    public void Only_one_operating_system_is_allowed()
    {
        var vm = NewVm();
        vm.InstallComponent(Windows("2019"));

        Assert.Throws<DomainException>(() => vm.InstallComponent(Windows("2022")));
    }

    [Fact]
    public void Component_name_and_vendor_are_validated()
    {
        var vm = NewVm();

        Assert.Throws<DomainException>(() => vm.InstallComponent(Iis() with { Name = " " }));
        Assert.Throws<DomainException>(() => vm.InstallComponent(Iis() with { Name = new string('n', 201) }));
        Assert.Throws<DomainException>(() => vm.InstallComponent(Iis() with { Vendor = new string('v', 201) }));
        Assert.Throws<DomainException>(() => vm.InstallComponent(Iis() with { Type = (ComponentType)999 }));
    }

    [Fact]
    public void Update_component_changes_it_and_keeps_invariants()
    {
        var vm = NewVm();
        var os = vm.InstallComponent(Windows("2019"));
        var iis = vm.InstallComponent(Iis("10.0"));

        vm.UpdateComponent(os, Windows("2022"));
        Assert.Equal("2022", vm.Components.Single(c => c.Id == os).Version.Value);

        // Updating a component to itself is fine; turning IIS into a second OS is not.
        vm.UpdateComponent(iis, Iis("10.0"));
        Assert.Throws<DomainException>(() => vm.UpdateComponent(iis, Windows("2016")));
    }

    [Fact]
    public void Update_component_rejects_a_duplicate_of_another_component()
    {
        var vm = NewVm();
        vm.InstallComponent(Iis("8.5"));
        var newer = vm.InstallComponent(Iis("10.0"));

        Assert.Throws<DomainException>(() => vm.UpdateComponent(newer, Iis("8.5")));
    }

    [Fact]
    public void Uninstall_component_removes_it()
    {
        var vm = NewVm();
        var id = vm.InstallComponent(Iis());

        vm.UninstallComponent(id);

        Assert.Empty(vm.Components);
    }

    [Fact]
    public void Unknown_component_ids_are_rejected()
    {
        var vm = NewVm();

        Assert.Throws<DomainException>(() => vm.UninstallComponent(SoftwareComponentId.New()));
        Assert.Throws<DomainException>(() => vm.UpdateComponent(SoftwareComponentId.New(), Iis()));
    }
}
