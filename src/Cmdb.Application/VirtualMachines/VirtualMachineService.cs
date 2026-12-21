using Cmdb.Domain.Catalog;
using Cmdb.Domain.Inventory;

namespace Cmdb.Application.VirtualMachines;

/// <summary>
/// Use cases for virtual machines and their installed software. Each change maps to one aggregate method,
/// checks the cross-aggregate rules, saves once and returns the VM as it now stands.
/// </summary>
public sealed class VirtualMachineService(
    IVirtualMachineRepository virtualMachines,
    IAvailabilityZoneRepository zones,
    IOsCatalogRepository osCatalog,
    IProductCatalogRepository productCatalog,
    InventoryRulesService rules,
    IUnitOfWork unitOfWork)
{
    public async Task<VirtualMachineDto> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        await ToDtoAsync(await LoadAsync(id, cancellationToken).ConfigureAwait(false), cancellationToken).ConfigureAwait(false);

    public async Task<VirtualMachineDto> RegisterAsync(RegisterVmInput input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var name = MachineName.Create(input.Name);
        var vm = VirtualMachine.Register(
            name,
            new AvailabilityZoneId(input.ZoneId),
            input.Environment,
            new OsCatalogEntryId(input.OperatingSystemId),
            input.OperatingSystemBuild,
            input.Owner,
            input.Description);

        await rules.EnsureMachineNameIsAvailableAsync(name, null, cancellationToken).ConfigureAwait(false);
        await rules.EnsureReferencesExistAsync(vm, cancellationToken).ConfigureAwait(false);
        virtualMachines.Add(vm);
        return await SaveAsync(vm, cancellationToken).ConfigureAwait(false);
    }

    public async Task<VirtualMachineDto> RenameAsync(Guid id, RenameVmInput input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var vm = await LoadAsync(id, cancellationToken).ConfigureAwait(false);
        var name = MachineName.Create(input.Name);

        await rules.EnsureMachineNameIsAvailableAsync(name, vm.Id, cancellationToken).ConfigureAwait(false);
        vm.Rename(name);
        return await SaveAsync(vm, cancellationToken).ConfigureAwait(false);
    }

    public Task<VirtualMachineDto> MoveToZoneAsync(Guid id, MoveVmInput input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        return ChangeAsync(id, vm => vm.MoveToAvailabilityZone(new AvailabilityZoneId(input.ZoneId)), checkReferences: true, cancellationToken);
    }

    public Task<VirtualMachineDto> ChangeEnvironmentAsync(Guid id, ChangeEnvironmentInput input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        return ChangeAsync(id, vm => vm.ChangeEnvironment(input.Environment), checkReferences: false, cancellationToken);
    }

    public Task<VirtualMachineDto> ChangeOperatingSystemAsync(Guid id, ChangeOperatingSystemInput input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        return ChangeAsync(id, vm => vm.ChangeOperatingSystem(new OsCatalogEntryId(input.OperatingSystemId), input.Build), checkReferences: true, cancellationToken);
    }

    public Task<VirtualMachineDto> UpdateDetailsAsync(Guid id, UpdateVmDetailsInput input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        return ChangeAsync(id, vm => vm.UpdateDetails(input.Owner, input.Description), checkReferences: false, cancellationToken);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var vm = await LoadAsync(id, cancellationToken).ConfigureAwait(false);
        virtualMachines.Remove(vm);
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <returns>The id of the new installed software entry and the VM as it now stands.</returns>
    public async Task<(Guid SoftwareId, VirtualMachineDto VirtualMachine)> InstallSoftwareAsync(
        Guid id, InstallSoftwareInput input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var vm = await LoadAsync(id, cancellationToken).ConfigureAwait(false);
        var softwareId = vm.InstallSoftware(
            new SoftwareInstallation(new ProductCatalogEntryId(input.ProductId), ComponentVersion.Create(input.Version), input.InstallPath));

        await rules.EnsureReferencesExistAsync(vm, cancellationToken).ConfigureAwait(false);
        return (softwareId.Value, await SaveAsync(vm, cancellationToken).ConfigureAwait(false));
    }

    public async Task<VirtualMachineDto> UpdateSoftwareAsync(Guid id, Guid softwareId, UpdateSoftwareInput input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var vm = await LoadAsync(id, cancellationToken).ConfigureAwait(false);
        var installedId = FindSoftware(vm, softwareId);

        vm.UpdateSoftware(installedId, ComponentVersion.Create(input.Version), input.InstallPath);
        return await SaveAsync(vm, cancellationToken).ConfigureAwait(false);
    }

    public async Task<VirtualMachineDto> UninstallSoftwareAsync(Guid id, Guid softwareId, CancellationToken cancellationToken = default)
    {
        var vm = await LoadAsync(id, cancellationToken).ConfigureAwait(false);
        vm.UninstallSoftware(FindSoftware(vm, softwareId));
        return await SaveAsync(vm, cancellationToken).ConfigureAwait(false);
    }

    private async Task<VirtualMachineDto> ChangeAsync(Guid id, Action<VirtualMachine> change, bool checkReferences, CancellationToken cancellationToken)
    {
        var vm = await LoadAsync(id, cancellationToken).ConfigureAwait(false);
        change(vm);
        if (checkReferences)
        {
            await rules.EnsureReferencesExistAsync(vm, cancellationToken).ConfigureAwait(false);
        }

        return await SaveAsync(vm, cancellationToken).ConfigureAwait(false);
    }

    private async Task<VirtualMachineDto> SaveAsync(VirtualMachine vm, CancellationToken cancellationToken)
    {
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return await ToDtoAsync(vm, cancellationToken).ConfigureAwait(false);
    }

    private async Task<VirtualMachine> LoadAsync(Guid id, CancellationToken cancellationToken) =>
        await virtualMachines.GetByIdAsync(new VirtualMachineId(id), cancellationToken).ConfigureAwait(false)
        ?? throw new NotFoundException($"Virtual machine {id} does not exist.");

    private static InstalledSoftwareId FindSoftware(VirtualMachine vm, Guid softwareId)
    {
        var id = new InstalledSoftwareId(softwareId);
        return vm.InstalledSoftware.Any(s => s.Id == id)
            ? id
            : throw new NotFoundException($"Virtual machine '{vm.Name}' has no installed software with id {softwareId}.");
    }

    private async Task<VirtualMachineDto> ToDtoAsync(VirtualMachine vm, CancellationToken cancellationToken)
    {
        var zone = await zones.GetByIdAsync(vm.AvailabilityZoneId, cancellationToken).ConfigureAwait(false);
        var os = await osCatalog.GetByIdAsync(vm.OperatingSystemId, cancellationToken).ConfigureAwait(false);

        // The product catalogue is small reference data, so one list read beats a query per product.
        var products = vm.InstalledSoftware.Count == 0
            ? new Dictionary<ProductCatalogEntryId, ProductCatalogEntry>()
            : (await productCatalog.ListAsync(cancellationToken).ConfigureAwait(false)).ToDictionary(p => p.Id);

        var software = vm.InstalledSoftware
            .Select(s =>
            {
                var product = products.GetValueOrDefault(s.ProductId);
                return new InstalledSoftwareDto(
                    s.Id.Value,
                    s.ProductId.Value,
                    product?.Vendor,
                    product?.Name ?? s.ProductId.ToString(),
                    product?.Type ?? ProductType.Other,
                    s.Version.Value,
                    s.InstallPath);
            })
            .OrderBy(s => s.ProductName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(s => s.Version, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return new VirtualMachineDto(
            vm.Id.Value,
            vm.Name.Value,
            new ZoneReferenceDto(vm.AvailabilityZoneId.Value, zone?.Name.Value ?? vm.AvailabilityZoneId.ToString()),
            vm.Environment,
            new VmOperatingSystemDto(vm.OperatingSystemId.Value, os?.DisplayName ?? vm.OperatingSystemId.ToString(), os?.Family ?? default, vm.OperatingSystemBuild),
            vm.Owner,
            vm.Description,
            software);
    }
}
