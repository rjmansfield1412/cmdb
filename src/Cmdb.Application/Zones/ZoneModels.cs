using Cmdb.Domain.Inventory;

namespace Cmdb.Application.Zones;

public sealed record ZoneDto(Guid Id, string Name, string? Description)
{
    internal static ZoneDto From(AvailabilityZone zone) => new(zone.Id.Value, zone.Name.Value, zone.Description);
}

/// <summary>The fields a user supplies when creating or editing a zone.</summary>
public sealed record ZoneInput(string? Name, string? Description);
