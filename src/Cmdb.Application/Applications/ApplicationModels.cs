using System.Text.Json.Serialization;
using Cmdb.Application.Catalog;
using Cmdb.Application.VirtualMachines;
using Cmdb.Domain.Catalog;
using Cmdb.Domain.Inventory;

namespace Cmdb.Application.Applications;

public sealed record ApplicationReferenceDto(Guid Id, string Name);

public sealed record VirtualMachineReferenceDto(Guid Id, string Name);

public sealed record ComponentProductDto(Guid Id, string? Vendor, string Name, ProductType Type);

/// <summary>The installed software a placement is linked to.</summary>
public sealed record PlacementSoftwareDto(Guid Id, Guid ProductId, string ProductName, string Version);

public sealed record PlacementDto(
    Guid Id,
    Guid VirtualMachineId,
    string VirtualMachineName,
    DeploymentEnvironment Environment,
    PlacementSoftwareDto? Software);

/// <summary>An endpoint and the VMs behind it: the component's placements in the endpoint's environment.</summary>
public sealed record EndpointDto(
    Guid Id,
    string Url,
    Exposure Exposure,
    DeploymentEnvironment Environment,
    string? SiteName,
    IReadOnlyList<VirtualMachineReferenceDto> VirtualMachines);

public sealed record ComponentDto(
    Guid Id,
    string Name,
    ComponentType Type,
    ComponentProductDto? Product,
    IReadOnlyList<PlacementDto> Placements,
    IReadOnlyList<EndpointDto> Endpoints);

public sealed record ReviewReasonDto(Guid Id, DateTimeOffset At, string By, string What);

/// <summary>An application with everything it is made of and the names of everything it refers to.</summary>
public sealed record ApplicationDto(
    Guid Id,
    string Name,
    ZoneReferenceDto Zone,
    TeamReferenceDto? Owner,
    string? Description,
    IReadOnlyList<ComponentDto> Components,
    IReadOnlyList<ApplicationReferenceDto> DependsOn,
    IReadOnlyList<ApplicationReferenceDto> UsedBy,
    bool NeedsReview,
    IReadOnlyList<ReviewReasonDto> ReviewReasons);

/// <summary>A new application. Unknown properties are refused, so an owner sent as text is an error rather than silently dropped.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CreateApplicationInput(string? Name, Guid ZoneId, Guid? OwnerId, string? Description);

public sealed record RenameApplicationInput(string? Name);

/// <summary>The owning team (null for none) and the description. The owner must be sent, so a misspelt property can't clear it.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record UpdateApplicationDetailsInput([property: JsonRequired] Guid? OwnerId, string? Description);

public sealed record ComponentInput(string? Name, ComponentType Type, Guid? ProductId)
{
    internal ProductCatalogEntryId? Product => ProductId is { } id ? new ProductCatalogEntryId(id) : null;
}

public sealed record PlacementInput(Guid VirtualMachineId, Guid? InstalledSoftwareId);

/// <summary>The installed software a placement runs on; null removes the link. It must be sent, so a misspelt property can't remove it.</summary>
public sealed record LinkPlacementInput([property: JsonRequired] Guid? InstalledSoftwareId);

public sealed record EndpointInput(string? Url, Exposure Exposure, DeploymentEnvironment Environment, string? SiteName)
{
    internal EndpointDetails ToDetails() => new(EndpointUrl.Create(Url), Exposure, Environment, SiteName);
}

public sealed record DependencyInput(Guid ApplicationId);

/// <summary>The review reasons the person was shown. Any that arrived since are kept.</summary>
public sealed record ReviewInput(IReadOnlyList<Guid>? ReasonIds);

public sealed record CopyApplicationInput(Guid ZoneId);

/// <summary>Why a URL was not copied to another zone.</summary>
public enum UrlLeftOutReason
{
    /// <summary>External URLs are unique across the CMDB.</summary>
    External = 1,

    /// <summary>Another application in the target zone already uses it.</summary>
    AlreadyUsed = 2,
}

public sealed record LeftOutUrlDto(string Component, string Url, UrlLeftOutReason Reason);

/// <summary>The new application, and what the person still has to add by hand.</summary>
public sealed record CopiedApplicationDto(
    ApplicationDto Application,
    IReadOnlyList<string> DependenciesLeftOut,
    IReadOnlyList<LeftOutUrlDto> UrlsLeftOut);

/// <summary>
/// An application affected indirectly. <see cref="Through"/> is the shortest route from it back to the cause,
/// nearest first: Billing through Customer Portal and Elasticsearch.
/// </summary>
public sealed record AffectedApplicationDto(Guid Id, string Name, IReadOnlyList<ApplicationReferenceDto> Through);

/// <summary>Everything that depends on an application, directly (an empty route) or not.</summary>
public sealed record ApplicationImpactDto(IReadOnlyList<AffectedApplicationDto> Affected);

/// <summary>A component placed on the VM, and how many other VMs in the same environment it would still have if this one goes.</summary>
public sealed record PlacedComponentDto(Guid Id, string Name, ComponentType Type, int OthersInEnvironment);

public sealed record PlacedApplicationDto(Guid Id, string Name, IReadOnlyList<PlacedComponentDto> Components);

/// <summary>What a VM's failure or removal affects. Dependencies carry no environment, so the VM's own is included.</summary>
public sealed record VirtualMachineImpactDto(
    DeploymentEnvironment Environment,
    IReadOnlyList<PlacedApplicationDto> Placed,
    IReadOnlyList<AffectedApplicationDto> Indirect);
