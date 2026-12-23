using System.Text.Json.Serialization;
using Cmdb.Application.Catalog;
using Cmdb.Domain.Catalog;
using Cmdb.Domain.Inventory;

namespace Cmdb.Application.VirtualMachines;

public sealed record ZoneReferenceDto(Guid Id, string Name);

public sealed record VmOperatingSystemDto(Guid Id, string DisplayName, OsFamily Family, string? Build);

public sealed record InstalledSoftwareDto(
    Guid Id,
    Guid ProductId,
    string? Vendor,
    string ProductName,
    ProductType ProductType,
    string Version,
    string? InstallPath);

/// <summary>A VM with its software inventory and the display names of everything it refers to.</summary>
public sealed record VirtualMachineDto(
    Guid Id,
    string Name,
    ZoneReferenceDto Zone,
    DeploymentEnvironment Environment,
    VmOperatingSystemDto OperatingSystem,
    TeamReferenceDto? Owner,
    string? Description,
    IReadOnlyList<InstalledSoftwareDto> Software);

/// <summary>A new VM. Unknown properties are refused, so an owner sent as text is an error rather than silently dropped.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record RegisterVmInput(
    string? Name,
    Guid ZoneId,
    DeploymentEnvironment Environment,
    Guid OperatingSystemId,
    string? OperatingSystemBuild,
    Guid? OwnerId,
    string? Description);

public sealed record RenameVmInput(string? Name);

public sealed record ChangeEnvironmentInput(DeploymentEnvironment Environment);

public sealed record ChangeOperatingSystemInput(Guid OperatingSystemId, string? Build);

/// <summary>The owning team (null for none) and the description. The owner must be sent, so a misspelt property can't clear it.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record UpdateVmDetailsInput([property: JsonRequired] Guid? OwnerId, string? Description);

public sealed record InstallSoftwareInput(Guid ProductId, string? Version, string? InstallPath);

public sealed record UpdateSoftwareInput(string? Version, string? InstallPath);
