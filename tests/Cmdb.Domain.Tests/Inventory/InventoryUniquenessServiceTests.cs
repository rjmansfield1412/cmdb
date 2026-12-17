using Cmdb.Domain.Common;
using Cmdb.Domain.Inventory;

namespace Cmdb.Domain.Tests.Inventory;

public class InventoryUniquenessServiceTests
{
    private readonly FakeVirtualMachines _vms = new();
    private readonly FakeZones _zones = new();
    private InventoryUniquenessService Service => new(_vms, _zones);

    [Fact]
    public async Task Machine_name_in_use_by_another_vm_is_rejected()
    {
        var existing = VirtualMachine.Register(MachineName.Create("web-01"), AvailabilityZoneId.New(), null, null, null);
        _vms.Items.Add(existing);

        await Assert.ThrowsAsync<DomainException>(() => Service.EnsureMachineNameIsAvailableAsync(MachineName.Create("WEB-01"), null));
        await Service.EnsureMachineNameIsAvailableAsync(MachineName.Create("WEB-01"), existing.Id); // renaming itself
        await Service.EnsureMachineNameIsAvailableAsync(MachineName.Create("web-02"), null);
    }

    [Fact]
    public async Task Zone_name_in_use_by_another_zone_is_rejected()
    {
        var existing = AvailabilityZone.Create(AvailabilityZoneName.Create("UK South"), null);
        _zones.Items.Add(existing);

        await Assert.ThrowsAsync<DomainException>(() => Service.EnsureZoneNameIsAvailableAsync(AvailabilityZoneName.Create("uk south"), null));
        await Service.EnsureZoneNameIsAvailableAsync(AvailabilityZoneName.Create("uk south"), existing.Id);
    }

    [Fact]
    public async Task Zone_with_vms_cannot_be_deleted()
    {
        var zone = AvailabilityZone.Create(AvailabilityZoneName.Create("UK South"), null);
        _zones.Items.Add(zone);

        await Service.EnsureZoneCanBeDeletedAsync(zone.Id);

        _vms.Items.Add(VirtualMachine.Register(MachineName.Create("web-01"), zone.Id, null, null, null));
        var ex = await Assert.ThrowsAsync<DomainException>(() => Service.EnsureZoneCanBeDeletedAsync(zone.Id));
        Assert.Contains("1 virtual machine", ex.Message, StringComparison.Ordinal);
    }

    private sealed class FakeVirtualMachines : IVirtualMachineRepository
    {
        public List<VirtualMachine> Items { get; } = [];

        public Task<VirtualMachine?> GetByIdAsync(VirtualMachineId id, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.SingleOrDefault(v => v.Id == id));

        public Task<VirtualMachine?> GetByNameAsync(MachineName name, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.SingleOrDefault(v => v.Name == name));

        public Task<int> CountInAvailabilityZoneAsync(AvailabilityZoneId zoneId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.Count(v => v.AvailabilityZoneId == zoneId));

        public void Add(VirtualMachine virtualMachine) => Items.Add(virtualMachine);

        public void Remove(VirtualMachine virtualMachine) => Items.Remove(virtualMachine);
    }

    private sealed class FakeZones : IAvailabilityZoneRepository
    {
        public List<AvailabilityZone> Items { get; } = [];

        public Task<AvailabilityZone?> GetByIdAsync(AvailabilityZoneId id, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.SingleOrDefault(z => z.Id == id));

        public Task<AvailabilityZone?> GetByNameAsync(AvailabilityZoneName name, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.SingleOrDefault(z => z.Name == name));

        public Task<IReadOnlyList<AvailabilityZone>> ListAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<AvailabilityZone>>(Items);

        public void Add(AvailabilityZone zone) => Items.Add(zone);

        public void Remove(AvailabilityZone zone) => Items.Remove(zone);
    }
}
