using Cmdb.Application.Audit;
using Cmdb.Domain.Audit;
using Cmdb.Domain.Catalog;
using Cmdb.Domain.Inventory;

namespace Cmdb.Application.Applications;

/// <summary>
/// Use cases for applications, their components, placements, endpoints and dependencies. Each change maps to one
/// aggregate method, checks the cross-aggregate rules, saves once and returns the application as it now stands.
/// </summary>
public sealed class ApplicationService(
    IApplicationRepository applications,
    IVirtualMachineRepository virtualMachines,
    ApplicationRulesService rules,
    InventoryRulesService inventoryRules,
    ApplicationReader reader,
    AffectedApplications affected,
    IUnitOfWork unitOfWork,
    AuditRecorder audit)
{
    public async Task<ApplicationDto> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        await reader.ReadAsync(await LoadAsync(id, cancellationToken).ConfigureAwait(false), cancellationToken).ConfigureAwait(false);

    public async Task<ApplicationDto> CreateAsync(CreateApplicationInput input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var application = BusinessApplication.Create(ApplicationName.Create(input.Name), new AvailabilityZoneId(input.ZoneId), Owner(input.OwnerId), input.Description);

        await rules.EnsureZoneExistsAsync(application.AvailabilityZoneId, cancellationToken).ConfigureAwait(false);
        await rules.EnsureNameIsAvailableAsync(application.AvailabilityZoneId, application.Name, null, cancellationToken).ConfigureAwait(false);
        await inventoryRules.EnsureOwnerExistsAsync(application.OwnerId, cancellationToken).ConfigureAwait(false);
        applications.Add(application);
        return await SaveAsync(application, AuditAction.Created, "Created", cancellationToken).ConfigureAwait(false);
    }

    public async Task<ApplicationDto> RenameAsync(Guid id, RenameApplicationInput input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var application = await LoadAsync(id, cancellationToken).ConfigureAwait(false);
        var name = ApplicationName.Create(input.Name);

        await rules.EnsureNameIsAvailableAsync(application.AvailabilityZoneId, name, application.Id, cancellationToken).ConfigureAwait(false);
        application.Rename(name);
        return await SaveAsync(application, "Renamed", cancellationToken).ConfigureAwait(false);
    }

    public async Task<ApplicationDto> UpdateDetailsAsync(Guid id, UpdateApplicationDetailsInput input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var application = await LoadAsync(id, cancellationToken).ConfigureAwait(false);
        application.UpdateDetails(Owner(input.OwnerId), input.Description);
        await inventoryRules.EnsureOwnerExistsAsync(application.OwnerId, cancellationToken).ConfigureAwait(false);
        return await SaveAsync(application, "Owner and description changed", cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Deletes the application, removes other applications' dependencies on it and marks those for review.</summary>
    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var application = await LoadAsync(id, cancellationToken).ConfigureAwait(false);
        await affected.ApplicationDeletedAsync(application, cancellationToken).ConfigureAwait(false);
        applications.Remove(application);
        Record(AuditAction.Deleted, application, "Deleted");
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <returns>The id of the new component and the application as it now stands.</returns>
    public async Task<(Guid ComponentId, ApplicationDto Application)> AddComponentAsync(Guid id, ComponentInput input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var application = await LoadAsync(id, cancellationToken).ConfigureAwait(false);
        await rules.EnsureComponentProductIsAllowedAsync(application, null, input.Product, cancellationToken).ConfigureAwait(false);
        var componentId = application.AddComponent(input.Name, input.Type, input.Product);
        return (componentId.Value, await SaveAsync(application, $"Added component {NameOf(application, componentId)}", cancellationToken).ConfigureAwait(false));
    }

    public async Task<ApplicationDto> UpdateComponentAsync(Guid id, Guid componentId, ComponentInput input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var (application, component) = await LoadAsync(id, componentId, cancellationToken).ConfigureAwait(false);
        await rules.EnsureComponentProductIsAllowedAsync(application, component.Id, input.Product, cancellationToken).ConfigureAwait(false);
        application.UpdateComponent(component.Id, input.Name, input.Type, input.Product);
        return await SaveAsync(application, $"Changed component {component.Name}", cancellationToken).ConfigureAwait(false);
    }

    public async Task<ApplicationDto> RemoveComponentAsync(Guid id, Guid componentId, CancellationToken cancellationToken = default)
    {
        var (application, component) = await LoadAsync(id, componentId, cancellationToken).ConfigureAwait(false);
        application.RemoveComponent(component.Id);
        return await SaveAsync(application, $"Removed component {component.Name}", cancellationToken).ConfigureAwait(false);
    }

    /// <returns>The id of the new placement and the application as it now stands.</returns>
    public async Task<(Guid PlacementId, ApplicationDto Application)> PlaceComponentAsync(
        Guid id, Guid componentId, PlacementInput input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var (application, component) = await LoadAsync(id, componentId, cancellationToken).ConfigureAwait(false);
        var vmId = new VirtualMachineId(input.VirtualMachineId);
        var softwareId = SoftwareId(input.InstalledSoftwareId);

        await rules.EnsurePlacementIsAllowedAsync(application, component.Id, vmId, softwareId, cancellationToken).ConfigureAwait(false);
        var placementId = application.PlaceComponent(component.Id, vmId, softwareId);
        var summary = $"Placed {component.Name} on {await MachineNameAsync(vmId, cancellationToken).ConfigureAwait(false)}";
        return (placementId.Value, await SaveAsync(application, summary, cancellationToken).ConfigureAwait(false));
    }

    public async Task<ApplicationDto> LinkPlacementAsync(
        Guid id, Guid componentId, Guid placementId, LinkPlacementInput input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var (application, component) = await LoadAsync(id, componentId, cancellationToken).ConfigureAwait(false);
        var placement = FindPlacement(component, placementId);
        var softwareId = SoftwareId(input.InstalledSoftwareId);

        await rules.EnsurePlacementIsAllowedAsync(application, component.Id, placement.VirtualMachineId, softwareId, cancellationToken).ConfigureAwait(false);
        application.LinkPlacementToSoftware(component.Id, placement.Id, softwareId);
        var summary = $"Changed the software link of {component.Name} on {await MachineNameAsync(placement.VirtualMachineId, cancellationToken).ConfigureAwait(false)}";
        return await SaveAsync(application, summary, cancellationToken).ConfigureAwait(false);
    }

    public async Task<ApplicationDto> RemovePlacementAsync(Guid id, Guid componentId, Guid placementId, CancellationToken cancellationToken = default)
    {
        var (application, component) = await LoadAsync(id, componentId, cancellationToken).ConfigureAwait(false);
        var placement = FindPlacement(component, placementId);
        application.RemovePlacement(component.Id, placement.Id);
        var summary = $"Removed {component.Name} from {await MachineNameAsync(placement.VirtualMachineId, cancellationToken).ConfigureAwait(false)}";
        return await SaveAsync(application, summary, cancellationToken).ConfigureAwait(false);
    }

    /// <returns>The id of the new endpoint and the application as it now stands.</returns>
    public async Task<(Guid EndpointId, ApplicationDto Application)> AddEndpointAsync(
        Guid id, Guid componentId, EndpointInput input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var (application, component) = await LoadAsync(id, componentId, cancellationToken).ConfigureAwait(false);
        var details = input.ToDetails();

        // The aggregate goes first: it validates every field and gives the clearest message for a URL it already has.
        var endpointId = application.AddEndpoint(component.Id, details);
        await rules.EnsureUrlIsAllowedAsync(application, details, endpointId, before: null, cancellationToken).ConfigureAwait(false);
        return (endpointId.Value, await SaveAsync(application, EndpointSummary("Added", details.Url), cancellationToken).ConfigureAwait(false));
    }

    public async Task<ApplicationDto> UpdateEndpointAsync(
        Guid id, Guid componentId, Guid endpointId, EndpointInput input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var (application, component) = await LoadAsync(id, componentId, cancellationToken).ConfigureAwait(false);
        var endpoint = FindEndpoint(component, endpointId);
        var details = input.ToDetails();

        var before = new EndpointDetails(endpoint.Url, endpoint.Exposure, endpoint.Environment, endpoint.SiteName);
        application.UpdateEndpoint(component.Id, endpoint.Id, details);
        await rules.EnsureUrlIsAllowedAsync(application, details, endpoint.Id, before, cancellationToken).ConfigureAwait(false);
        return await SaveAsync(application, EndpointSummary("Changed", details.Url), cancellationToken).ConfigureAwait(false);
    }

    public async Task<ApplicationDto> RemoveEndpointAsync(Guid id, Guid componentId, Guid endpointId, CancellationToken cancellationToken = default)
    {
        var (application, component) = await LoadAsync(id, componentId, cancellationToken).ConfigureAwait(false);
        var endpoint = FindEndpoint(component, endpointId);
        application.RemoveEndpoint(component.Id, endpoint.Id);
        return await SaveAsync(application, EndpointSummary("Removed", endpoint.Url), cancellationToken).ConfigureAwait(false);
    }

    public async Task<ApplicationDto> AddDependencyAsync(Guid id, DependencyInput input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var application = await LoadAsync(id, cancellationToken).ConfigureAwait(false);
        var otherId = new BusinessApplicationId(input.ApplicationId);

        await rules.EnsureDependencyIsAllowedAsync(application, otherId, cancellationToken).ConfigureAwait(false);
        application.DependOn(otherId);
        return await SaveAsync(application, $"Added dependency on {await ApplicationNameAsync(otherId, cancellationToken).ConfigureAwait(false)}", cancellationToken).ConfigureAwait(false);
    }

    public async Task<ApplicationDto> RemoveDependencyAsync(Guid id, Guid dependsOnId, CancellationToken cancellationToken = default)
    {
        var application = await LoadAsync(id, cancellationToken).ConfigureAwait(false);
        var otherId = new BusinessApplicationId(dependsOnId);
        if (application.Dependencies.All(d => d.DependsOnId != otherId))
        {
            throw new NotFoundException($"'{application.Name}' does not depend on application {dependsOnId}.");
        }

        application.StopDependingOn(otherId);
        return await SaveAsync(application, $"Removed dependency on {await ApplicationNameAsync(otherId, cancellationToken).ConfigureAwait(false)}", cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Clears the review reasons the person was shown. Does nothing if someone else already cleared them all.</summary>
    public async Task<ApplicationDto> MarkReviewedAsync(Guid id, ReviewInput input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var application = await LoadAsync(id, cancellationToken).ConfigureAwait(false);
        return application.MarkReviewed((input.ReasonIds ?? []).Select(r => new ReviewReasonId(r)).ToList())
            ? await SaveAsync(application, "Marked as reviewed", cancellationToken).ConfigureAwait(false)
            : await reader.ReadAsync(application, cancellationToken).ConfigureAwait(false);
    }

    private Task<ApplicationDto> SaveAsync(BusinessApplication application, string summary, CancellationToken cancellationToken) =>
        SaveAsync(application, AuditAction.Updated, summary, cancellationToken);

    private async Task<ApplicationDto> SaveAsync(BusinessApplication application, AuditAction action, string summary, CancellationToken cancellationToken)
    {
        Record(action, application, summary);
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return await reader.ReadAsync(application, cancellationToken).ConfigureAwait(false);
    }

    private void Record(AuditAction action, BusinessApplication application, string summary) =>
        audit.Record(action, AuditItemType.Application, application.Id.Value, application.Name.Value, summary);

    /// <summary>A URL can be as long as a whole summary, so a very long one is cut short.</summary>
    private static string EndpointSummary(string verb, EndpointUrl url)
    {
        var summary = $"{verb} endpoint {url}";
        return summary.Length <= AuditEntry.SummaryMaxLength ? summary : $"{summary[..(AuditEntry.SummaryMaxLength - 3)]}...";
    }

    private static string NameOf(BusinessApplication application, ApplicationComponentId id) => application.Components.Single(c => c.Id == id).Name;

    private async Task<string> MachineNameAsync(VirtualMachineId id, CancellationToken cancellationToken) =>
        (await virtualMachines.GetByIdAsync(id, cancellationToken).ConfigureAwait(false))?.Name.Value ?? id.ToString();

    private async Task<string> ApplicationNameAsync(BusinessApplicationId id, CancellationToken cancellationToken) =>
        (await applications.GetByIdAsync(id, cancellationToken).ConfigureAwait(false))?.Name.Value ?? id.ToString();

    private static TeamId? Owner(Guid? id) => id is { } value ? new TeamId(value) : null;

    private static InstalledSoftwareId? SoftwareId(Guid? id) => id is { } value ? new InstalledSoftwareId(value) : null;

    private async Task<BusinessApplication> LoadAsync(Guid id, CancellationToken cancellationToken) =>
        await applications.GetByIdAsync(new BusinessApplicationId(id), cancellationToken).ConfigureAwait(false)
        ?? throw new NotFoundException($"Application {id} does not exist.");

    private async Task<(BusinessApplication Application, ApplicationComponent Component)> LoadAsync(Guid id, Guid componentId, CancellationToken cancellationToken)
    {
        var application = await LoadAsync(id, cancellationToken).ConfigureAwait(false);
        var component = application.Components.SingleOrDefault(c => c.Id.Value == componentId)
            ?? throw new NotFoundException($"'{application.Name}' has no component with id {componentId}.");
        return (application, component);
    }

    private static Placement FindPlacement(ApplicationComponent component, Guid placementId) =>
        component.Placements.SingleOrDefault(p => p.Id.Value == placementId)
        ?? throw new NotFoundException($"'{component.Name}' has no placement with id {placementId}.");

    private static Endpoint FindEndpoint(ApplicationComponent component, Guid endpointId) =>
        component.Endpoints.SingleOrDefault(e => e.Id.Value == endpointId)
        ?? throw new NotFoundException($"'{component.Name}' has no endpoint with id {endpointId}.");
}
