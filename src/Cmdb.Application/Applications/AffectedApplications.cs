using Cmdb.Application.Audit;
using Cmdb.Application.Identity;
using Cmdb.Domain.Audit;
using Cmdb.Domain.Identity;
using Cmdb.Domain.Inventory;

namespace Cmdb.Application.Applications;

/// <summary>
/// Passes a change on to the applications it affects: each one updates its own record, notes why it needs a review,
/// and gets an audit entry. Use cases call this before they save, so it all happens in the same save as the change.
/// </summary>
public sealed class AffectedApplications(
    IApplicationRepository applications, IVirtualMachineRepository virtualMachines, ICurrentUser currentUser, IUserRepository users, TimeProvider clock, AuditRecorder audit)
{
    public async Task VirtualMachineDeletedAsync(VirtualMachine vm, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(vm);
        var placed = await applications.ListPlacedOnAsync(vm.Id, cancellationToken).ConfigureAwait(false);
        var others = await virtualMachines.ListOthersInAsync(vm.Environment, vm.Id, placed, cancellationToken).ConfigureAwait(false);
        await ApplyAsync(
            placed,
            (application, change) => application.LoseVirtualMachine(vm.Id, vm.Name, vm.Environment, others, change),
            $"{vm.Name} was deleted",
            cancellationToken).ConfigureAwait(false);
    }

    /// <param name="vm">The VM, already in its new environment.</param>
    /// <param name="from">The environment it was in. Nothing happens if it is the same.</param>
    /// <param name="cancellationToken">Cancels the lookups.</param>
    public async Task EnvironmentChangedAsync(VirtualMachine vm, DeploymentEnvironment from, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(vm);
        if (vm.Environment == from)
        {
            return;
        }

        var placed = await applications.ListPlacedOnAsync(vm.Id, cancellationToken).ConfigureAwait(false);
        var others = await virtualMachines.ListOthersInAsync(from, vm.Id, placed, cancellationToken).ConfigureAwait(false);
        await ApplyAsync(
            placed,
            (application, change) => application.NoteEnvironmentChange(vm.Id, vm.Name, from, vm.Environment, others, change),
            $"{vm.Name} changed environment",
            cancellationToken).ConfigureAwait(false);
    }

    public async Task SoftwareUninstalledAsync(VirtualMachine vm, InstalledSoftwareId softwareId, string softwareLabel, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(vm);
        var placed = await applications.ListPlacedOnAsync(vm.Id, cancellationToken).ConfigureAwait(false);
        await ApplyAsync(
            placed.Where(a => a.Components.Any(c => c.Placements.Any(p => p.InstalledSoftwareId == softwareId))).ToList(),
            (application, change) => application.LoseSoftware(softwareId, softwareLabel, vm.Name, change),
            $"{softwareLabel} was uninstalled from {vm.Name}",
            cancellationToken).ConfigureAwait(false);
    }

    public async Task ApplicationDeletedAsync(BusinessApplication deleted, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(deleted);
        await ApplyAsync(
            await applications.ListDependingOnAsync(deleted.Id, cancellationToken).ConfigureAwait(false),
            (application, change) => application.LoseDependency(deleted.Id, deleted.Name, change),
            $"{deleted.Name} was deleted",
            cancellationToken).ConfigureAwait(false);
    }

    private async Task ApplyAsync(
        IReadOnlyList<BusinessApplication> affected, Action<BusinessApplication, ChangeStamp> apply, string cause, CancellationToken cancellationToken)
    {
        if (affected.Count == 0)
        {
            return;
        }

        var user = currentUser.UserId is { } id ? await users.GetByIdAsync(id, cancellationToken).ConfigureAwait(false) : null;
        var change = new ChangeStamp(clock.GetUtcNow(), user?.DisplayName ?? "Unknown user");
        foreach (var application in affected)
        {
            apply(application, change);
            audit.Record(AuditAction.Updated, AuditItemType.Application, application.Id.Value, application.Name.Value, $"Needs review: {cause}");
        }
    }
}
