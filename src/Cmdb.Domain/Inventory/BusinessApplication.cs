using Cmdb.Domain.Catalog;
using Cmdb.Domain.Common;

namespace Cmdb.Domain.Inventory;

/// <summary>
/// An application the company runs in one availability zone, such as DTA in EU: its components, where they run, the
/// URLs that reach them and the applications it depends on. Aggregate root of the Inventory context ("application" in
/// the ubiquitous language; the longer name avoids the Cmdb.Application namespace). The same application in another
/// zone is a separate record. Rules that span aggregates are checked by <see cref="ApplicationRulesService"/>.
/// </summary>
public sealed class BusinessApplication : AggregateRoot<BusinessApplicationId>
{
    public const int OwnerMaxLength = 200;
    public const int DescriptionMaxLength = 1000;

    /// <summary>A review reason names at most this many components, then says how many more there are.</summary>
    private const int MaxNamedComponents = 3;

    private readonly List<ApplicationComponent> _components = [];
    private readonly List<ApplicationDependency> _dependencies = [];
    private readonly List<ReviewReason> _reviewReasons = [];

    private BusinessApplication(BusinessApplicationId id, ApplicationName name, AvailabilityZoneId availabilityZoneId)
        : base(id)
    {
        Name = name;
        AvailabilityZoneId = availabilityZoneId;
    }

    // For the persistence layer.
    private BusinessApplication()
        : base(default) => Name = null!;

    public ApplicationName Name { get; private set; }

    /// <summary>The zone this record describes. Fixed: another zone's deployment is another record.</summary>
    public AvailabilityZoneId AvailabilityZoneId { get; private set; }

    public string? Owner { get; private set; }

    public string? Description { get; private set; }

    public IReadOnlyList<ApplicationComponent> Components => _components.AsReadOnly();

    public IReadOnlyList<ApplicationDependency> Dependencies => _dependencies.AsReadOnly();

    public IReadOnlyList<ReviewReason> ReviewReasons => _reviewReasons.AsReadOnly();

    public bool NeedsReview => _reviewReasons.Count > 0;

    public static BusinessApplication Create(ApplicationName name, AvailabilityZoneId availabilityZoneId, string? owner, string? description)
    {
        ArgumentNullException.ThrowIfNull(name);
        var application = new BusinessApplication(BusinessApplicationId.New(), name, Guard.Reference(availabilityZoneId, "Availability zone"));
        application.UpdateDetails(owner, description);
        return application;
    }

    public void Rename(ApplicationName name) => Name = name ?? throw new ArgumentNullException(nameof(name));

    public void UpdateDetails(string? owner, string? description)
    {
        var validOwner = Guard.Optional(owner, OwnerMaxLength, "Owner");
        var validDescription = Guard.Optional(description, DescriptionMaxLength, "Description");
        Owner = validOwner;
        Description = validDescription;
    }

    public ApplicationComponentId AddComponent(string? name, ComponentType type, ProductCatalogEntryId? productId)
    {
        var validName = ValidateComponent(name, type, except: null);
        var component = new ApplicationComponent(ApplicationComponentId.New(), validName, type, productId);
        _components.Add(component);
        return component.Id;
    }

    public void UpdateComponent(ApplicationComponentId componentId, string? name, ComponentType type, ProductCatalogEntryId? productId)
    {
        var component = Find(componentId);
        component.Update(ValidateComponent(name, type, except: component), type, productId);
    }

    /// <summary>Removes the component with its placements and endpoints.</summary>
    public void RemoveComponent(ApplicationComponentId componentId) => _components.Remove(Find(componentId));

    /// <summary>Records that a component runs on a VM, at most once per VM.</summary>
    public PlacementId PlaceComponent(ApplicationComponentId componentId, VirtualMachineId virtualMachineId, InstalledSoftwareId? installedSoftwareId) =>
        Find(componentId).Place(virtualMachineId, installedSoftwareId);

    /// <summary>Points a placement at software installed on its VM, or at none.</summary>
    public void LinkPlacementToSoftware(ApplicationComponentId componentId, PlacementId placementId, InstalledSoftwareId? installedSoftwareId) =>
        Find(componentId).LinkPlacement(placementId, installedSoftwareId);

    public void RemovePlacement(ApplicationComponentId componentId, PlacementId placementId) => Find(componentId).RemovePlacement(placementId);

    public EndpointId AddEndpoint(ApplicationComponentId componentId, EndpointDetails details)
    {
        var component = Find(componentId);
        var valid = Endpoint.Validate(details);
        EnsureUrlIsFree(valid.Url, except: null);
        return component.AddEndpoint(valid);
    }

    public void UpdateEndpoint(ApplicationComponentId componentId, EndpointId endpointId, EndpointDetails details)
    {
        var component = Find(componentId);
        var valid = Endpoint.Validate(details);
        EnsureUrlIsFree(valid.Url, except: endpointId);
        component.UpdateEndpoint(endpointId, valid);
    }

    public void RemoveEndpoint(ApplicationComponentId componentId, EndpointId endpointId) => Find(componentId).RemoveEndpoint(endpointId);

    /// <summary>Records that this application needs another one. Cycles between applications are allowed.</summary>
    public void DependOn(BusinessApplicationId other)
    {
        Guard.Reference(other, "Application");
        if (other == Id)
        {
            throw new DomainException("An application can't depend on itself.");
        }

        if (_dependencies.Any(d => d.DependsOnId == other))
        {
            throw new DomainConflictException($"'{Name}' already depends on this application.");
        }

        _dependencies.Add(new ApplicationDependency(other));
    }

    public void StopDependingOn(BusinessApplicationId other)
    {
        if (_dependencies.RemoveAll(d => d.DependsOnId == other) == 0)
        {
            throw new DomainException($"'{Name}' does not depend on application {other}.");
        }
    }

    /// <summary>A VM was deleted: removes the placements on it and asks for a review.</summary>
    public void LoseVirtualMachine(VirtualMachineId virtualMachineId, MachineName machineName, ChangeStamp change)
    {
        var losses = ComponentsOn(virtualMachineId)
            .Select(c => c.Placements.Count == 1 ? $"{c.Name} lost its only placement." : $"{c.Name} lost a placement.")
            .ToList();
        if (losses.Count == 0)
        {
            return;
        }

        foreach (var component in _components)
        {
            component.RemovePlacementsOn(virtualMachineId);
        }

        var more = losses.Count > MaxNamedComponents ? $" So did {losses.Count - MaxNamedComponents} more." : string.Empty;
        NeedReview($"{machineName} was deleted. {string.Join(' ', losses.Take(MaxNamedComponents))}{more}", change);
    }

    /// <summary>A VM moved to another environment: its placements stay, but it now serves other URLs, so asks for a review.</summary>
    public void NoteEnvironmentChange(
        VirtualMachineId virtualMachineId, MachineName machineName, DeploymentEnvironment from, DeploymentEnvironment to, ChangeStamp change)
    {
        var components = ComponentsOn(virtualMachineId);
        if (components.Count > 0)
        {
            NeedReview($"{machineName} moved from {from} to {to}. It runs {Names(components)}.", change);
        }
    }

    /// <summary>Software was uninstalled: placements that used it keep their VM but lose the link, and it asks for a review.</summary>
    public void LoseSoftware(InstalledSoftwareId installedSoftwareId, string softwareLabel, MachineName machineName, ChangeStamp change)
    {
        var users = _components
            .Where(c => c.Placements.Any(p => p.InstalledSoftwareId == installedSoftwareId))
            .OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (users.Count == 0)
        {
            return;
        }

        foreach (var placement in users.SelectMany(c => c.Placements).Where(p => p.InstalledSoftwareId == installedSoftwareId))
        {
            placement.LinkTo(null);
        }

        NeedReview($"{softwareLabel} was uninstalled from {machineName}. It was used by {Names(users)}.", change);
    }

    /// <summary>An application this one depends on was deleted: removes the dependency and asks for a review.</summary>
    public void LoseDependency(BusinessApplicationId other, ApplicationName otherName, ChangeStamp change)
    {
        if (_dependencies.RemoveAll(d => d.DependsOnId == other) > 0)
        {
            NeedReview($"{otherName}, which this application depends on, was deleted.", change);
        }
    }

    /// <summary>
    /// Clears the reasons a person has looked at. Reasons that arrived since stay, and ones already cleared by
    /// someone else are ignored.
    /// </summary>
    /// <returns>True if any reason was cleared.</returns>
    public bool MarkReviewed(IReadOnlyCollection<ReviewReasonId> seen)
    {
        ArgumentNullException.ThrowIfNull(seen);
        return seen.Count == 0
            ? throw new DomainException("Say which reasons were reviewed.")
            : _reviewReasons.RemoveAll(r => seen.Contains(r.Id)) > 0;
    }

    private void NeedReview(string what, ChangeStamp change)
    {
        ArgumentNullException.ThrowIfNull(change);
        _reviewReasons.Add(new ReviewReason(ReviewReasonId.New(), what, change));
    }

    private List<ApplicationComponent> ComponentsOn(VirtualMachineId virtualMachineId) =>
        _components
            .Where(c => c.Placements.Any(p => p.VirtualMachineId == virtualMachineId))
            .OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

    private static string Names(List<ApplicationComponent> components)
    {
        var named = string.Join(", ", components.Take(MaxNamedComponents).Select(c => c.Name));
        return components.Count > MaxNamedComponents ? $"{named} and {components.Count - MaxNamedComponents} more" : named;
    }

    private ApplicationComponent Find(ApplicationComponentId id) =>
        _components.SingleOrDefault(c => c.Id == id) ?? throw new DomainException($"'{Name}' has no component with id {id}.");

    private string ValidateComponent(string? name, ComponentType type, ApplicationComponent? except)
    {
        var valid = Guard.Required(name, ApplicationComponent.NameMaxLength, "Component name");
        Guard.Defined(type, "Component type");
        return _components.Any(c => !ReferenceEquals(c, except) && string.Equals(c.Name, valid, StringComparison.OrdinalIgnoreCase))
            ? throw new DomainConflictException($"'{Name}' already has a component named '{valid}'.")
            : valid;
    }

    private void EnsureUrlIsFree(EndpointUrl url, EndpointId? except)
    {
        if (_components.SelectMany(c => c.Endpoints).Any(e => e.Url == url && e.Id != except))
        {
            throw new DomainConflictException($"'{Name}' already has an endpoint at {url}.");
        }
    }
}
