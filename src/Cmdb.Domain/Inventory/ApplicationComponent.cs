using Cmdb.Domain.Catalog;
using Cmdb.Domain.Common;

namespace Cmdb.Domain.Inventory;

/// <summary>What a component does. A fixed list.</summary>
public enum ComponentType
{
    Web = 1,
    Api = 2,
    Worker = 3,
    Database = 4,
    Cache = 5,
    Search = 6,
    Other = 7,
}

/// <summary>
/// One part of a <see cref="BusinessApplication"/>, such as its front end or database: where it runs
/// (<see cref="Placements"/>) and the URLs that reach it (<see cref="Endpoints"/>). Changed only through the application.
/// </summary>
public sealed class ApplicationComponent : Entity<ApplicationComponentId>
{
    public const int NameMaxLength = 100;

    private readonly List<Placement> _placements = [];
    private readonly List<Endpoint> _endpoints = [];

    internal ApplicationComponent(ApplicationComponentId id, string name, ComponentType type, ProductCatalogEntryId? productId)
        : base(id)
    {
        Name = name;
        Type = type;
        ProductId = productId;
    }

    // For the persistence layer.
    private ApplicationComponent()
        : base(default) => Name = string.Empty;

    public string Name { get; private set; }

    /// <summary>Upper-case name used for case-insensitive uniqueness within the application.</summary>
    public string NormalizedName => Name.ToUpperInvariant();

    public ComponentType Type { get; private set; }

    /// <summary>The catalogue product the component is built on, if any.</summary>
    public ProductCatalogEntryId? ProductId { get; private set; }

    public IReadOnlyList<Placement> Placements => _placements.AsReadOnly();

    public IReadOnlyList<Endpoint> Endpoints => _endpoints.AsReadOnly();

    internal void Update(string name, ComponentType type, ProductCatalogEntryId? productId)
    {
        Name = name;
        Type = type;
        ProductId = productId;
    }

    internal PlacementId Place(VirtualMachineId virtualMachineId, InstalledSoftwareId? installedSoftwareId)
    {
        var placement = new Placement(PlacementId.New(), Guard.Reference(virtualMachineId, "Virtual machine"), installedSoftwareId);
        if (_placements.Any(p => p.VirtualMachineId == virtualMachineId))
        {
            throw new DomainConflictException($"'{Name}' is already placed on this virtual machine.");
        }

        _placements.Add(placement);
        return placement.Id;
    }

    internal void LinkPlacement(PlacementId placementId, InstalledSoftwareId? installedSoftwareId) =>
        FindPlacement(placementId).LinkTo(installedSoftwareId);

    internal void RemovePlacement(PlacementId placementId) => _placements.Remove(FindPlacement(placementId));

    /// <returns>How many placements were on the VM: 0 or 1.</returns>
    internal int RemovePlacementsOn(VirtualMachineId virtualMachineId) => _placements.RemoveAll(p => p.VirtualMachineId == virtualMachineId);

    internal EndpointId AddEndpoint(EndpointDetails details)
    {
        var endpoint = new Endpoint(EndpointId.New(), details);
        _endpoints.Add(endpoint);
        return endpoint.Id;
    }

    internal void UpdateEndpoint(EndpointId endpointId, EndpointDetails details) => FindEndpoint(endpointId).Apply(details);

    internal void RemoveEndpoint(EndpointId endpointId) => _endpoints.Remove(FindEndpoint(endpointId));

    private Placement FindPlacement(PlacementId id) =>
        _placements.SingleOrDefault(p => p.Id == id) ?? throw new DomainException($"'{Name}' has no placement with id {id}.");

    private Endpoint FindEndpoint(EndpointId id) =>
        _endpoints.SingleOrDefault(e => e.Id == id) ?? throw new DomainException($"'{Name}' has no endpoint with id {id}.");
}
