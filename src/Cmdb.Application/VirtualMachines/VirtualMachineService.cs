using Cmdb.Application.Applications;
using Cmdb.Application.Audit;
using Cmdb.Application.Catalog;
using Cmdb.Domain.Audit;
using Cmdb.Domain.Catalog;
using Cmdb.Domain.Inventory;

namespace Cmdb.Application.VirtualMachines;

/// <summary>
/// Use cases for virtual machines and their installed software. Each change maps to one aggregate method,
/// checks the cross-aggregate rules, updates the applications it affects, saves once and returns the VM as it now stands.
/// </summary>
public sealed class VirtualMachineService(
    IVirtualMachineRepository virtualMachines,
    IAvailabilityZoneRepository zones,
    IOsCatalogRepository osCatalog,
    IProductCatalogRepository productCatalog,
    ITeamRepository teams,
    InventoryRulesService rules,
    AffectedApplications affected,
    IUnitOfWork unitOfWork,
    AuditRecorder audit)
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
            input.OwnerId is { } owner ? new TeamId(owner) : null,
            input.Description);

        await rules.EnsureMachineNameIsAvailableAsync(name, null, cancellationToken).ConfigureAwait(false);
        await rules.EnsureReferencesExistAsync(vm, cancellationToken).ConfigureAwait(false);
        await rules.EnsureOwnerExistsAsync(vm.OwnerId, cancellationToken).ConfigureAwait(false);
        virtualMachines.Add(vm);
        RecordVm(AuditAction.Created, vm, "Registered");
        return await SaveAsync(vm, cancellationToken).ConfigureAwait(false);
    }

    public async Task<VirtualMachineDto> RenameAsync(Guid id, RenameVmInput input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var vm = await LoadAsync(id, cancellationToken).ConfigureAwait(false);
        var name = MachineName.Create(input.Name);

        await rules.EnsureMachineNameIsAvailableAsync(name, vm.Id, cancellationToken).ConfigureAwait(false);
        vm.Rename(name);
        RecordVm(AuditAction.Updated, vm, "Renamed");
        return await SaveAsync(vm, cancellationToken).ConfigureAwait(false);
    }

    public async Task<VirtualMachineDto> ChangeEnvironmentAsync(Guid id, ChangeEnvironmentInput input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var vm = await LoadAsync(id, cancellationToken).ConfigureAwait(false);
        var from = vm.Environment;
        vm.ChangeEnvironment(input.Environment);
        await affected.EnvironmentChangedAsync(vm, from, cancellationToken).ConfigureAwait(false);
        RecordVm(AuditAction.Updated, vm, "Environment changed");
        return await SaveAsync(vm, cancellationToken).ConfigureAwait(false);
    }

    public async Task<VirtualMachineDto> ChangeOperatingSystemAsync(Guid id, ChangeOperatingSystemInput input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var vm = await LoadAsync(id, cancellationToken).ConfigureAwait(false);
        vm.ChangeOperatingSystem(new OsCatalogEntryId(input.OperatingSystemId), input.Build);
        await rules.EnsureReferencesExistAsync(vm, cancellationToken).ConfigureAwait(false);
        RecordVm(AuditAction.Updated, vm, "Operating system changed");
        return await SaveAsync(vm, cancellationToken).ConfigureAwait(false);
    }

    public async Task<VirtualMachineDto> UpdateDetailsAsync(Guid id, UpdateVmDetailsInput input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var vm = await LoadAsync(id, cancellationToken).ConfigureAwait(false);
        vm.UpdateDetails(input.OwnerId is { } owner ? new TeamId(owner) : null, input.Description);
        await rules.EnsureOwnerExistsAsync(vm.OwnerId, cancellationToken).ConfigureAwait(false);
        RecordVm(AuditAction.Updated, vm, "Owner and description changed");
        return await SaveAsync(vm, cancellationToken).ConfigureAwait(false);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var vm = await LoadAsync(id, cancellationToken).ConfigureAwait(false);
        await affected.VirtualMachineDeletedAsync(vm, cancellationToken).ConfigureAwait(false);
        virtualMachines.Remove(vm);
        RecordVm(AuditAction.Deleted, vm, "Deleted");
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <returns>The id of the new installed software entry and the VM as it now stands.</returns>
    public async Task<(Guid SoftwareId, VirtualMachineDto VirtualMachine)> InstallSoftwareAsync(
        Guid id, InstallSoftwareInput input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var vm = await LoadAsync(id, cancellationToken).ConfigureAwait(false);
        var softwareId = vm.InstallSoftware(
            new SoftwareInstallation(new ProductCatalogEntryId(input.ProductId), SoftwareVersion.Create(input.Version), input.InstallPath));

        await rules.EnsureReferencesExistAsync(vm, cancellationToken).ConfigureAwait(false);
        var label = await SoftwareLabelAsync(vm, softwareId, cancellationToken).ConfigureAwait(false);
        RecordSoftware(AuditAction.Created, vm, softwareId, label, $"Installed {label}");
        return (softwareId.Value, await SaveAsync(vm, cancellationToken).ConfigureAwait(false));
    }

    public async Task<VirtualMachineDto> UpdateSoftwareAsync(Guid id, Guid softwareId, UpdateSoftwareInput input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var vm = await LoadAsync(id, cancellationToken).ConfigureAwait(false);
        var installedId = FindSoftware(vm, softwareId);

        vm.UpdateSoftware(installedId, SoftwareVersion.Create(input.Version), input.InstallPath);
        var label = await SoftwareLabelAsync(vm, installedId, cancellationToken).ConfigureAwait(false);
        RecordSoftware(AuditAction.Updated, vm, installedId, label, "Version or install path changed");
        return await SaveAsync(vm, cancellationToken).ConfigureAwait(false);
    }

    public async Task<VirtualMachineDto> UninstallSoftwareAsync(Guid id, Guid softwareId, CancellationToken cancellationToken = default)
    {
        var vm = await LoadAsync(id, cancellationToken).ConfigureAwait(false);
        var installedId = FindSoftware(vm, softwareId);
        var label = await SoftwareLabelAsync(vm, installedId, cancellationToken).ConfigureAwait(false);
        await affected.SoftwareUninstalledAsync(vm, installedId, label, cancellationToken).ConfigureAwait(false);
        vm.UninstallSoftware(installedId);
        RecordSoftware(AuditAction.Deleted, vm, installedId, label, $"Uninstalled {label}");
        return await SaveAsync(vm, cancellationToken).ConfigureAwait(false);
    }

    private async Task<VirtualMachineDto> SaveAsync(VirtualMachine vm, CancellationToken cancellationToken)
    {
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return await ToDtoAsync(vm, cancellationToken).ConfigureAwait(false);
    }

    private void RecordVm(AuditAction action, VirtualMachine vm, string summary) =>
        audit.Record(action, AuditItemType.VirtualMachine, vm.Id.Value, vm.Name.Value, summary, vm.Id.Value);

    private void RecordSoftware(AuditAction action, VirtualMachine vm, InstalledSoftwareId softwareId, string label, string summary) =>
        audit.Record(action, AuditItemType.InstalledSoftware, softwareId.Value, label, summary, vm.Id.Value);

    /// <summary>For example "Redis 7.2.4".</summary>
    private async Task<string> SoftwareLabelAsync(VirtualMachine vm, InstalledSoftwareId softwareId, CancellationToken cancellationToken)
    {
        var installed = vm.InstalledSoftware.Single(s => s.Id == softwareId);
        var product = await productCatalog.GetByIdAsync(installed.ProductId, cancellationToken).ConfigureAwait(false);
        return $"{product?.Name ?? installed.ProductId.ToString()} {installed.Version}";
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
            await TeamReferenceDto.ReadAsync(teams, vm.OwnerId, cancellationToken).ConfigureAwait(false),
            vm.Description,
            software);
    }
}
