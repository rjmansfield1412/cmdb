using Cmdb.Domain.Inventory;

namespace Cmdb.Application.Applications;

/// <summary>Answers "what is affected if this fails?" for a VM or an application.</summary>
public sealed class ApplicationImpactService(
    IApplicationRepository applications, IVirtualMachineRepository virtualMachines, IApplicationGraphQuery graphs)
{
    public async Task<ApplicationImpactDto> GetApplicationImpactAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var application = await applications.GetByIdAsync(new BusinessApplicationId(id), cancellationToken).ConfigureAwait(false)
            ?? throw new NotFoundException($"Application {id} does not exist.");
        var graph = await graphs.GetZoneGraphAsync(application.AvailabilityZoneId, cancellationToken).ConfigureAwait(false);

        // Every route ends at this application, which goes without saying here.
        return new ApplicationImpactDto(
            ImpactCalculator.Affected(graph, [application.Id])
                .Select(a => a with { Through = a.Through.Take(a.Through.Count - 1).ToList() })
                .ToList());
    }

    public async Task<VirtualMachineImpactDto> GetVirtualMachineImpactAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var vm = await virtualMachines.GetByIdAsync(new VirtualMachineId(id), cancellationToken).ConfigureAwait(false)
            ?? throw new NotFoundException($"Virtual machine {id} does not exist.");
        var placed = await applications.ListPlacedOnAsync(vm.Id, cancellationToken).ConfigureAwait(false);
        var others = await virtualMachines.ListOthersInAsync(vm.Environment, vm.Id, placed, cancellationToken).ConfigureAwait(false);
        var graph = await graphs.GetZoneGraphAsync(vm.AvailabilityZoneId, cancellationToken).ConfigureAwait(false);

        return new VirtualMachineImpactDto(
            vm.Environment,
            placed
                .OrderBy(a => a.Name.Value, StringComparer.OrdinalIgnoreCase)
                .Select(a => new PlacedApplicationDto(
                    a.Id.Value,
                    a.Name.Value,
                    a.Components
                        .Where(c => c.Placements.Any(p => p.VirtualMachineId == vm.Id))
                        .OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
                        .Select(c => new PlacedComponentDto(c.Id.Value, c.Name, c.Type, c.Placements.Count(p => others.Contains(p.VirtualMachineId))))
                        .ToList()))
                .ToList(),
            ImpactCalculator.Affected(graph, placed.Select(a => a.Id).ToList()));
    }
}
