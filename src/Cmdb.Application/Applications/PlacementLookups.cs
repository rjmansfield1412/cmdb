using Cmdb.Domain.Inventory;

namespace Cmdb.Application.Applications;

/// <summary>Answers a question that spans applications and VMs, since an application can't see its VMs' environments.</summary>
internal static class PlacementLookups
{
    /// <summary>The VMs in an environment that any of these applications is placed on, leaving one VM out.</summary>
    public static async Task<IReadOnlySet<VirtualMachineId>> ListOthersInAsync(
        this IVirtualMachineRepository virtualMachines,
        DeploymentEnvironment environment,
        VirtualMachineId except,
        IReadOnlyList<BusinessApplication> applications,
        CancellationToken cancellationToken)
    {
        var ids = applications
            .SelectMany(a => a.Components)
            .SelectMany(c => c.Placements)
            .Select(p => p.VirtualMachineId)
            .Where(id => id != except)
            .ToHashSet();
        return (await virtualMachines.ListByIdsAsync(ids, cancellationToken).ConfigureAwait(false))
            .Where(v => v.Environment == environment)
            .Select(v => v.Id)
            .ToHashSet();
    }
}
