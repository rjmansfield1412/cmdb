namespace Cmdb.Domain.Inventory;

/// <summary>The descriptive attributes of a software component, as supplied when installing or updating it.</summary>
public sealed record SoftwareComponentDetails(
    string Name,
    string? Vendor,
    ComponentVersion Version,
    ComponentType Type,
    string? InstallPath);
